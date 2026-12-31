using DotPlanner.Application.Abstractions;

namespace DotPlanner.Application;

public sealed class RequestHandlerInvoker<TRequest, TResponse>(IRequestHandler<TRequest, TResponse> handler) : IRequestHandlerInvoker
    where TRequest : IRequest<TResponse>
{
    public Type RequestType => typeof(TRequest);

    public async Task<object?> HandleAsync(IRequest request, CancellationToken cancellationToken)
    {
        if (request is not TRequest typedRequest)
        {
            throw new InvalidOperationException($"Expected request '{typeof(TRequest)}' but received '{request.GetType()}'.");
        }

        return await handler.HandleAsync(typedRequest, cancellationToken);
    }
}