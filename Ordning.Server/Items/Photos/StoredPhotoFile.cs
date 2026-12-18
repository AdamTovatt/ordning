namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// A photo file in the store, as <see cref="IItemPhotoStore.ListAsync"/> lists it.
    /// </summary>
    public sealed class StoredPhotoFile
    {
        /// <summary>
        /// Gets the photo's ByteShelf file id, as an item's row names it.
        /// </summary>
        public required Guid FileId { get; init; }

        /// <summary>
        /// Gets when the photo was stored.
        /// </summary>
        public required DateTimeOffset StoredAt { get; init; }
    }
}
