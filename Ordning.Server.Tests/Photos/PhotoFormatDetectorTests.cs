using System.Text;
using Ordning.Server.Items.Photos;
using Ordning.Server.Tests.TestUtilities;

namespace Ordning.Server.Tests.Photos
{
    /// <summary>
    /// Unit tests for PhotoFormatDetector.
    /// </summary>
    public class PhotoFormatDetectorTests
    {
        [Fact]
        public void Detect_WhenJpeg_AnswersJpeg()
        {
            Assert.Same(PhotoFormat.Jpeg, PhotoFormatDetector.Detect(TestPhotos.Jpeg));
        }

        [Fact]
        public void Detect_WhenPng_AnswersPng()
        {
            Assert.Same(PhotoFormat.Png, PhotoFormatDetector.Detect(TestPhotos.Png));
        }

        [Fact]
        public void Detect_WhenWebP_AnswersWebP()
        {
            Assert.Same(PhotoFormat.WebP, PhotoFormatDetector.Detect(TestPhotos.WebP));
        }

        [Theory]
        [InlineData("heic")]
        [InlineData("heix")]
        [InlineData("hevc")]
        [InlineData("hevx")]
        [InlineData("heim")]
        [InlineData("heis")]
        public void Detect_WhenHeicBrand_AnswersHeic(string brand)
        {
            Assert.Same(PhotoFormat.Heic, PhotoFormatDetector.Detect(TestPhotos.IsoMedia(brand)));
        }

        [Theory]
        [InlineData("mif1")]
        [InlineData("msf1")]
        public void Detect_WhenOtherHeifBrand_AnswersHeif(string brand)
        {
            Assert.Same(PhotoFormat.Heif, PhotoFormatDetector.Detect(TestPhotos.IsoMedia(brand)));
        }

        [Theory]
        [MemberData(nameof(NoPhotos))]
        public void Detect_WhenNoPhotoAnItemMayHave_AnswersNull(string description, byte[] content)
        {
            // The description names the case in the theory's display name.
            _ = description;
            Assert.Null(PhotoFormatDetector.Detect(content));
        }

        [Fact]
        public async Task DetectAsync_FromTheStreamsPosition_TellsTheFormatAndPutsTheStreamBack()
        {
            // Arrange
            using MemoryStream content = new MemoryStream(new byte[] { 1, 2, 3 }.Concat(TestPhotos.Png).ToArray());
            content.Position = 3;

            // Act
            PhotoFormat? format = await PhotoFormatDetector.DetectAsync(content, CancellationToken.None);

            // Assert
            Assert.Same(PhotoFormat.Png, format);
            Assert.Equal(3, content.Position);
        }

        [Fact]
        public async Task DetectAsync_WhenShorterThanAHeader_TellsFromWhatThereIs()
        {
            // Arrange
            using MemoryStream content = new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF });

            // Act
            PhotoFormat? format = await PhotoFormatDetector.DetectAsync(content, CancellationToken.None);

            // Assert
            Assert.Same(PhotoFormat.Jpeg, format);
            Assert.Equal(0, content.Position);
        }

        [Fact]
        public async Task DetectAsync_WhenTheStreamCannotSeek_Throws()
        {
            // Arrange
            using UnseekableStream content = new UnseekableStream(TestPhotos.Jpeg);

            // Act & Assert
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => PhotoFormatDetector.DetectAsync(content, CancellationToken.None));
            Assert.Equal("content", exception.ParamName);
        }

        [Fact]
        public void ContentTypeAndExtension_OfEachFormat_AreItsMediaTypeAndFileExtension()
        {
            Assert.Equal(("image/jpeg", "jpg"), (PhotoFormat.Jpeg.ContentType, PhotoFormat.Jpeg.Extension));
            Assert.Equal(("image/png", "png"), (PhotoFormat.Png.ContentType, PhotoFormat.Png.Extension));
            Assert.Equal(("image/webp", "webp"), (PhotoFormat.WebP.ContentType, PhotoFormat.WebP.Extension));
            Assert.Equal(("image/heic", "heic"), (PhotoFormat.Heic.ContentType, PhotoFormat.Heic.Extension));
            Assert.Equal(("image/heif", "heif"), (PhotoFormat.Heif.ContentType, PhotoFormat.Heif.Extension));
        }

        public static TheoryData<string, byte[]> NoPhotos()
        {
            return new TheoryData<string, byte[]>
            {
                { "nothing", Array.Empty<byte>() },
                { "a JPEG's first two bytes", new byte[] { 0xFF, 0xD8 } },
                { "a GIF", Encoding.ASCII.GetBytes("GIF89a\u0001\u0000\u0001\u0000\u0000\u0000") },
                { "a WAVE, which is a RIFF too", Encoding.ASCII.GetBytes("RIFF$\u0000\u0000\u0000WAVEfmt ") },
                { "an MP4, which is an ISO media file too", TestPhotos.IsoMedia("isom") },
                { "text", Encoding.ASCII.GetBytes("hello, world, this is text") },
            };
        }
    }
}
