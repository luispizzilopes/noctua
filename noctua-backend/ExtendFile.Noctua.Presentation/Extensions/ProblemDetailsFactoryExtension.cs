using ErrorOr;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Extensions;

public static class ProblemDetailsFactoryExtension
{
    public const string CodeExtension = "code";
    public const string ValidationCode = "Validation";

    public static ProblemDetails ToProblemDetails(this List<Error> errors, HttpContext httpContext)
    {
        if (errors.Count > 0 && errors.All(e => e.Type == ErrorType.Validation))
        {
            var fields = errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());

            var validation = new ValidationProblemDetails(fields)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Um ou mais campos são inválidos."
            };
            return validation.WithDefaults(ValidationCode, httpContext);
        }

        var error = errors.First();
        var status = error.ToStatusCode();
        var problem = new ProblemDetails
        {
            Status = status,
            Title = TitleFor(status),
            Detail = error.Description
        };
        return problem.WithDefaults(error.Code, httpContext);
    }

    public static ProblemDetails WithDefaults(this ProblemDetails problem, string code, HttpContext httpContext)
    {
        problem.Instance = httpContext.Request.Path;
        problem.Extensions[CodeExtension] = code;
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;
        return problem;
    }

    public static int ToStatusCode(this Error error) => error.Type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        (ErrorType)410 => StatusCodes.Status410Gone,
        (ErrorType)502 => StatusCodes.Status502BadGateway,
        _ => StatusCodes.Status500InternalServerError
    };

    public static string TitleFor(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "Requisição inválida.",
        StatusCodes.Status401Unauthorized => "Não autenticado.",
        StatusCodes.Status403Forbidden => "Acesso negado.",
        StatusCodes.Status404NotFound => "Recurso não encontrado.",
        StatusCodes.Status409Conflict => "Conflito.",
        StatusCodes.Status410Gone => "Recurso expirado.",
        StatusCodes.Status502BadGateway => "O Claude não devolveu uma resposta utilizável.",
        StatusCodes.Status413PayloadTooLarge => "Corpo da requisição grande demais.",
        _ => "Ocorreu um erro inesperado."
    };
}
