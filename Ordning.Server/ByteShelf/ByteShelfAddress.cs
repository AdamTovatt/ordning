namespace Ordning.Server.ByteShelf
{
    /// <summary>
    /// Reads the ByteShelf server's address from <see cref="EnvironmentVariables.ByteShelfUrl"/>.
    /// </summary>
    public static class ByteShelfAddress
    {
        /// <summary>
        /// Reads <paramref name="value"/> as the server's address: an absolute http or https URL, answered ending in <c>/</c>,
        /// as ByteShelf's client wants its base address.
        /// </summary>
        /// <param name="value">The value of <see cref="EnvironmentVariables.ByteShelfUrl"/>.</param>
        /// <returns>The address.</returns>
        /// <exception cref="ArgumentException">It is no such URL.</exception>
        public static Uri Parse(string value)
        {
            ArgumentNullException.ThrowIfNull(value);

            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? address) || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException($"{EnvironmentVariables.ByteShelfUrl.Name} holds no http or https URL: '{value}'.");
            }

            return address.AbsoluteUri.EndsWith('/') ? address : new Uri(address.AbsoluteUri + "/");
        }
    }
}
