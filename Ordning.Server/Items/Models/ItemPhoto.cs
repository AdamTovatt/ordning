namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// The URLs a browser loads an item's photo from. The server signs them, so they work without a JWT until they expire.
    /// </summary>
    public class ItemPhoto
    {
        /// <summary>
        /// Gets the URL of the photo's thumbnail, for lists.
        /// </summary>
        public string ThumbnailUrl { get; }

        /// <summary>
        /// Gets the URL of the photo's preview, for the item's page.
        /// </summary>
        public string PreviewUrl { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemPhoto"/> class.
        /// </summary>
        /// <param name="thumbnailUrl">The URL of the photo's thumbnail.</param>
        /// <param name="previewUrl">The URL of the photo's preview.</param>
        public ItemPhoto(string thumbnailUrl, string previewUrl)
        {
            ThumbnailUrl = thumbnailUrl;
            PreviewUrl = previewUrl;
        }
    }
}
