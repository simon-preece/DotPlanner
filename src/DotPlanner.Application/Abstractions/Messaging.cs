namespace DotPlanner.Application.Abstractions;

public interface IRequest
{
}

public interface IRequest<out TResponse> : IRequest
{
}

public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<TResponse> HandleAsync(TRequest request, CancellationToken cancellationToken = default);
}

public interface IRequestHandlerInvoker
{
    Type RequestType { get; }

    Task<object?> HandleAsync(IRequest request, CancellationToken cancellationToken);
}

public interface IMediator
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}

public readonly record struct Unit
{
    public static Unit Value { get; } = new();
}