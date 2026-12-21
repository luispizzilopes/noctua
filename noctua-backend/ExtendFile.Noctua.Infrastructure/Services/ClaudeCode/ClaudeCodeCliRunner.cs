using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Threading.Channels;
using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

namespace ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

/// <summary>
/// Adaptador do <c>claude</c> CLI. Cada execução é um processo próprio, sem shell, com a instrução no stdin e a
/// saída <c>stream-json</c> lida linha a linha. Tempo esgotado e cancelamento encerram o processo e todos os
/// seus filhos e viram um <see cref="ClaudeError"/> no fim do stream, não uma exceção.
/// </summary>
public sealed class ClaudeCodeCliRunner : IClaudeCodeRunner
{
    private const int MaxStandardErrorLength = 64 * 1024;
    private static readonly TimeSpan KillGrace = TimeSpan.FromSeconds(5);

    private readonly ClaudeCodeSettings _settings;
    private readonly ClaudeEnvironmentProbe _probe;
    private readonly IClock _clock;
    private readonly IInstanceTimeZoneProvider _timeZones;
    private readonly IClaudeUsageStore? _usage;

    public ClaudeCodeCliRunner(
        ClaudeCodeSettings settings,
        ClaudeEnvironmentProbe probe,
        IClock clock,
        IInstanceTimeZoneProvider timeZones,
        IClaudeUsageStore? usage = null)
    {
        _usage = usage;
        _settings = settings;
        _probe = probe;
        _clock = clock;
        _timeZones = timeZones;
    }

    public async IAsyncEnumerable<ClaudeEvent> RunAsync(
        ClaudeInvocation invocation,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // A produção roda numa tarefa própria, ligada ao consumidor só pelo canal: quem enumera pode parar
        // quando quiser (o finally mata o processo) e o cancelamento do chamador vira falha "cancelada".
        var channel = Channel.CreateUnbounded<ClaudeEvent>(new UnboundedChannelOptions { SingleReader = true });
        using var stop = new CancellationTokenSource();
        var producer = Task.Run(() => ProduceAsync(invocation, channel.Writer, stop.Token, cancellationToken), CancellationToken.None);

        try
        {
            await foreach (var claudeEvent in channel.Reader.ReadAllAsync(CancellationToken.None))
            {
                // Toda chamada ao Claude (etapa, assistente, teste) atualiza o último estado dos limites do plano.
                if (claudeEvent is ClaudeRateLimit limit)
                    _usage?.Record(limit);

                yield return claudeEvent;
            }
        }
        finally
        {
            await stop.CancelAsync();
            await producer.ConfigureAwait(false);
        }
    }

    public Task<ErrorOr<ClaudeEnvironmentStatus>> GetStatusAsync(CancellationToken cancellationToken = default)
        => GetStatusCoreAsync(cancellationToken);

    public Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken cancellationToken = default)
        => _probe.ListModelAliasesAsync(cancellationToken);

    public Task<ErrorOr<IReadOnlyList<McpServerInfo>>> ListMcpServersAsync(CancellationToken cancellationToken = default)
        => _probe.ListMcpServersAsync(cancellationToken);

    public async Task<ErrorOr<ClaudeModelTestResult>> TestModelAsync(string model, CancellationToken cancellationToken = default)
    {
        if (!ClaudeCommandBuilder.IsValidModel(model))
            return Error.Validation("Claude.TestModel.Model", "O identificador do modelo é inválido.");

        // Pasta vazia e descartável: o teste não tem por que enxergar nada do usuário.
        var workDirectory = Directory.CreateTempSubdirectory("noctua-model-test-");
        try
        {
            var invocation = new ClaudeInvocation
            {
                WorkingDirectory = workDirectory.FullName,
                Instruction = "Responda apenas com a palavra: ok",
                Model = model,
                MaxTurns = 1,
                Timeout = _settings.ModelTestTimeout
            };

            ClaudeFailure? failure = null;
            ClaudeResult? result = null;
            string? effectiveModel = null;

            await foreach (var claudeEvent in RunAsync(invocation, cancellationToken))
            {
                switch (claudeEvent)
                {
                    case ClaudeError error: failure = error.Failure; break;
                    case ClaudeResult finished: result = finished; break;
                    case ClaudeUsage usage: effectiveModel = usage.Model; break;
                }
            }

            if (failure is { Kind: ClaudeFailureKind.ModelNotFound })
                return new ClaudeModelTestResult(false, null, failure.Detail ?? failure.Message);

            if (failure is not null)
            {
                // Não foi possível concluir se o modelo é aceito (limite, rede, CLI ausente...).
                var description = $"Não foi possível testar o modelo: {failure.Message}";
                return failure.IsConfiguration
                    ? Error.Validation($"Claude.TestModel.{failure.Kind}", description)
                    : Error.Conflict($"Claude.TestModel.{failure.Kind}", description);
            }

            return result is { IsError: false }
                ? new ClaudeModelTestResult(true, effectiveModel ?? model, $"O modelo \"{model}\" foi aceito.")
                : Error.Conflict("Claude.TestModel.Inconclusive", "O Claude Code não devolveu resultado no teste do modelo.");
        }
        finally
        {
            TryDelete(workDirectory);
        }
    }

    private async Task<ErrorOr<ClaudeEnvironmentStatus>> GetStatusCoreAsync(CancellationToken cancellationToken)
        => await _probe.GetStatusAsync(cancellationToken);

    // ---------------------------------------------------------------- produção dos eventos

    private async Task ProduceAsync(
        ClaudeInvocation invocation,
        ChannelWriter<ClaudeEvent> writer,
        CancellationToken stopToken,
        CancellationToken callerToken)
    {
        try
        {
            await RunProcessAsync(invocation, writer, stopToken, callerToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Nada deve escapar do produtor: o consumidor só enxerga o canal.
            await writer.WriteAsync(new ClaudeError(new ClaudeFailure(
                ClaudeFailureKind.Unknown,
                "Ocorreu um erro inesperado ao executar o Claude Code.",
                ex.Message,
                MaxRetries: 1)), CancellationToken.None);
        }
        finally
        {
            writer.TryComplete();
        }
    }

    private async Task RunProcessAsync(
        ClaudeInvocation invocation,
        ChannelWriter<ClaudeEvent> writer,
        CancellationToken stopToken,
        CancellationToken callerToken)
    {
        var command = ClaudeCommandBuilder.Build(invocation);
        if (command.IsError)
        {
            await Fail(writer, ClaudeErrorClassifier.InvalidArguments(string.Join(" ", command.Errors.Select(e => e.Description))));
            return;
        }

        if (!Directory.Exists(invocation.WorkingDirectory))
        {
            await Fail(writer, ClaudeErrorClassifier.InvalidArguments(
                $"A pasta de trabalho {invocation.WorkingDirectory} não existe."));
            return;
        }

        var info = ClaudeProcess.CreateStartInfo(_settings.BinaryPath, invocation.WorkingDirectory, command.Value.Arguments);
        if (invocation.RunId is { } runId)
            info.Environment["NOCTUA_RUN_ID"] = runId.ToString();

        Process? process;
        try
        {
            process = Process.Start(info);
        }
        catch (Win32Exception)
        {
            await Fail(writer, ClaudeErrorClassifier.CliNotFound(_settings.BinaryPath));
            return;
        }

        if (process is null)
        {
            await Fail(writer, ClaudeErrorClassifier.CliNotFound(_settings.BinaryPath));
            return;
        }

        using (process)
        {
            await writer.WriteAsync(new ClaudeStarted(invocation.Unrestricted), CancellationToken.None);

            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stopToken, callerToken);
            limit.CancelAfter(invocation.Timeout);
            // Cancelamento ou tempo esgotado: mata o processo e todos os descendentes.
            using var killOnLimit = limit.Token.Register(() => ClaudeProcess.KillTree(process));

            var parser = new StreamJsonParser();
            var standardError = new StringBuilder();

            // stdin, stdout e stderr andam juntos: ler só um deles pode travar quando o pipe dos outros enche.
            using var drain = new CancellationTokenSource();
            var stdinTask = WriteStandardInputAsync(process, command.Value.StandardInput);
            var stdoutTask = ReadStandardOutputAsync(process, parser, writer, drain.Token);
            var stderrTask = ReadStandardErrorAsync(process, standardError, drain.Token);

            try
            {
                await process.WaitForExitAsync(limit.Token);
            }
            catch (OperationCanceledException)
            {
                // Já foi encerrado pelo registro acima.
            }

            // O processo acabou; dá um instante para a saída pendente chegar. Um neto que ainda segure o
            // pipe aberto não pode prender a execução.
            await Task.WhenAny(Task.WhenAll(stdinTask, stdoutTask, stderrTask), Task.Delay(ClaudeProcess.DrainGrace, CancellationToken.None));
            await drain.CancelAsync();
            await Task.WhenAll(Settle(stdinTask), Settle(stdoutTask), Settle(stderrTask));

            if (callerToken.IsCancellationRequested)
            {
                await Fail(writer, ClaudeErrorClassifier.Cancelled());
                return;
            }

            if (stopToken.IsCancellationRequested)
                return;   // o consumidor parou de ler; ninguém espera o resto

            if (limit.IsCancellationRequested)
            {
                await Fail(writer, ClaudeErrorClassifier.Timeout(invocation.Timeout));
                return;
            }

            var exitCode = process.HasExited ? process.ExitCode : (int?)null;
            var stream = parser.Evidence;
            if (stream.SawResult && !stream.ResultIsError && exitCode is 0 or null)
                return;   // sucesso

            var zone = await _timeZones.GetAsync(CancellationToken.None);
            var failure = ClaudeErrorClassifier.Classify(
                new FailureEvidence(exitCode, standardError.ToString(), stream), _clock.UtcNow, zone);
            await Fail(writer, failure);
        }
    }

    private static async Task WriteStandardInputAsync(Process process, string instruction)
    {
        try
        {
            await process.StandardInput.WriteAsync(instruction);
        }
        catch (IOException)
        {
            // O processo encerrou antes de ler tudo; o motivo aparece na saída e no código de saída.
        }
        finally
        {
            try
            {
                // Fechar o stdin é obrigatório: sem EOF o Claude Code fica esperando mais entrada.
                process.StandardInput.Close();
            }
            catch (IOException)
            {
            }
        }
    }

    private static async Task ReadStandardOutputAsync(
        Process process, StreamJsonParser parser, ChannelWriter<ClaudeEvent> writer, CancellationToken cancellationToken)
    {
        while (await process.StandardOutput.ReadLineAsync(cancellationToken) is { } line)
        {
            foreach (var claudeEvent in parser.Parse(line))
                await writer.WriteAsync(claudeEvent, CancellationToken.None);
        }
    }

    private static async Task ReadStandardErrorAsync(Process process, StringBuilder target, CancellationToken cancellationToken)
    {
        var buffer = new char[4096];
        int read;
        while ((read = await process.StandardError.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
        {
            if (target.Length < MaxStandardErrorLength)
                target.Append(buffer, 0, Math.Min(read, MaxStandardErrorLength - target.Length));
        }
    }

    private static async Task Settle(Task task)
    {
        try
        {
            await task;
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException or InvalidOperationException)
        {
        }
    }

    private static ValueTask Fail(ChannelWriter<ClaudeEvent> writer, ClaudeFailure failure)
        => writer.WriteAsync(new ClaudeError(failure), CancellationToken.None);

    private static void TryDelete(DirectoryInfo directory)
    {
        try
        {
            directory.Delete(recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
