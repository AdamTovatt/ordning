using Ordning.Server.Hosting;

namespace Ordning.Server.Tests.Hosting
{
    /// <summary>
    /// Unit tests for AppBaseUrl, the origin every passkey is bound to.
    /// </summary>
    public class AppBaseUrlTests
    {
        [Theory]
        [InlineData("https://ordning.sakurapi.se", "https://ordning.sakurapi.se")]
        [InlineData("https://ordning.sakurapi.se/", "https://ordning.sakurapi.se")]
        [InlineData("https://Ordning.Sakurapi.SE:443", "https://ordning.sakurapi.se")]
        [InlineData("https://localhost:55903", "https://localhost:55903")]
        public void Parse_AnOrigin_IsItAsTheBrowserSpellsIt(string value, string origin)
        {
            Assert.Equal(origin, AppBaseUrl.Parse(value).GetLeftPart(UriPartial.Authority));
        }

        [Theory]
        [InlineData("http://ordning.sakurapi.se", "an https:// origin")]
        [InlineData("http://localhost:5196", "an https:// origin")]
        [InlineData("ordning.sakurapi.se", "an https:// origin")]
        [InlineData("", "an https:// origin")]
        [InlineData("https://192.168.68.107", "a domain name")]
        [InlineData("https://ordning.sakurapi.se/app", "no path")]
        [InlineData("https://ordning.sakurapi.se/?x=1", "no path")]
        [InlineData("https://user@ordning.sakurapi.se", "no path")]
        public void Parse_WhenItIsNoOriginAPasskeyCanBeBoundTo_ThrowsSayingWhy(string value, string why)
        {
            ArgumentException exception = Assert.Throws<ArgumentException>(() => AppBaseUrl.Parse(value));

            Assert.StartsWith("APP_BASE_URL must", exception.Message);
            Assert.Contains(why, exception.Message);
        }
    }
}
