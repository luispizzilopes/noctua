using Microsoft.OpenApi;

namespace ExtendFile.Noctua.Presentation.Swagger;

public static class SwaggerConfiguration
{
    public const string BearerSchemeName = "LocalToken";

    public static void AddSwaggerConfiguration(this IServiceCollection services)
    {
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Noctua API",
                Version = "v1",
                Description = "API local do Noctua (127.0.0.1). Use o token gerado na configuração inicial."
            });

            options.AddSecurityDefinition(BearerSchemeName, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                Description = "Token de acesso local (nct_...), gerado em POST /api/v1/instance/setup."
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerSchemeName, document)] = []
            });

            var xmlFile = Path.Combine(AppContext.BaseDirectory, $"{typeof(SwaggerConfiguration).Assembly.GetName().Name}.xml");
            if (File.Exists(xmlFile))
                options.IncludeXmlComments(xmlFile);
        });
    }

    public static void UseSwaggerConfiguration(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
            return;

        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "V1");
            options.DefaultModelsExpandDepth(-1);
            options.RoutePrefix = "swagger";
        });
    }
}
