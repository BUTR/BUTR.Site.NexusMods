using BUTR.Site.NexusMods.Domain.Exceptions;

using FluentValidation;

using Mediator;

namespace BUTR.Site.NexusMods.Application.Behaviors;

internal sealed class ValidationBehavior<TMessage, TResponse>(
    IEnumerable<IValidator<TMessage>> validators) : IPipelineBehavior<TMessage, TResponse>
    where TMessage : IMessage
{
    public async ValueTask<TResponse> Handle(TMessage message, MessageHandlerDelegate<TMessage, TResponse> next, CancellationToken cancellationToken)
    {
        var failures = new List<string>();
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(message, cancellationToken);
            foreach (var failure in result.Errors)
                failures.Add(failure.ErrorMessage);
        }

        if (failures.Count > 0 && ResultFactory.TryCreateFailure<TResponse>(new InvalidInputException(string.Join(" ", failures)), out var response))
            return response;

        return await next(message, cancellationToken);
    }
}