namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// The stored photo, in the size asked for. Whoever takes it disposes <see cref="Content"/>.
    /// </summary>
    public sealed class StoredPhoto : StoredPhotoResult
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="StoredPhoto"/> class.
        /// </summary>
        /// <param name="contentType">The photo's media type in this size.</param>
        /// <param name="content">The photo's bytes, read from their start.</param>
        public StoredPhoto(string contentType, Stream content)
        {
            ContentType = contentType;
            Content = content;
        }

        /// <summary>
        /// Gets the photo's media type in this size.
        /// </summary>
        public string ContentType { get; }

        /// <summary>
        /// Gets the photo's bytes.
        /// </summary>
        public Stream Content { get; }
    }
}
