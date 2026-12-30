namespace DotPlanner.Application.Authorization;

public sealed class ProjectAccessDeniedException : Exception
{
    public ProjectAccessDeniedException() : base("The project was not found or is not accessible to this account.")
    {
    }
}