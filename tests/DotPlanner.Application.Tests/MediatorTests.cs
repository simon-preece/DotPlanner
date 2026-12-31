using DotPlanner.Application;
using DotPlanner.Application.Abstractions;

namespace DotPlanner.Application.Tests;

public sealed class MediatorTests
{
    [Fact]
    public async Task SendDispatchesToMatchingHandlerAndPassesCancellationToken()
    {
        var handler = new AddNumberHandler();
        var mediator = new Mediator([new RequestHandlerInvoker<AddNumber, int>(handler)]);
        using var cancellationSource = new CancellationTokenSource();

        var result = await mediator.Send(new AddNumber(2, 3), cancellationSource.Token);

        Assert.Equal(5, result);
        Assert.Equal(cancellationSource.Token, handler.ReceivedCancellationToken);
    }

    [Fact]
    public async Task SendThrowsWhenRequestHasNoRegisteredHandler()
    {
        var mediator = new Mediator([]);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => mediator.Send(new AddNumber(2, 3)));

        Assert.Contains(nameof(AddNumber), exception.Message);
    }

    private sealed record AddNumber(int Left, int Right) : IRequest<int>;

    private sealed class AddNumberHandler : IRequestHandler<AddNumber, int>
    {
        public CancellationToken ReceivedCancellationToken { get; private set; }

        public Task<int> HandleAsync(AddNumber request, CancellationToken cancellationToken = default)
        {
            ReceivedCancellationToken = cancellationToken;
            return Task.FromResult(request.Left + request.Right);
        }
    }
}