using Microsoft.Extensions.Time.Testing;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Tests.TestUtilities;
using static Ordning.Server.Tests.Photos.TestPhotoLinks;

namespace Ordning.Server.Tests.Photos
{
    /// <summary>
    /// Unit tests for PhotoUrlSigner.
    /// </summary>
    public class PhotoUrlSignerTests
    {
        private static readonly DateTimeOffset IssuedAt = new DateTimeOffset(2026, 12, 18, 13, 30, 0, TimeSpan.Zero);

        private FakeTimeProvider TimeProvider { get; } = new FakeTimeProvider(IssuedAt);
        private PhotoUrlSigner Signer { get; }

        public PhotoUrlSignerTests()
        {
            Signer = new PhotoUrlSigner(TestPhotoSettings.PhotoUrlSigningKey, TimeProvider);
        }

        [Fact]
        public void Issue_WhenVerified_AcceptsBothUrls()
        {
            // Arrange
            Guid itemId = Guid.NewGuid();
            Guid fileId = Guid.NewGuid();

            // Act
            ItemPhoto photo = Signer.Issue(itemId, fileId);

            // Assert
            SignedPhotoLink thumbnail = LinkFrom(photo.ThumbnailUrl);
            SignedPhotoLink preview = LinkFrom(photo.PreviewUrl);
            Assert.Equal(PhotoSize.Thumbnail, thumbnail.Size);
            Assert.Equal(PhotoSize.Preview, preview.Size);
            Assert.Equal(itemId, thumbnail.ItemId);
            Assert.Equal(fileId, thumbnail.FileId);
            Assert.NotNull(Signer.Verify(thumbnail));
            Assert.NotNull(Signer.Verify(preview));
        }

        [Fact]
        public void Issue_Always_AnswersUrlsOnTheItemPhotoRoute()
        {
            // Arrange
            Guid itemId = Guid.NewGuid();

            // Act
            ItemPhoto photo = Signer.Issue(itemId, Guid.NewGuid());

            // Assert
            Assert.StartsWith($"/api/Item/{itemId}/photo/thumbnail?", photo.ThumbnailUrl);
            Assert.StartsWith($"/api/Item/{itemId}/photo/preview?", photo.PreviewUrl);
        }

        [Fact]
        public void Issue_WithinOneUtcDay_AnswersTheSameUrls()
        {
            // Arrange
            Guid itemId = Guid.NewGuid();
            Guid fileId = Guid.NewGuid();
            FakeTimeProvider timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 12, 18, 0, 0, 0, TimeSpan.Zero));
            PhotoUrlSigner signer = new PhotoUrlSigner(TestPhotoSettings.PhotoUrlSigningKey, timeProvider);
            ItemPhoto atStartOfDay = signer.Issue(itemId, fileId);

            // Act
            timeProvider.SetUtcNow(new DateTimeOffset(2026, 12, 18, 23, 59, 59, TimeSpan.Zero));
            ItemPhoto atEndOfDay = signer.Issue(itemId, fileId);

            // Assert
            Assert.Equal(atStartOfDay.ThumbnailUrl, atEndOfDay.ThumbnailUrl);
            Assert.Equal(atStartOfDay.PreviewUrl, atEndOfDay.PreviewUrl);
        }

        [Fact]
        public void Issue_OnTheNextUtcDay_AnswersNewUrls()
        {
            // Arrange
            Guid itemId = Guid.NewGuid();
            Guid fileId = Guid.NewGuid();
            ItemPhoto today = Signer.Issue(itemId, fileId);

            // Act
            TimeProvider.Advance(TimeSpan.FromDays(1));
            ItemPhoto tomorrow = Signer.Issue(itemId, fileId);

            // Assert
            Assert.NotEqual(today.ThumbnailUrl, tomorrow.ThumbnailUrl);
        }

        [Fact]
        public void Issue_ForAnotherFile_AnswersOtherUrls()
        {
            // Arrange
            Guid itemId = Guid.NewGuid();

            // Act
            ItemPhoto first = Signer.Issue(itemId, Guid.NewGuid());
            ItemPhoto second = Signer.Issue(itemId, Guid.NewGuid());

            // Assert
            Assert.NotEqual(first.ThumbnailUrl, second.ThumbnailUrl);
            Assert.NotEqual(first.PreviewUrl, second.PreviewUrl);
        }

        [Fact]
        public void Issue_Always_ExpiresAtTheEndOfTheNextUtcDay()
        {
            // Act
            SignedPhotoLink link = LinkFrom(Signer.Issue(Guid.NewGuid(), Guid.NewGuid()).ThumbnailUrl);

            // Assert
            DateTimeOffset endOfNextDay = new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);
            Assert.Equal(endOfNextDay.ToUnixTimeSeconds(), link.Expires);
        }

        [Fact]
        public void Verify_WhenValid_AnswersTheTimeLeftUntilExpiry()
        {
            // Arrange
            SignedPhotoLink link = LinkFrom(Signer.Issue(Guid.NewGuid(), Guid.NewGuid()).ThumbnailUrl);

            // Act
            TimeSpan? result = Signer.Verify(link);

            // Assert
            DateTimeOffset endOfNextDay = new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);
            Assert.Equal(endOfNextDay - IssuedAt, result);
        }

        [Fact]
        public void Verify_WhenExpired_Refuses()
        {
            // Arrange
            SignedPhotoLink link = LinkFrom(Signer.Issue(Guid.NewGuid(), Guid.NewGuid()).ThumbnailUrl);

            // Act
            TimeProvider.SetUtcNow(DateTimeOffset.FromUnixTimeSeconds(link.Expires));
            TimeSpan? result = Signer.Verify(link);

            // Assert
            Assert.Null(result);
        }

        [Fact]
        public void Verify_JustBeforeExpiry_Accepts()
        {
            // Arrange
            SignedPhotoLink link = LinkFrom(Signer.Issue(Guid.NewGuid(), Guid.NewGuid()).ThumbnailUrl);

            // Act
            TimeProvider.SetUtcNow(DateTimeOffset.FromUnixTimeSeconds(link.Expires - 1));
            TimeSpan? result = Signer.Verify(link);

            // Assert
            Assert.Equal(TimeSpan.FromSeconds(1), result);
        }

        [Theory]
        [InlineData("item")]
        [InlineData("file")]
        [InlineData("size")]
        [InlineData("expires")]
        [InlineData("signature")]
        public void Verify_WhenAnyPartIsChanged_Refuses(string changedPart)
        {
            // Arrange
            SignedPhotoLink issued = LinkFrom(Signer.Issue(Guid.NewGuid(), Guid.NewGuid()).ThumbnailUrl);
            SignedPhotoLink changed = new SignedPhotoLink
            {
                ItemId = changedPart == "item" ? Guid.NewGuid() : issued.ItemId,
                FileId = changedPart == "file" ? Guid.NewGuid() : issued.FileId,
                Size = changedPart == "size" ? PhotoSize.Preview : issued.Size,
                Expires = changedPart == "expires" ? issued.Expires + (long)TimeSpan.FromDays(1).TotalSeconds : issued.Expires,
                Signature = changedPart == "signature" ? ChangeFirstCharacter(issued.Signature) : issued.Signature,
            };

            // Act
            TimeSpan? result = Signer.Verify(changed);

            // Assert
            Assert.Null(result);
        }

        [Fact]
        public void Verify_WhenSignedWithAnotherKey_Refuses()
        {
            // Arrange
            PhotoUrlSigner otherSigner = new PhotoUrlSigner("another-photo-url-signing-key-for-the-tests", TimeProvider);
            SignedPhotoLink link = LinkFrom(otherSigner.Issue(Guid.NewGuid(), Guid.NewGuid()).ThumbnailUrl);

            // Act
            TimeSpan? result = Signer.Verify(link);

            // Assert
            Assert.Null(result);
        }

        [Fact]
        public void Verify_WhenSignatureIsEmpty_Refuses()
        {
            // Arrange
            SignedPhotoLink issued = LinkFrom(Signer.Issue(Guid.NewGuid(), Guid.NewGuid()).ThumbnailUrl);
            SignedPhotoLink unsigned = new SignedPhotoLink
            {
                ItemId = issued.ItemId,
                FileId = issued.FileId,
                Size = issued.Size,
                Expires = issued.Expires,
                Signature = string.Empty,
            };

            // Act
            TimeSpan? result = Signer.Verify(unsigned);

            // Assert
            Assert.Null(result);
        }

        private static string ChangeFirstCharacter(string value)
        {
            char changed = value[0] == 'A' ? 'B' : 'A';
            return changed + value[1..];
        }
    }
}
