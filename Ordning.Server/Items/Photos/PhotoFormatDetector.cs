using System.Text;

namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// Tells a photo's <see cref="PhotoFormat"/> from its first bytes. The type an upload declares is ignored: a browser
    /// declares none for a HEIC it does not recognize, and a file named as an image may be anything.
    /// </summary>
    public static class PhotoFormatDetector
    {
        /// <summary>
        /// How many bytes from the start of a photo <see cref="Detect"/> needs to tell every format.
        /// </summary>
        public const int HeaderLength = 12;

        private static readonly byte[] JpegSignature = { 0xFF, 0xD8, 0xFF };
        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        /// <summary>
        /// The major brands of an ISO base media file that hold HEVC-coded images.
        /// </summary>
        private static readonly string[] HeicBrands = { "heic", "heix", "hevc", "hevx", "heim", "heis" };

        /// <summary>
        /// The major brands of a HEIF of any other coding.
        /// </summary>
        private static readonly string[] HeifBrands = { "mif1", "msf1" };

        /// <summary>
        /// Tells the format of the photo in <paramref name="content"/> from its first bytes, then puts the stream back where
        /// it was, so the whole photo can still be read from it.
        /// </summary>
        /// <param name="content">The photo, from the stream's current position.</param>
        /// <param name="cancellationToken">Cancels the read.</param>
        /// <returns>The format, or null when the photo is none an item may have.</returns>
        /// <exception cref="ArgumentException">The stream cannot seek, so it could not be put back.</exception>
        public static async Task<PhotoFormat?> DetectAsync(Stream content, CancellationToken cancellationToken)
        {
            if (!content.CanSeek)
            {
                throw new ArgumentException("The photo's stream must be seekable, to read its format before it is stored.", nameof(content));
            }

            long start = content.Position;
            byte[] header = new byte[HeaderLength];
            int read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
            content.Position = start;

            return Detect(header.AsSpan(0, read));
        }

        /// <summary>
        /// Tells the format of a photo that starts with <paramref name="header"/>.
        /// </summary>
        /// <param name="header">The photo's first bytes, <see cref="HeaderLength"/> of them, or all of a shorter photo.</param>
        /// <returns>The format, or null when the photo is none an item may have.</returns>
        public static PhotoFormat? Detect(ReadOnlySpan<byte> header)
        {
            if (header.StartsWith(JpegSignature))
            {
                return PhotoFormat.Jpeg;
            }

            if (header.StartsWith(PngSignature))
            {
                return PhotoFormat.Png;
            }

            if (header.Length >= HeaderLength && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8))
            {
                return PhotoFormat.WebP;
            }

            if (header.Length >= HeaderLength && header[4..8].SequenceEqual("ftyp"u8))
            {
                string brand = Encoding.ASCII.GetString(header[8..12]);
                if (HeicBrands.Contains(brand))
                {
                    return PhotoFormat.Heic;
                }

                if (HeifBrands.Contains(brand))
                {
                    return PhotoFormat.Heif;
                }
            }

            return null;
        }
    }
}
