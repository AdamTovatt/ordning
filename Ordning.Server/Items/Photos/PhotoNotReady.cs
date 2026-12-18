namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// ByteShelf is still making the photo in the size asked for, as it may be shortly after an upload. Asked again in a
    /// little while, it may be there.
    /// </summary>
    public sealed class PhotoNotReady : PhotoReadResult
    {
        /// <summary>
        /// How long to wait before asking again: five seconds, the wait ByteShelf asks for while it makes a size on request.
        /// </summary>
        public static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(5);
    }
}
