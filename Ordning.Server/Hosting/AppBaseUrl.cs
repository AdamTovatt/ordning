namespace Ordning.Server.Hosting
{
    /// <summary>
    /// The origin the web app is served at (<c>APP_BASE_URL</c>), which every passkey is bound to: its host is
    /// the WebAuthn relying party's id, and a ceremony's answer must come from it.
    /// </summary>
    public static class AppBaseUrl
    {
        /// <summary>
        /// <paramref name="value"/>, as an origin a passkey can be bound to: https, or plain http on localhost,
        /// which a browser trusts as it does https, for the dev server; with a domain name for its host, since a browser makes no passkey for a page an IP address names, and no path, query, fragment
        /// or user info. Answers its scheme, host and port, which <c>GetLeftPart(UriPartial.Authority)</c> spells
        /// as the browser spells an origin, without the scheme's own port.
        /// </summary>
        /// <param name="value">The variable's value.</param>
        /// <returns>The origin.</returns>
        /// <exception cref="ArgumentException">It is not one; the message names the variable and why.</exception>
        public static Uri Parse(string value)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? url) || !IsSecure(url))
            {
                throw new ArgumentException("APP_BASE_URL must be an https:// origin, or an http:// one on localhost.");
            }

            if (url.HostNameType != UriHostNameType.Dns)
            {
                throw new ArgumentException("APP_BASE_URL must name its host by a domain name, never an IP address: a browser makes no passkey for one.");
            }

            if (url.AbsolutePath != "/" || url.Query.Length > 0 || url.Fragment.Length > 0 || url.UserInfo.Length > 0)
            {
                throw new ArgumentException("APP_BASE_URL must be only a scheme, a host and a port: no path, query, fragment or user info.");
            }

            return new Uri(url.GetLeftPart(UriPartial.Authority));
        }

        private static bool IsSecure(Uri url)
        {
            return url.Scheme == Uri.UriSchemeHttps || (url.Scheme == Uri.UriSchemeHttp && url.Host == "localhost");
        }
    }
}
