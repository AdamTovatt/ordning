namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// There is no such photo: the item no longer has it, or ByteShelf could not make the size asked for.
    /// </summary>
    public sealed class PhotoMissing : PhotoReadResult
    {
    }
}
