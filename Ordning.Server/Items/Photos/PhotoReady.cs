namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// The photo, in the size asked for. Whoever takes it disposes <see cref="Content"/>.
    /// </summary>
    public sealed class PhotoReady : PhotoReadResult
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PhotoReady"/> class.
        /// </summary>
        /// <param name="contentType">The photo's media type in this size.</param>
        /// <param name="content">The photo's bytes, read from their start.</param>
        /// <param name="cacheFor">How long a browser may keep it: as long as the link it was asked through stays valid.</param>
        public PhotoReady(string contentType, Stream content, TimeSpan cacheFor)
        {
            ContentType = contentType;
            Content = content;
            CacheFor = cacheFor;
        }

        /// <summary>
        /// Gets the photo's media type in this size.
        /// </summary>
        public string ContentType { get; }

        /// <summary>
        /// Gets the photo's bytes.
        /// </summary>
        public Stream Content { get; }

        /// <summary>
        /// Gets how long a browser may keep the photo.
        /// </summary>
        public TimeSpan CacheFor { get; }
    }
}
