using ExtendFile.Noctua.Application.Modules.Instance.Commands.ResetAccessToken;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;

namespace ExtendFile.Noctua.Presentation.CommandLine;

/// <summary>
/// Comandos de manutenção executados na própria máquina, sem subir o servidor. Só quem tem
/// acesso ao shell consegue usá-los, por isso não exigem token.
/// </summary>
internal static class CommandLineCommands
{
    public const string ResetTokenFlag = "--reset-token";

    /// <returns><c>true</c> se um comando foi executado e a aplicação deve encerrar.</returns>
    public static async Task<bool> TryRunAsync(WebApplication app, string[] args)
    {
        if (!args.Contains(ResetTokenFlag))
            return false;

        await app.InitializeNoctuaAsync();
        var removed = await ResetTokenAsync(app.Services);

        Console.WriteLine(removed switch
        {
            null => "Não foi possível redefinir o token de acesso. Consulte o log da instância.",
            0 => "Nenhum token de acesso existia; a configuração inicial já está disponível.",
            _ => "Token de acesso removido. Abra o Noctua e refaça a configuração inicial; não é preciso reiniciar."
        });
        return true;
    }

    /// <returns>Quantos tokens foram removidos, ou <c>null</c> se a operação falhou.</returns>
    public static async Task<int?> ResetTokenAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var result = await mediator.Send(new ResetAccessTokenCommand());
        return result.IsError ? null : result.Value;
    }
}
