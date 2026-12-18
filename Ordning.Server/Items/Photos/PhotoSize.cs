namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// A size an item's photo is served in. ByteShelf makes each from the original, which is never served itself.
    /// </summary>
    public enum PhotoSize
    {
        /// <summary>
        /// ByteShelf's thumbnail, for lists.
        /// </summary>
        Thumbnail,

        /// <summary>
        /// ByteShelf's preview, for the item's page.
        /// </summary>
        Preview,
    }
}
