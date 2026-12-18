namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// Collects the photo files no item has: the only thing that deletes photo files, so a crash or a failure at any step of
    /// setting, replacing or removing a photo, or of deleting an item, never leaves a file behind for good.
    /// </summary>
    public interface IItemPhotoSweep
    {
        /// <summary>
        /// Moves to the store's trash every photo file that no item's row names and that was stored long enough before
        /// <paramref name="now"/> that no write still under way can be about to name it.
        /// </summary>
        /// <param name="now">The time the files' age is measured at.</param>
        /// <param name="cancellationToken">Cancels the sweep.</param>
        /// <exception cref="ByteShelf.ByteShelfUnavailableException">ByteShelf did not list the photo files.</exception>
        Task SweepAsync(DateTimeOffset now, CancellationToken cancellationToken);
    }
}
