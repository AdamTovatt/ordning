namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// What a session was started with, as its claims say: its <see cref="Kind"/>, and for a passkey, which one.
    /// Made only through <see cref="Password"/>, <see cref="Unreadable"/> and <see cref="Passkey"/>, so a
    /// passkey id comes with the passkey kind alone.
    /// </summary>
    public readonly record struct SessionCredential
    {
        private SessionCredential(SessionCredentialKind kind, Guid? passkeyId)
        {
            Kind = kind;
            PasskeyId = passkeyId;
        }

        /// <summary>Gets a session started with the account's password.</summary>
        public static SessionCredential Password { get; } = new SessionCredential(SessionCredentialKind.Password, passkeyId: null);

        /// <summary>Gets a session whose passkey claim cannot be read.</summary>
        public static SessionCredential Unreadable { get; } = new SessionCredential(SessionCredentialKind.Unreadable, passkeyId: null);

        /// <summary>Gets how the session was started.</summary>
        public SessionCredentialKind Kind { get; }

        /// <summary>Gets the passkey that started it; null for any other kind.</summary>
        public Guid? PasskeyId { get; }

        /// <summary>
        /// A session started with the passkey <paramref name="passkeyId"/>.
        /// </summary>
        /// <param name="passkeyId">The passkey's id.</param>
        /// <returns>The credential.</returns>
        public static SessionCredential Passkey(Guid passkeyId)
        {
            return new SessionCredential(SessionCredentialKind.Passkey, passkeyId);
        }
    }
}
