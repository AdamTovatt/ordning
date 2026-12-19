using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Ordning.Server.Items.Models;

namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// Signs photo URLs with an HMAC-SHA256 over the item, the file, the size and the expiry. The expiry is the end of the
    /// UTC day after the one the URL is issued on, so a URL stays the same all day and lives between one and two days.
    /// </summary>
    public sealed class PhotoUrlSigner : IPhotoUrlSigner
    {
        /// <summary>
        /// How long one expiry window lasts: every URL issued within one window expires at the same moment.
        /// </summary>
        public static readonly TimeSpan Window = TimeSpan.FromDays(1);

        private readonly byte[] _key;
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of the <see cref="PhotoUrlSigner"/> class.
        /// </summary>
        /// <param name="signingKey">The secret the URLs are signed with, <see cref="EnvironmentVariables.PhotoUrlSigningKey"/>.</param>
        /// <param name="timeProvider">The clock the expiry is judged by.</param>
        public PhotoUrlSigner(string signingKey, TimeProvider timeProvider)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(signingKey);
            _key = Encoding.UTF8.GetBytes(signingKey);
            _timeProvider = timeProvider;
        }

        /// <inheritdoc />
        public ItemPhoto Issue(Guid itemId, Guid fileId)
        {
            long windowSeconds = (long)Window.TotalSeconds;
            long windowStart = _timeProvider.GetUtcNow().ToUnixTimeSeconds() / windowSeconds * windowSeconds;
            long expires = windowStart + (2 * windowSeconds);

            return new ItemPhoto
            {
                ThumbnailUrl = UrlFor(itemId, PhotoSize.Thumbnail, fileId, expires),
                PreviewUrl = UrlFor(itemId, PhotoSize.Preview, fileId, expires),
            };
        }

        /// <inheritdoc />
        public TimeSpan? Verify(SignedPhotoLink link)
        {
            long remainingSeconds = link.Expires - _timeProvider.GetUtcNow().ToUnixTimeSeconds();
            if (remainingSeconds <= 0)
            {
                return null;
            }

            byte[] expected = Encoding.ASCII.GetBytes(Sign(link.ItemId, link.Size, link.FileId, link.Expires));
            byte[] given = Encoding.ASCII.GetBytes(link.Signature);
            if (!CryptographicOperations.FixedTimeEquals(expected, given))
            {
                return null;
            }

            return TimeSpan.FromSeconds(remainingSeconds);
        }

        private string UrlFor(Guid itemId, PhotoSize size, Guid fileId, long expires)
        {
            string path = ItemRoutes.PhotoOfSizePath(itemId, PhotoSizes.NameOf(size));
            string signature = Sign(itemId, size, fileId, expires);
            return $"{path}?{ItemRoutes.PhotoFileQuery}={fileId:N}&{ItemRoutes.PhotoExpiresQuery}={expires}&{ItemRoutes.PhotoSignatureQuery}={signature}";
        }

        private string Sign(Guid itemId, PhotoSize size, Guid fileId, long expires)
        {
            byte[] signed = Encoding.UTF8.GetBytes($"{itemId:N}|{fileId:N}|{PhotoSizes.NameOf(size)}|{expires}");
            return Base64Url.EncodeToString(HMACSHA256.HashData(_key, signed));
        }
    }
}
