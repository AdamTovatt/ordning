namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// What <see cref="IItemPhotoStore"/> answers when asked for a photo in one size: <see cref="StoredPhoto"/>,
    /// <see cref="StoredPhotoNotReady"/> or <see cref="StoredPhotoMissing"/>. Only how the photo is stored, never whether
    /// the asker may have it.
    /// </summary>
    public abstract class StoredPhotoResult
    {
        private protected StoredPhotoResult()
        {
        }
    }
}
