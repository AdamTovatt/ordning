namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// The photo, in the size asked for, and how long a browser may keep it. Whoever takes it disposes the photo's
    /// <see cref="StoredPhoto.Content"/>.
    /// </summary>
    public sealed class PhotoReady : PhotoReadResult
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PhotoReady"/> class.
        /// </summary>
        /// <param name="photo">The photo as the store read it.</param>
        /// <param name="cacheFor">How long a browser may keep it: as long as the link it was asked through stays valid.</param>
        public PhotoReady(StoredPhoto photo, TimeSpan cacheFor)
        {
            Photo = photo;
            CacheFor = cacheFor;
        }

        /// <summary>
        /// Gets the photo as the store read it.
        /// </summary>
        public StoredPhoto Photo { get; }

        /// <summary>
        /// Gets how long a browser may keep the photo.
        /// </summary>
        public TimeSpan CacheFor { get; }
    }
}
