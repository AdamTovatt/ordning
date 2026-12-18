namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// How each <see cref="PhotoSize"/> is spelled in a photo's URL.
    /// </summary>
    public static class PhotoSizes
    {
        /// <summary>
        /// Gets the name of <paramref name="size"/> in a photo's URL.
        /// </summary>
        /// <param name="size">The size.</param>
        /// <returns>Its name in a URL.</returns>
        public static string NameOf(PhotoSize size)
        {
            return size switch
            {
                PhotoSize.Thumbnail => "thumbnail",
                PhotoSize.Preview => "preview",
                _ => throw new ArgumentOutOfRangeException(nameof(size), size, "There is no such photo size."),
            };
        }

        /// <summary>
        /// Reads a size's name in a URL, exactly as <see cref="NameOf"/> spells it.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>The size, or null when <paramref name="name"/> names none.</returns>
        public static PhotoSize? Parse(string name)
        {
            return name switch
            {
                "thumbnail" => PhotoSize.Thumbnail,
                "preview" => PhotoSize.Preview,
                _ => null,
            };
        }
    }
}
