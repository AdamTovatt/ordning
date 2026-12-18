namespace Ordning.Server.Users.Commands
{
    /// <summary>
    /// <c>--create-user &lt;email&gt; --name &lt;display name&gt; [--roles admin,write]</c>.
    /// </summary>
    /// <param name="Email">The new account's email.</param>
    /// <param name="DisplayName">The new account's display name.</param>
    /// <param name="Roles">The roles it starts with, as typed, comma-separated; empty for none.</param>
    public sealed record CreateUserArguments(string Email, string DisplayName, string Roles) : UserCommandArguments;
}
