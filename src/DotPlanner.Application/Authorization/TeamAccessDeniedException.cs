namespace DotPlanner.Application.Authorization;

public sealed class TeamAccessDeniedException : Exception
{
    public TeamAccessDeniedException() : base("The team was not found or the account is not an administrator.")
    {
    }
}