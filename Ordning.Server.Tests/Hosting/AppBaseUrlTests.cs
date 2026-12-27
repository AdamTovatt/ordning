using Ordning.Server.Hosting;

namespace Ordning.Server.Tests.Hosting
{
    /// <summary>
    /// Unit tests for AppBaseUrl, the origin every passkey is bound to.
    /// </summary>
    public class AppBaseUrlTests
    {
        [Theory]
        [InlineData("https://ordning.example.com", "https://ordning.example.com")]
        [InlineData("https://ordning.example.com/", "https://ordning.example.com")]
        [InlineData("https://Ordning.Example.COM:443", "https://ordning.example.com")]
        [InlineData("https://localhost:8443", "https://localhost:8443")]
        [InlineData("http://localhost:44903", "http://localhost:44903")]
        public void Parse_AnOrigin_IsItAsTheBrowserSpellsIt(string value, string origin)
        {
            Assert.Equal(origin, AppBaseUrl.Parse(value).GetLeftPart(UriPartial.Authority));
        }

        [Theory]
        [InlineData("http://ordning.example.com", "an https:// origin")]
        [InlineData("http://localhost.example.com", "an https:// origin")]
        [InlineData("http://127.0.0.1:44903", "an https:// origin")]
        [InlineData("ftp://localhost", "an https:// origin")]
        [InlineData("ordning.example.com", "an https:// origin")]
        [InlineData("", "an https:// origin")]
        [InlineData("https://198.51.100.7", "a domain name")]
        [InlineData("https://ordning.example.com/app", "no path")]
        [InlineData("https://ordning.example.com/?x=1", "no path")]
        [InlineData("https://user@ordning.example.com", "no path")]
        public void Parse_WhenItIsNoOriginAPasskeyCanBeBoundTo_ThrowsSayingWhy(string value, string why)
        {
            ArgumentException exception = Assert.Throws<ArgumentException>(() => AppBaseUrl.Parse(value));

            Assert.StartsWith("APP_BASE_URL must", exception.Message);
            Assert.Contains(why, exception.Message);
        }
    }
}
