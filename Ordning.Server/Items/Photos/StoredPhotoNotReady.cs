namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// The store is still making the photo in the size asked for, as it may be shortly after an upload.
    /// </summary>
    public sealed class StoredPhotoNotReady : StoredPhotoResult
    {
    }
}
