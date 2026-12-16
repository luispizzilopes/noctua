using ExtendFile.Noctua.Presentation.CommandLine;
using ExtendFile.Noctua.Presentation.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.AddConfigurations();

var app = builder.Build();

// Comandos de manutenção (ex.: --reset-token) rodam sem subir o servidor.
if (await CommandLineCommands.TryRunAsync(app, args))
    return;

await app.InitializeNoctuaAsync();
app.AddRequestPipelineConfigurations();

await app.RunAsync();

public partial class Program;
