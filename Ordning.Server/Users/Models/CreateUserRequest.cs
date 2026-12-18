namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// Request model for an admin creating an account. It starts with no roles; the admin gives it roles as
    /// for any other account (<c>PUT api/User/{id}/roles</c>).
    /// </summary>
    public class CreateUserRequest
    {
        /// <summary>Gets the email address the account will sign in with.</summary>
        public required string Email { get; init; }

        /// <summary>Gets the name the page will show for the account.</summary>
        public required string DisplayName { get; init; }

        /// <summary>Gets the account's first password, which <c>PasswordPolicy</c> checks.</summary>
        public required string Password { get; init; }
    }
}
