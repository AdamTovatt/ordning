namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// The user handle a passkey carries: its account's id as RFC 9562's 16 bytes, most significant first, the
    /// bytes PostgreSQL's <c>uuid</c> holds. Every passkey keeps it on its authenticator from the day it is
    /// made, and a sign-in compares it with its owner's, so it never changes.
    /// </summary>
    public static class PasskeyUserHandle
    {
        /// <summary>
        /// The user handle of <paramref name="userId"/>'s passkeys.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <returns>The handle's bytes.</returns>
        public static byte[] Of(Guid userId)
        {
            return userId.ToByteArray(bigEndian: true);
        }
    }
}
