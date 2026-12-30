namespace DotPlanner.Application.Abstractions;

public interface IAccountDirectory
{
    Task<bool> ExistsAsync(Guid accountId, CancellationToken cancellationToken = default);
}