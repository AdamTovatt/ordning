using Ordning.Server.ByteShelf;

namespace Ordning.Server.Tests.ByteShelf
{
    /// <summary>
    /// Unit tests for ByteShelfAddress.
    /// </summary>
    public class ByteShelfAddressTests
    {
        [Theory]
        [InlineData("https://byteshelf.example", "https://byteshelf.example/")]
        [InlineData("https://byteshelf.example/", "https://byteshelf.example/")]
        [InlineData("http://192.168.1.10:5000", "http://192.168.1.10:5000/")]
        [InlineData("https://example.com/byteshelf", "https://example.com/byteshelf/")]
        [InlineData("https://example.com/byteshelf/", "https://example.com/byteshelf/")]
        public void Parse_WhenHttpUrl_AnswersItEndingInSlash(string value, string expected)
        {
            // Act
            Uri address = ByteShelfAddress.Parse(value);

            // Assert
            Assert.Equal(expected, address.AbsoluteUri);
        }

        [Theory]
        [InlineData("")]
        [InlineData("byteshelf.example")]
        [InlineData("/api")]
        [InlineData("ftp://byteshelf.example/")]
        [InlineData("file:///var/byteshelf")]
        public void Parse_WhenNoHttpUrl_ThrowsNamingTheVariable(string value)
        {
            // Act
            ArgumentException exception = Assert.Throws<ArgumentException>(() => ByteShelfAddress.Parse(value));

            // Assert
            Assert.Contains("BYTESHELF_URL", exception.Message);
        }
    }
}
