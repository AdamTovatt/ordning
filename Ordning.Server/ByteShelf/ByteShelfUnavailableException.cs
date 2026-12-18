namespace Ordning.Server.ByteShelf
{
    /// <summary>
    /// ByteShelf could not do what the server asked of it: it was not reached, did not answer in time, refused the server's
    /// key, or failed. Nothing the caller sent is at fault, so it is answered as a bad gateway.
    /// </summary>
    public sealed class ByteShelfUnavailableException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ByteShelfUnavailableException"/> class.
        /// </summary>
        /// <param name="message">What was asked of ByteShelf, naming the shelf.</param>
        /// <param name="innerException">What ByteShelf or the connection to it answered.</param>
        public ByteShelfUnavailableException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
