using System.Security.Claims;
using EasyReasy.Auth;
using Ordning.Server.Auth;

namespace Ordning.Server.Tests.Auth
{
    /// <summary>
    /// Unit tests for reading the refresh-token family an access token names.
    /// </summary>
    public class SessionFamilyClaimTests
    {
        [Fact]
        public void Of_ReadsTheFamilyEasyReasyAuthPutOnTheToken()
        {
            Assert.Equal("family-1", SessionFamilyClaim.Of(new[] { new Claim(EasyReasyClaimTypes.RefreshFamilyId, "family-1") }));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        public void Of_WithNoFamilyNamed_IsNull(string? value)
        {
            Claim[] claims = value == null ? Array.Empty<Claim>() : new[] { new Claim(EasyReasyClaimTypes.RefreshFamilyId, value) };

            Assert.Null(SessionFamilyClaim.Of(claims));
        }
    }
}
