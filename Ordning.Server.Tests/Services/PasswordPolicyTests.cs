using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for PasswordPolicy, which has the final say over the client's copy (lib/passwordValidation.ts).
    /// </summary>
    public class PasswordPolicyTests
    {
        [Theory]
        [InlineData("1234567")]
        [InlineData("        ")]
        [InlineData("")]
        public void Validate_WhenShorterThanTheMinimumOrBlank_ThrowsSayingSo(string password)
        {
            InvalidUserInputException exception = Assert.Throws<InvalidUserInputException>(() => PasswordPolicy.Validate(password));

            Assert.Equal("A password must be at least 8 characters long.", exception.Message);
        }

        [Fact]
        public void Validate_WhenAtTheMinimum_Accepts()
        {
            PasswordPolicy.Validate("12345678");
        }

        [Fact]
        public void Validate_WhenExactlyTheMostTheHasherTakes_Accepts()
        {
            // 'é' is two bytes in UTF-8.
            PasswordPolicy.Validate(new string('é', PasswordPolicy.MaximumBytes / 2));
        }

        [Fact]
        public void Validate_WhenOverTheMostTheHasherTakes_ThrowsSayingSo()
        {
            InvalidUserInputException exception = Assert.Throws<InvalidUserInputException>(() => PasswordPolicy.Validate(new string('é', (PasswordPolicy.MaximumBytes / 2) + 1)));

            Assert.Equal("A password must be at most 1024 bytes long in UTF-8.", exception.Message);
        }

        [Fact]
        public void FitsTheHasher_CountsUtf8BytesNotCharacters()
        {
            Assert.True(PasswordPolicy.FitsTheHasher(new string('é', PasswordPolicy.MaximumBytes / 2)));
            Assert.False(PasswordPolicy.FitsTheHasher(new string('é', (PasswordPolicy.MaximumBytes / 2) + 1)));
        }
    }
}
