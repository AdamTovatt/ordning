using EasyReasy.Auth;

namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// Request model for signing in with a passkey.
    /// </summary>
    public class PasskeySignInRequest
    {
        /// <summary>Gets the ceremony's id (<see cref="PasskeySignInCeremony.CeremonyId"/>).</summary>
        public required string CeremonyId { get; init; }

        /// <summary>Gets what the browser's <c>navigator.credentials.get</c> answered, as its <c>toJSON()</c> writes it.</summary>
        public required WebAuthnAuthenticationResponse Credential { get; init; }
    }
}
