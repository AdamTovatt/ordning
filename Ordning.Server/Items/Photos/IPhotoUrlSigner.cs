using Ordning.Server.Items.Models;

namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// Issues the signed URLs of an item's photo, and checks that a request's URL is one the server issued.
    /// </summary>
    public interface IPhotoUrlSigner
    {
        /// <summary>
        /// Issues the URLs of item <paramref name="itemId"/>'s photo, the ByteShelf file <paramref name="fileId"/>. They are the
        /// same for every call within one expiry window, so a browser's cache keeps serving them, and change with the file.
        /// </summary>
        /// <param name="itemId">The item's id.</param>
        /// <param name="fileId">The ByteShelf file id of the item's photo.</param>
        /// <returns>The photo's URLs.</returns>
        ItemPhoto Issue(Guid itemId, Guid fileId);

        /// <summary>
        /// Tells whether <paramref name="link"/> is one the server issued and has not expired.
        /// </summary>
        /// <param name="link">What the request carries.</param>
        /// <returns>How long the link stays valid, or null when it is not the server's or has expired.</returns>
        TimeSpan? Verify(SignedPhotoLink link);
    }
}
