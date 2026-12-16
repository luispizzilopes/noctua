using ErrorOr;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Extensions;

public static class ActionResultExtension
{
    public static IActionResult ToActionResult<T>(this ErrorOr<T> result, ControllerBase controller)
    {
        if (result.IsError)
        {
            var problem = result.Errors.ToProblemDetails(controller.HttpContext);
            return new ObjectResult(problem)
            {
                StatusCode = problem.Status,
                ContentTypes = { "application/problem+json" }
            };
        }

        return result.Value switch
        {
            null or Success or Deleted or Updated => controller.NoContent(),
            Created => controller.StatusCode(StatusCodes.Status201Created),
            _ => controller.Ok(result.Value)
        };
    }
}
