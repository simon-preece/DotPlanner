namespace DotPlanner.Application.Authorization;

public sealed class AccountNotFoundException : Exception
{
    public AccountNotFoundException() : base("The account was not found.")
    {
    }
}