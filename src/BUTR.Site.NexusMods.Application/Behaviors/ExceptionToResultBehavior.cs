using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Domain.Exceptions;

using Mediator;

using Microsoft.Extensions.Logging;

namespace BUTR.Site.NexusMods.Application.Behaviors;

internal sealed class ExceptionToResultBehavior<TMessage, TResponse>(
    ILogger<ExceptionToResultBehavior<TMessage, TResponse>> logger) : IPipelineBehavior<TMessage, TResponse>
    where TMessage : IMessage
{
    public async ValueTask<TResponse> Handle(TMessage message, MessageHandlerDelegate<TMessage, TResponse> next, CancellationToken cancellationToken)
    {
        try
        {
            return await next(message, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw; // cancellation is control flow, not a domain outcome
        }
        catch (DomainException ex) when (ResultFactory.TryCreateFailure<TResponse>(ex, out var result))
        {
            return result;
        }
        catch (Exception ex) when (ex is not DomainException && KnownExceptions.ToDomainException(ex) is { } known && ResultFactory.TryCreateFailure<TResponse>(known, out var result))
        {
            logger.LogWarning(ex, "Rejected {MessageType}: {Reason}", typeof(TMessage).Name, known.Message);
            return result;
        }
        catch (Exception ex) when (ex is not DomainException)
        {
            logger.LogError(ex, "Unhandled exception while handling {MessageType}", typeof(TMessage).Name);

            if (ResultFactory.TryCreateFailure<TResponse>(new CriticalFailureException("An unexpected error occurred."), out var result))
                return result;

            throw; // response type cannot carry a Result (e.g. a notification), so there is nothing to convert to
        }
    }
}
