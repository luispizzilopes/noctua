using ExtendFile.Noctua.Presentation.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.AddConfigurations();

var app = builder.Build();

await app.InitializeNoctuaAsync();
app.AddRequestPipelineConfigurations();

await app.RunAsync();

public partial class Program;
