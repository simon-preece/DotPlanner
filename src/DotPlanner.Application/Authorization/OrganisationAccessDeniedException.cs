namespace DotPlanner.Application.Authorization;

public sealed class OrganisationAccessDeniedException : Exception
{
    public OrganisationAccessDeniedException() : base("The organisation was not found or the account is not an administrator.")
    {
    }
}