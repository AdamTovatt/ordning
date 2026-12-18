using EasyReasy.Database;
using Moq;
using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Repositories;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for PasskeyService. What it writes is tested against the database in PasskeyRepositoryTests.
    /// </summary>
    public class PasskeyServiceTests
    {
        private Mock<IPasskeyRepository> MockPasskeys { get; } = new Mock<IPasskeyRepository>();
        private PasskeyService Service { get; }
        private Guid UserId { get; } = Guid.NewGuid();
        private Guid PasskeyId { get; } = Guid.NewGuid();

        public PasskeyServiceTests()
        {
            Service = new PasskeyService(MockPasskeys.Object);
        }

        [Fact]
        public async Task RenameAsync_StoresTheNameTrimmed()
        {
            MockPasskeys.Setup(r => r.RenameAsync(UserId, PasskeyId, "Work laptop", It.IsAny<IDbSession?>())).ReturnsAsync(true);

            await Service.RenameAsync(UserId, PasskeyId, "  Work laptop ");

            MockPasskeys.Verify(r => r.RenameAsync(UserId, PasskeyId, "Work laptop", It.IsAny<IDbSession?>()), Times.Once);
        }

        [Fact]
        public async Task RenameAsync_WhenTheNameIsRefused_ThrowsBeforeWriting()
        {
            await Assert.ThrowsAsync<InvalidUserInputException>(() => Service.RenameAsync(UserId, PasskeyId, "   "));

            MockPasskeys.Verify(r => r.RenameAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<IDbSession?>()), Times.Never);
        }

        [Fact]
        public async Task RenameAsync_WhenTheAccountHasNoSuchPasskey_ThrowsPasskeyNotFound()
        {
            MockPasskeys.Setup(r => r.RenameAsync(UserId, PasskeyId, "Phone", It.IsAny<IDbSession?>())).ReturnsAsync(false);

            await Assert.ThrowsAsync<PasskeyNotFoundException>(() => Service.RenameAsync(UserId, PasskeyId, "Phone"));
        }

        [Fact]
        public async Task RemoveAsync_WhenTheAccountHasNoSuchPasskey_ThrowsPasskeyNotFound()
        {
            MockPasskeys.Setup(r => r.DeleteAsync(UserId, PasskeyId, It.IsAny<IDbSession?>())).ReturnsAsync(false);

            await Assert.ThrowsAsync<PasskeyNotFoundException>(() => Service.RemoveAsync(UserId, PasskeyId));
        }

        [Fact]
        public async Task RemoveAsync_RemovesTheAccountsPasskey()
        {
            MockPasskeys.Setup(r => r.DeleteAsync(UserId, PasskeyId, It.IsAny<IDbSession?>())).ReturnsAsync(true);

            await Service.RemoveAsync(UserId, PasskeyId);

            // Removing answers nothing, so the delete it asks of the repository is all there is to see.
            MockPasskeys.Verify(r => r.DeleteAsync(UserId, PasskeyId, It.IsAny<IDbSession?>()), Times.Once);
        }
    }
}
