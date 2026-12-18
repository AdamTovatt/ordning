namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// Request model for renaming one of the signed-in account's passkeys.
    /// </summary>
    public class RenamePasskeyRequest
    {
        /// <summary>Gets the passkey's new name.</summary>
        public required string Name { get; init; }
    }
}
