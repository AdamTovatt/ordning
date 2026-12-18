using System.Net;
using EasyReasy.EnvironmentVariables;
using Ordning.Server.ByteShelf;

namespace Ordning.Server.Hosting
{
    /// <summary>
    /// What the web host is configured with. The server reads it from its environment
    /// (<see cref="FromEnvironment"/>); tests give it directly.
    /// </summary>
    public sealed class WebHostSettings
    {
        /// <summary>Gets the PostgreSQL connection string.</summary>
        public required string DatabaseConnectionString { get; init; }

        /// <summary>Gets the secret access tokens are signed with.</summary>
        public required string JwtSecret { get; init; }

        /// <summary>Gets the reverse proxies trusted to name the client (<see cref="TrustedProxies"/>).</summary>
        public required IReadOnlyList<IPAddress> TrustedProxies { get; init; }

        /// <summary>Gets the origin the web app is served at, which passkeys are bound to (<see cref="Hosting.AppBaseUrl"/>).</summary>
        public required Uri AppBaseUrl { get; init; }

        /// <summary>Gets the ByteShelf shelf the item photos are kept on.</summary>
        public required ByteShelfSettings ByteShelf { get; init; }

        /// <summary>Gets the secret photo URLs are signed with.</summary>
        public required string PhotoUrlSigningKey { get; init; }

        /// <summary>
        /// Reads the settings from the variables in <see cref="EnvironmentVariables"/>, after checking that every
        /// one is set.
        /// </summary>
        /// <returns>The settings.</returns>
        /// <exception cref="InvalidOperationException">A variable is missing or too short.</exception>
        /// <exception cref="ArgumentException">A variable's value cannot be read.</exception>
        public static WebHostSettings FromEnvironment()
        {
            EnvironmentVariableHelper.ValidateVariableNamesIn(typeof(EnvironmentVariables));

            return new WebHostSettings
            {
                DatabaseConnectionString = EnvironmentVariables.DatabaseConnectionString.GetValue(),
                JwtSecret = EnvironmentVariables.JwtSecret.GetValue(),
                TrustedProxies = Hosting.TrustedProxies.Parse(EnvironmentVariables.TrustedProxyAddresses.GetValue()),
                AppBaseUrl = Hosting.AppBaseUrl.Parse(EnvironmentVariables.AppBaseUrl.GetValue()),
                ByteShelf = new ByteShelfSettings
                {
                    Address = ByteShelfAddress.Parse(EnvironmentVariables.ByteShelfUrl.GetValue()),
                    Shelf = EnvironmentVariables.ByteShelfShelf.GetValue(),
                    Key = ByteShelfKey.Parse(EnvironmentVariables.ByteShelfKey.GetValue()),
                },
                PhotoUrlSigningKey = EnvironmentVariables.PhotoUrlSigningKey.GetValue(),
            };
        }
    }
}
