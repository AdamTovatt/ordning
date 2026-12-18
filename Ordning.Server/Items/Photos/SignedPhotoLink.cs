namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// The parts of a photo URL that a request carries, for <see cref="IPhotoUrlSigner.Verify"/> to check.
    /// </summary>
    public sealed class SignedPhotoLink
    {
        /// <summary>
        /// Gets the item whose photo is asked for.
        /// </summary>
        public required Guid ItemId { get; init; }

        /// <summary>
        /// Gets the size the photo is asked for in.
        /// </summary>
        public required PhotoSize Size { get; init; }

        /// <summary>
        /// Gets the ByteShelf file the link serves.
        /// </summary>
        public required Guid FileId { get; init; }

        /// <summary>
        /// Gets when the link expires, in seconds since the Unix epoch.
        /// </summary>
        public required long Expires { get; init; }

        /// <summary>
        /// Gets the link's signature, as the request carries it.
        /// </summary>
        public required string Signature { get; init; }
    }
}
