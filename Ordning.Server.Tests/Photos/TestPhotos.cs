using System.Text;

namespace Ordning.Server.Tests.Photos
{
    /// <summary>
    /// Bytes that start as each kind of photo does, which is all the server reads of a photo: ByteShelf makes its smaller sizes.
    /// </summary>
    internal static class TestPhotos
    {
        public static byte[] Jpeg { get; } = { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00, 0x2A };

        public static byte[] Png { get; } = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52 };

        public static byte[] WebP { get; } = Encoding.ASCII.GetBytes("RIFF$\u0000\u0000\u0000WEBPVP8 ");

        public static byte[] Heic { get; } = IsoMedia("heic");

        /// <summary>
        /// The start of an ISO base media file of the major brand <paramref name="brand"/>.
        /// </summary>
        public static byte[] IsoMedia(string brand)
        {
            return Encoding.ASCII.GetBytes($"\u0000\u0000\u0000\u0018ftyp{brand}\u0000\u0000\u0000\u0000mif1");
        }
    }
}
