namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// The store has no such photo in the size asked for: the file is gone, or the store could not make that size from it.
    /// </summary>
    public sealed class StoredPhotoMissing : StoredPhotoResult
    {
    }
}
