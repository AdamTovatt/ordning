using EasyReasy.EnvironmentVariables;

namespace Ordning.Server
{
    /// <summary>
    /// Container for environment variable names used by the application.
    /// </summary>
    [EnvironmentVariableNameContainer]
    public static class EnvironmentVariables
    {
        /// <summary>
        /// Secret key used for signing JWT tokens. Should be a secret value with a minimum length of 32 characters.
        /// </summary>
        [EnvironmentVariableName(minLength: 32)]
        public static readonly VariableName JwtSecret = new VariableName("JWT_SECRET");

        /// <summary>
        /// PostgreSQL database connection string.
        /// </summary>
        [EnvironmentVariableName(minLength: 10)]
        public static readonly VariableName DatabaseConnectionString = new VariableName("DATABASE_CONNECTION_STRING");

        /// <summary>
        /// The comma-separated IP addresses of every proxy hop in front of Kestrel, loopback included (for example
        /// <c>127.0.0.1,198.51.100.10</c>). Only these may tell the server, in <c>X-Forwarded-For</c>, which client
        /// a request came from (<c>Hosting/TrustedProxies</c>).
        /// </summary>
        [EnvironmentVariableName]
        public static readonly VariableName TrustedProxyAddresses = new VariableName("TRUSTED_PROXY_ADDRESSES");

        /// <summary>
        /// The public https origin the web app is served at, as the browser sees it (for example
        /// <c>https://ordning.example.com</c>), or <c>http://localhost:44903</c> in development: every passkey is
        /// bound to its host (<c>Hosting/AppBaseUrl</c>).
        /// </summary>
        [EnvironmentVariableName]
        public static readonly VariableName AppBaseUrl = new VariableName("APP_BASE_URL");

        /// <summary>
        /// The ByteShelf server's address, an absolute http or https URL.
        /// </summary>
        [EnvironmentVariableName(minLength: 8)]
        public static readonly VariableName ByteShelfUrl = new VariableName("BYTESHELF_URL");

        /// <summary>
        /// The name of the ByteShelf shelf item photos are kept on.
        /// </summary>
        [EnvironmentVariableName(minLength: 1)]
        public static readonly VariableName ByteShelfShelf = new VariableName("BYTESHELF_SHELF");

        /// <summary>
        /// The secret of a ByteShelf program key with read and write access to <see cref="ByteShelfShelf"/>, starting <c>bsk_</c>. Never logged.
        /// </summary>
        [EnvironmentVariableName(minLength: 5)]
        public static readonly VariableName ByteShelfKey = new VariableName("BYTESHELF_KEY");

        /// <summary>
        /// Secret key the server signs photo URLs with, so a photo can be served to a browser without a JWT. Should be a secret value with a minimum length of 32 characters.
        /// </summary>
        [EnvironmentVariableName(minLength: 32)]
        public static readonly VariableName PhotoUrlSigningKey = new VariableName("PHOTO_URL_SIGNING_KEY");
    }
}
