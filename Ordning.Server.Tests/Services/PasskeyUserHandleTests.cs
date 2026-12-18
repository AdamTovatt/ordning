using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for PasskeyUserHandle, which every passkey keeps for life, so its bytes must never change.
    /// </summary>
    public class PasskeyUserHandleTests
    {
        [Fact]
        public void Of_IsTheIdsSixteenBytesMostSignificantFirst()
        {
            Guid userId = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff");

            Assert.Equal(Convert.FromHexString("00112233445566778899AABBCCDDEEFF"), PasskeyUserHandle.Of(userId));
        }
    }
}
