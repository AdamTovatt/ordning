using ByteShelfCommon;

namespace Ordning.Server.ByteShelf
{
    /// <summary>
    /// The ByteShelf program key the server uses to reach its shelf, read from <see cref="EnvironmentVariables.ByteShelfKey"/>
    /// once, at startup, so a malformed value stops the server there.
    /// </summary>
    public sealed class ByteShelfKey
    {
        private ByteShelfKey(string secret)
        {
            Secret = secret;
        }

        /// <summary>
        /// Gets the key itself, sent with every request to ByteShelf. Never logged.
        /// </summary>
        public string Secret { get; }

        /// <summary>
        /// Reads <paramref name="value"/> as a shelf key.
        /// </summary>
        /// <param name="value">The value of <see cref="EnvironmentVariables.ByteShelfKey"/>.</param>
        /// <returns>The key.</returns>
        /// <exception cref="ArgumentException">It is not one; the message names the variable, never the value.</exception>
        public static ByteShelfKey Parse(string value)
        {
            ArgumentNullException.ThrowIfNull(value);

            if (!value.StartsWith(ShelfKeys.SecretPrefix, StringComparison.Ordinal) || value.Length == ShelfKeys.SecretPrefix.Length || value.Any(char.IsWhiteSpace))
            {
                throw new ArgumentException($"{EnvironmentVariables.ByteShelfKey.Name} holds no ByteShelf key: one word, starting {ShelfKeys.SecretPrefix}.");
            }

            return new ByteShelfKey(value);
        }

        /// <summary>
        /// Describes the key without its secret, so a key that ends up in a log or an exception message leaks nothing.
        /// </summary>
        /// <returns>A description of the key.</returns>
        public override string ToString()
        {
            return "a ByteShelf key";
        }
    }
}
