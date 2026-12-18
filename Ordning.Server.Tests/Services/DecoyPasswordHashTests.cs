using EasyReasy.Auth;
using Moq;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for DecoyPasswordHash, what a sign-in for an email with no account is checked against.
    /// </summary>
    public class DecoyPasswordHashTests
    {
        [Fact]
        public void Value_IsHashedOnceByTheHasher_OnFirstUse()
        {
            Mock<IPasswordHasher> hasher = new Mock<IPasswordHasher>();
            hasher.Setup(h => h.HashPassword(It.IsAny<string>())).Returns("the decoy");
            DecoyPasswordHash decoy = new DecoyPasswordHash(hasher.Object);
            hasher.Verify(h => h.HashPassword(It.IsAny<string>()), Times.Never);

            Assert.Equal("the decoy", decoy.Value);
            Assert.Equal("the decoy", decoy.Value);

            hasher.Verify(h => h.HashPassword(It.IsAny<string>()), Times.Once);
        }

        [Fact]
        public void Value_IsARealHashThatAGuessedPasswordDoesNotMatch()
        {
            SecurePasswordHasher hasher = new SecurePasswordHasher();
            DecoyPasswordHash decoy = new DecoyPasswordHash(hasher);

            Assert.False(hasher.ValidatePassword(string.Empty, decoy.Value));
            Assert.False(hasher.ValidatePassword("correct horse battery", decoy.Value));
        }
    }
}
