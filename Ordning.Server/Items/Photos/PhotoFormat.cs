namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// A kind of image an item's photo may be, as <see cref="PhotoFormatDetector"/> reads it from the photo's bytes.
    /// </summary>
    public sealed class PhotoFormat
    {
        /// <summary>
        /// A JPEG.
        /// </summary>
        public static readonly PhotoFormat Jpeg = new PhotoFormat("image/jpeg", "jpg");

        /// <summary>
        /// A PNG.
        /// </summary>
        public static readonly PhotoFormat Png = new PhotoFormat("image/png", "png");

        /// <summary>
        /// A WebP.
        /// </summary>
        public static readonly PhotoFormat WebP = new PhotoFormat("image/webp", "webp");

        /// <summary>
        /// A HEIC: a HEIF holding HEVC-coded images, as iPhones take them.
        /// </summary>
        public static readonly PhotoFormat Heic = new PhotoFormat("image/heic", "heic");

        /// <summary>
        /// A HEIF of any other coding.
        /// </summary>
        public static readonly PhotoFormat Heif = new PhotoFormat("image/heif", "heif");

        private PhotoFormat(string contentType, string extension)
        {
            ContentType = contentType;
            Extension = extension;
        }

        /// <summary>
        /// Gets the media type the photo is stored with.
        /// </summary>
        public string ContentType { get; }

        /// <summary>
        /// Gets the extension the photo's file name ends in, without the dot.
        /// </summary>
        public string Extension { get; }

        /// <summary>
        /// Gets the media type.
        /// </summary>
        /// <returns>The media type.</returns>
        public override string ToString()
        {
            return ContentType;
        }
    }
}
