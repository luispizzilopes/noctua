using ErrorOr;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Behaviors;

public class ValidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : IErrorOr
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;

    public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators)
    {
        _validators = validators;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!_validators.Any())
            return await next(cancellationToken);

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(_validators.Select(v => v.ValidateAsync(context, cancellationToken)));

        var errors = results
            .SelectMany(result => result.Errors)
            .Select(failure => Error.Validation(ToFieldPath(failure.PropertyName), failure.ErrorMessage))
            .ToList();

        if (errors.Count == 0)
            return await next(cancellationToken);

        return (dynamic)errors;
    }

    /// <summary>"Request.TargetName" → "request.targetName", no formato que o frontend usa.</summary>
    private static string ToFieldPath(string propertyName)
        => string.Join('.', propertyName
            .Split('.')
            .Select(segment => segment.Length == 0 ? segment : char.ToLowerInvariant(segment[0]) + segment[1..]));
}
