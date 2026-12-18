using System.Security.Claims;

namespace Ordning.Server.Auth
{
    /// <summary>
    /// The claim naming, by its id, the passkey a session was started with. It rides on every access token and
    /// every refresh of the session unchanged; a session started with the password has none. Written and read
    /// here alone, for the session check and for the endpoints that act on the caller's own session.
    /// </summary>
    public static class SessionPasskeyClaim
    {
        /// <summary>The claim's type.</summary>
        public const string Type = "passkey_id";

        /// <summary>
        /// The claim a session started with the passkey <paramref name="passkeyId"/> carries.
        /// </summary>
        /// <param name="passkeyId">The passkey's id.</param>
        /// <returns>The claim.</returns>
        public static Claim For(Guid passkeyId)
        {
            return new Claim(Type, passkeyId.ToString());
        }

        /// <summary>
        /// What the session that carries <paramref name="claims"/> was started with.
        /// </summary>
        /// <param name="claims">The claims of an access token, or those stored with a refresh token.</param>
        /// <returns>The password, a passkey by its id, or an unreadable passkey claim.</returns>
        public static SessionCredential Of(IEnumerable<Claim> claims)
        {
            Claim? claim = claims.FirstOrDefault(claim => claim.Type == Type);
            if (claim == null)
            {
                return SessionCredential.Password;
            }

            return Guid.TryParse(claim.Value, out Guid passkeyId) ? SessionCredential.Passkey(passkeyId) : SessionCredential.Unreadable;
        }
    }
}
