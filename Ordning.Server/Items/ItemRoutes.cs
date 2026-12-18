namespace Ordning.Server.Items
{
    /// <summary>
    /// Item routes that code outside the controller also needs. The photo URLs the server issues are built from these, so
    /// the URLs and the routes that serve them cannot drift apart.
    /// </summary>
    public static class ItemRoutes
    {
        /// <summary>
        /// The route of <c>ItemController</c>.
        /// </summary>
        public const string Controller = "api/Item";

        /// <summary>
        /// The route, below <see cref="Controller"/>, that sets and removes an item's photo.
        /// </summary>
        public const string Photo = "{id}/photo";

        /// <summary>
        /// The route, below <see cref="Controller"/>, that serves an item's photo in one size.
        /// </summary>
        public const string PhotoOfSize = "{id}/photo/{size}";

        /// <summary>
        /// The query parameter of a photo URL that names the ByteShelf file it serves.
        /// </summary>
        public const string PhotoFileQuery = "file";

        /// <summary>
        /// The query parameter of a photo URL that says when it expires, in seconds since the Unix epoch.
        /// </summary>
        public const string PhotoExpiresQuery = "expires";

        /// <summary>
        /// The query parameter of a photo URL that carries its signature.
        /// </summary>
        public const string PhotoSignatureQuery = "sig";

        /// <summary>
        /// Builds the path that serves item <paramref name="itemId"/>'s photo in the size named <paramref name="sizeName"/>,
        /// by filling in <see cref="PhotoOfSize"/>, so the path follows the route if the route changes.
        /// </summary>
        /// <param name="itemId">The item's id.</param>
        /// <param name="sizeName">The size, as <see cref="Photos.PhotoSizes.NameOf"/> spells it.</param>
        /// <returns>The path, from the server's root.</returns>
        public static string PhotoOfSizePath(Guid itemId, string sizeName)
        {
            string relativePath = PhotoOfSize
                .Replace("{id}", itemId.ToString(), StringComparison.Ordinal)
                .Replace("{size}", sizeName, StringComparison.Ordinal);

            return $"/{Controller}/{relativePath}";
        }
    }
}
