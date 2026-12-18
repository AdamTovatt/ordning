namespace Ordning.Server.Users.Commands
{
    /// <summary>
    /// <c>--reset-password &lt;email&gt;</c>.
    /// </summary>
    /// <param name="Email">The account's email.</param>
    public sealed record ResetPasswordArguments(string Email) : UserCommandArguments;
}
