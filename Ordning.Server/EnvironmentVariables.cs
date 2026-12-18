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
        /// The comma-separated IP addresses of the reverse proxies between the client and the server, the one
        /// the server sees first included (for example <c>127.0.0.1,192.168.68.103</c>). Only these may tell the
        /// server, in <c>X-Forwarded-For</c>, which client a request came from (<c>Hosting/TrustedProxies</c>).
        /// </summary>
        [EnvironmentVariableName]
        public static readonly VariableName TrustedProxyAddresses = new VariableName("TRUSTED_PROXY_ADDRESSES");

        /// <summary>
        /// The origin the web app is served at, as the browser sees it (for example
        /// <c>https://ordning.sakurapi.se</c>): every passkey is bound to its host (<c>Hosting/AppBaseUrl</c>).
        /// </summary>
        [EnvironmentVariableName]
        public static readonly VariableName AppBaseUrl = new VariableName("APP_BASE_URL");
    }
}
