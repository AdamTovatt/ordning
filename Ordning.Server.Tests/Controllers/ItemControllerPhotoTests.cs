using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ordning.Server.Items.Controllers;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Services;
using Ordning.Server.RateLimiting;
using Ordning.Server.Tests.Photos;

namespace Ordning.Server.Tests.Controllers
{
    /// <summary>
    /// Unit tests for how ItemController answers a request for an item's photo.
    /// </summary>
    public class ItemControllerPhotoTests
    {
        /// <summary>
        /// An expiry the controller only passes on: the service, mocked here, is what checks it.
        /// </summary>
        private const long Expires = 1766188800;

        private const string Signature = "signature";

        private readonly Guid _itemId = Guid.NewGuid();
        private readonly Guid _fileId = Guid.NewGuid();

        private Mock<IItemService> MockItemService { get; } = new Mock<IItemService>(MockBehavior.Strict);
        private ItemController Controller { get; }

        public ItemControllerPhotoTests()
        {
            Controller = new ItemController(MockItemService.Object, NullLogger<ItemController>.Instance)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            };
        }

        [Fact]
        public async Task GetItemPhoto_WhenReady_StreamsItCachedUntilTheUrlExpires()
        {
            // Arrange
            using MemoryStream content = new MemoryStream(new byte[] { 1, 2, 3 });
            ReturnsForPreview(new PhotoReady("image/webp", content, TimeSpan.FromSeconds(90061)));

            // Act
            IActionResult result = await GetPreviewAsync();

            // Assert
            FileStreamResult file = Assert.IsType<FileStreamResult>(result);
            Assert.Equal("image/webp", file.ContentType);
            Assert.Same(content, file.FileStream);
            Assert.Equal("private, max-age=90061, immutable", Controller.Response.Headers.CacheControl.ToString());
        }

        [Fact]
        public async Task GetItemPhoto_WhenNotReady_Answers503WithRetryAfterAndNoCaching()
        {
            // Arrange
            ReturnsForPreview(new PhotoNotReady());

            // Act
            IActionResult result = await GetPreviewAsync();

            // Assert
            StatusCodeResult status = Assert.IsType<StatusCodeResult>(result);
            Assert.Equal(StatusCodes.Status503ServiceUnavailable, status.StatusCode);
            Assert.Equal("5", Controller.Response.Headers.RetryAfter.ToString());
            Assert.Equal("no-store", Controller.Response.Headers.CacheControl.ToString());
        }

        [Fact]
        public async Task GetItemPhoto_WhenMissing_Answers404()
        {
            // Arrange
            ReturnsForPreview(new PhotoMissing());

            // Act
            IActionResult result = await GetPreviewAsync();

            // Assert
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task GetItemPhoto_WhenTheLinkIsRefused_Answers403()
        {
            // Arrange
            ReturnsForPreview(new PhotoLinkRefused());

            // Act
            IActionResult result = await GetPreviewAsync();

            // Assert
            StatusCodeResult status = Assert.IsType<StatusCodeResult>(result);
            Assert.Equal(StatusCodes.Status403Forbidden, status.StatusCode);
        }

        [Theory]
        [InlineData("Preview")]
        [InlineData("0")]
        [InlineData("full")]
        [InlineData("")]
        public async Task GetItemPhoto_WhenTheSizeIsNoneTheRouteServes_Answers404WithoutReadingIt(string size)
        {
            // Act
            IActionResult result = await Controller.GetItemPhoto(_itemId, size, _fileId, Expires, Signature, CancellationToken.None);

            // Assert
            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public void GetItemPhoto_AsDeclared_SkipsTheGlobalRateLimit()
        {
            // A list of items loads one photo per item, which would soon use up the global limit.
            MethodInfo action = typeof(ItemController).GetMethod(nameof(ItemController.GetItemPhoto))
                ?? throw new InvalidOperationException("ItemController has no GetItemPhoto.");

            Assert.NotNull(action.GetCustomAttribute<SkipGlobalRateLimitAttribute>());
        }

        [Fact]
        public async Task SetItemPhoto_WhenItemDoesNotExist_Answers404()
        {
            // Arrange
            MockItemService
                .Setup(s => s.SetPhotoAsync(_itemId, It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((Item?)null);
            using MemoryStream content = new MemoryStream(TestPhotos.Jpeg);
            FormFile photo = new FormFile(content, 0, content.Length, "photo", "photo.jpg");

            // Act
            ActionResult<Item> result = await Controller.SetItemPhoto(_itemId, photo, CancellationToken.None);

            // Assert
            Assert.IsType<NotFoundObjectResult>(result.Result);
        }

        [Fact]
        public async Task RemoveItemPhoto_WhenItemDoesNotExist_Answers404()
        {
            // Arrange
            MockItemService
                .Setup(s => s.RemovePhotoAsync(_itemId))
                .ReturnsAsync((Item?)null);

            // Act
            ActionResult<Item> result = await Controller.RemoveItemPhoto(_itemId);

            // Assert
            Assert.IsType<NotFoundObjectResult>(result.Result);
        }

        private void ReturnsForPreview(PhotoReadResult answer)
        {
            MockItemService
                .Setup(s => s.OpenPhotoAsync(
                    It.Is<SignedPhotoLink>(l => l.ItemId == _itemId && l.Size == PhotoSize.Preview && l.FileId == _fileId && l.Expires == Expires && l.Signature == Signature),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(answer);
        }

        private Task<IActionResult> GetPreviewAsync()
        {
            return Controller.GetItemPhoto(_itemId, "preview", _fileId, Expires, Signature, CancellationToken.None);
        }
    }
}
