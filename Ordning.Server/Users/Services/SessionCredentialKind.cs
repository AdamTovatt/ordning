namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// What a session's claims say it was started with (<see cref="UserSessions.CredentialOf"/>).
    /// </summary>
    public enum SessionCredentialKind
    {
        /// <summary>The account's password: the session names no passkey.</summary>
        Password,

        /// <summary>A passkey, named by <see cref="SessionCredential.PasskeyId"/>.</summary>
        Passkey,

        /// <summary>A passkey claim this server could not have written, which no request or refresh honours.</summary>
        Unreadable,
    }
}
