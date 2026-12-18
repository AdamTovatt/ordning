using EasyReasy.Auth;

namespace Ordning.Server.Users.Models
{
    /// <summary>
    /// Request model for adding the passkey the browser made in an open ceremony.
    /// </summary>
    public class AddPasskeyRequest
    {
        /// <summary>Gets the ceremony's id (<see cref="PasskeyRegistrationCeremony.CeremonyId"/>).</summary>
        public required string CeremonyId { get; init; }

        /// <summary>Gets what the browser's <c>navigator.credentials.create</c> answered, as its <c>toJSON()</c> writes it.</summary>
        public required WebAuthnRegistrationResponse Credential { get; init; }

        /// <summary>Gets what to call it, such as the device it lives on.</summary>
        public required string Name { get; init; }
    }
}
