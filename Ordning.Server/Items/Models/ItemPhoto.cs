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
        public required string ThumbnailUrl { get; init; }

        /// <summary>
        /// Gets the URL of the photo's preview, for the item's page.
        /// </summary>
        public required string PreviewUrl { get; init; }
    }
}
