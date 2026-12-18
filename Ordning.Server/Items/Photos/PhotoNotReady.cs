namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// ByteShelf is still making the photo in the size asked for, as it may be shortly after an upload. Asked again in a
    /// little while, it may be there.
    /// </summary>
    public sealed class PhotoNotReady : PhotoReadResult
    {
        /// <summary>
        /// How long to wait before asking again: the wait ByteShelf itself suggests for a size it makes on request. Its own
        /// hint is not passed on, as ByteShelf's client does not expose it.
        /// </summary>
        public static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(5);
    }
}
