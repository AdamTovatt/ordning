using Ordning.Server.ByteShelf;

namespace Ordning.Server.Tests.ByteShelf
{
    /// <summary>
    /// Unit tests for ByteShelfKey.
    /// </summary>
    public class ByteShelfKeyTests
    {
        [Fact]
        public void Parse_WhenAKey_AnswersIt()
        {
            // Act
            ByteShelfKey key = ByteShelfKey.Parse("bsk_abc123-XYZ_789");

            // Assert
            Assert.Equal("bsk_abc123-XYZ_789", key.Secret);
        }

        [Theory]
        [InlineData("abc123")]
        [InlineData("BSK_abc123")]
        [InlineData(" bsk_abc123")]
        [InlineData("bsk_abc 123")]
        [InlineData("bsk_abc123\n")]
        public void Parse_WhenNoKey_ThrowsNamingTheVariableNeverTheValue(string value)
        {
            // Act
            ArgumentException exception = Assert.Throws<ArgumentException>(() => ByteShelfKey.Parse(value));

            // Assert
            Assert.Contains("BYTESHELF_KEY", exception.Message);
            Assert.DoesNotContain(value, exception.Message);
        }

        /// <summary>
        /// The message names the prefix a key starts with, which these values are no more than, so only the variable is checked.
        /// </summary>
        [Theory]
        [InlineData("")]
        [InlineData("bsk_")]
        public void Parse_WhenEmptyOrOnlyThePrefix_ThrowsNamingTheVariable(string value)
        {
            // Act
            ArgumentException exception = Assert.Throws<ArgumentException>(() => ByteShelfKey.Parse(value));

            // Assert
            Assert.Contains("BYTESHELF_KEY", exception.Message);
        }

        [Fact]
        public void ToString_Always_LeavesOutTheSecret()
        {
            // Arrange
            ByteShelfKey key = ByteShelfKey.Parse("bsk_abc123");

            // Act
            string text = $"{key}";

            // Assert
            Assert.DoesNotContain("abc123", text);
        }
    }
}
