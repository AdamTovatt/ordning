namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// Where the items' photos are stored: each original as it was uploaded, apart from any other database's, with the store
    /// making the smaller <see cref="PhotoSize"/>s available.
    /// </summary>
    public interface IItemPhotoStore
    {
        /// <summary>
        /// Stores <paramref name="content"/>, read from its current position to its end, as a photo of item
        /// <paramref name="itemId"/>. Photos the item already has are left in place.
        /// </summary>
        /// <param name="itemId">The item's id.</param>
        /// <param name="content">The photo's bytes.</param>
        /// <param name="format">The photo's format, as <see cref="PhotoFormatDetector"/> told it.</param>
        /// <param name="cancellationToken">Cancels the upload.</param>
        /// <returns>The ByteShelf file id of the stored photo, which stays the same wherever the file is moved.</returns>
        /// <exception cref="ByteShelf.ByteShelfUnavailableException">ByteShelf did not store it.</exception>
        Task<Guid> StoreAsync(Guid itemId, Stream content, PhotoFormat format, CancellationToken cancellationToken);

        /// <summary>
        /// Lists every photo file the store holds for this database's items, whether or not an item still has it. A file
        /// stored for another database is never listed.
        /// </summary>
        /// <param name="cancellationToken">Cancels the listing.</param>
        /// <returns>The photo files, in no particular order.</returns>
        /// <exception cref="ByteShelf.ByteShelfUnavailableException">ByteShelf did not answer.</exception>
        Task<IReadOnlyList<StoredPhotoFile>> ListAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Moves the photo <paramref name="fileId"/> to the shelf's trash. Does nothing when it is already gone.
        /// </summary>
        /// <param name="fileId">The photo's ByteShelf file id.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <exception cref="ByteShelf.ByteShelfUnavailableException">ByteShelf did not delete it.</exception>
        Task DeleteAsync(Guid fileId, CancellationToken cancellationToken);

        /// <summary>
        /// Opens the photo <paramref name="fileId"/> in <paramref name="size"/>.
        /// </summary>
        /// <param name="fileId">The photo's ByteShelf file id.</param>
        /// <param name="size">The size to open it in.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns><see cref="StoredPhoto"/>, <see cref="StoredPhotoNotReady"/> or <see cref="StoredPhotoMissing"/>.</returns>
        /// <exception cref="ByteShelf.ByteShelfUnavailableException">ByteShelf did not answer.</exception>
        Task<StoredPhotoResult> OpenAsync(Guid fileId, PhotoSize size, CancellationToken cancellationToken);
    }
}
