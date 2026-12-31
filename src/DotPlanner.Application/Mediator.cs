using DotPlanner.Application.Abstractions;

namespace DotPlanner.Application;

public sealed class Mediator : IMediator
{
    private readonly IReadOnlyDictionary<Type, IRequestHandlerInvoker> handlers;

    public Mediator(IEnumerable<IRequestHandlerInvoker> handlers)
    {
        ArgumentNullException.ThrowIfNull(handlers);

        var handlerMap = new Dictionary<Type, IRequestHandlerInvoker>();
        foreach (var handler in handlers)
        {
            if (!handlerMap.TryAdd(handler.RequestType, handler))
            {
                throw new InvalidOperationException($"More than one handler is registered for request '{handler.RequestType}'.");
            }
        }

        this.handlers = handlerMap;
    }

    public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!handlers.TryGetValue(request.GetType(), out var handler))
        {
            throw new InvalidOperationException($"No handler is registered for request '{request.GetType()}'.");
        }

        var response = await handler.HandleAsync(request, cancellationToken);
        if (response is TResponse typedResponse)
        {
            return typedResponse;
        }

        if (response is null && default(TResponse) is null)
        {
            return default!;
        }

        throw new InvalidOperationException($"The handler for request '{request.GetType()}' returned an incompatible response.");
    }
}