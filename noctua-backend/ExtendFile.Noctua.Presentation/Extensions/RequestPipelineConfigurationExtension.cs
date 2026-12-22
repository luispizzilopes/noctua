using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Presentation.Hubs;
using ExtendFile.Noctua.Presentation.Middlewares;
using ExtendFile.Noctua.Presentation.Swagger;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Extensions;

public static class RequestPipelineConfigurationExtension
{
    public const string RouteNotFoundCode = "Route.NotFound";

    public static async Task InitializeNoctuaAsync(this WebApplication app)
    {
        app.Services.GetRequiredService<NoctuaPaths>().EnsureCreated();

        await using var scope = app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await DatabaseInitializer.InitializeAsync(context);
    }

    public static void AddRequestPipelineConfigurations(this WebApplication app)
    {
        // O roteamento só escolhe o endpoint: o guarda de Host precisa dele para aceitar o Host público apenas na rota de callback
        // (RN-H36), e vem antes de tudo o que responde (arquivos estáticos, Swagger, autenticação e a API).
        app.UseRouting();
        app.UseMiddleware<HostGuardMiddleware>();
        app.UseMiddleware<ErrorMiddleware>();

        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.UseSwaggerConfiguration();

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();
        app.MapHub<NoctuaHub>(NoctuaHub.Route).RequireAuthorization();

        // Rotas desconhecidas da API e do hub respondem 404 (depois da autenticação); o resto é a SPA.
        app.MapFallback("/api/{**rest}", RouteNotFound).RequireAuthorization();
        app.MapFallback("/hubs/{**rest}", RouteNotFound).RequireAuthorization();
        app.MapFallbackToFile("index.html");
    }

    private static IResult RouteNotFound(HttpContext context)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = ProblemDetailsFactoryExtension.TitleFor(StatusCodes.Status404NotFound),
            Detail = "Rota não encontrada."
        }.WithDefaults(RouteNotFoundCode, context);

        return Results.Problem(problem);
    }
}
