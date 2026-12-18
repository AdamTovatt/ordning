using EasyReasy.Auth;

namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// A ceremony that adds a passkey: its id, sent back with the browser's answer, and the options for the
    /// browser.
    /// </summary>
    public class PasskeyRegistrationCeremony
    {
        /// <summary>Gets the ceremony's id.</summary>
        public required string CeremonyId { get; init; }

        /// <summary>Gets WebAuthn's PublicKeyCredentialCreationOptionsJSON, as EasyReasy.Auth writes it.</summary>
        public required PublicKeyCredentialCreationOptions Options { get; init; }
    }
}
