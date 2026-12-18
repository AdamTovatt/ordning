namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// Request model for the signed-in user changing their own password.
    /// </summary>
    public class UpdatePasswordRequest
    {
        /// <summary>Gets the password the account has now, checked before anything changes.</summary>
        public required string CurrentPassword { get; init; }

        /// <summary>Gets the new password, which <c>PasswordPolicy</c> checks.</summary>
        public required string NewPassword { get; init; }
    }
}
