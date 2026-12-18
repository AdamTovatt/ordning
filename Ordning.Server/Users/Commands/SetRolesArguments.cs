namespace Ordning.Server.Users.Commands
{
    /// <summary>
    /// <c>--set-roles &lt;email&gt; &lt;roles&gt;</c>.
    /// </summary>
    /// <param name="Email">The account's email.</param>
    /// <param name="Roles">Its roles from now on, as typed, comma-separated; empty clears them.</param>
    public sealed record SetRolesArguments(string Email, string Roles) : UserCommandArguments;
}
