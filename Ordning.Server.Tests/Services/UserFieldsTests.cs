using Ordning.Server.Auth;
using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for UserFields, the rules every path that makes or changes an account checks.
    /// </summary>
    public class UserFieldsTests
    {
        [Fact]
        public void NormalizeRoles_ChecksEachRoleAndReturnsTheSetInAFixedOrder()
        {
            IReadOnlyList<string> result = UserFields.NormalizeRoles(new[] { UserRole.Write, UserRole.Admin, UserRole.Write });

            Assert.Equal(new[] { UserRole.Admin, UserRole.Write }, result);
        }

        [Theory]
        [InlineData("owner")]
        [InlineData("Admin")]
        [InlineData("")]
        public void NormalizeRoles_WhenARoleIsNotOneOfTheRoles_Throws(string role)
        {
            Assert.Throws<InvalidUserInputException>(() => UserFields.NormalizeRoles(new[] { UserRole.Write, role }));
        }

        [Fact]
        public void NormalizeRoles_WhenNone_ReturnsNoRoles()
        {
            Assert.Empty(UserFields.NormalizeRoles(Array.Empty<string>()));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not-an-email")]
        public void NormalizeEmail_WhenNotAnEmail_Throws(string email)
        {
            Assert.Throws<InvalidUserInputException>(() => UserFields.NormalizeEmail(email));
        }

        [Fact]
        public void NormalizeEmail_TrimsIt()
        {
            Assert.Equal("ada@example.com", UserFields.NormalizeEmail("  ada@example.com "));
        }

        [Fact]
        public void NormalizeEmail_WhenLongerThanTheColumn_Throws()
        {
            string email = new string('a', UserFields.MaxEmailLength - "@x.se".Length + 1) + "@x.se";

            Assert.Throws<InvalidUserInputException>(() => UserFields.NormalizeEmail(email));
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        [InlineData("Ada\u0000")]
        public void NormalizeDisplayName_WhenRefused_Throws(string displayName)
        {
            Assert.Throws<InvalidUserInputException>(() => UserFields.NormalizeDisplayName(displayName));
        }

        [Fact]
        public void NormalizeDisplayName_WhenLongerThanTheColumn_Throws()
        {
            Assert.Throws<InvalidUserInputException>(() => UserFields.NormalizeDisplayName(new string('a', UserFields.MaxDisplayNameLength + 1)));
        }

        [Fact]
        public void NormalizePasskeyName_TrimsIt()
        {
            Assert.Equal("Work laptop", UserFields.NormalizePasskeyName("  Work laptop "));
        }

        [Theory]
        [InlineData("", "A passkey's name is required.")]
        [InlineData("   ", "A passkey's name is required.")]
        [InlineData("Phone\u0007", "A passkey's name cannot hold control characters.")]
        public void NormalizePasskeyName_WhenRefused_ThrowsSayingWhy(string name, string message)
        {
            InvalidUserInputException exception = Assert.Throws<InvalidUserInputException>(() => UserFields.NormalizePasskeyName(name));

            Assert.Equal(message, exception.Message);
        }

        [Fact]
        public void NormalizePasskeyName_TakesTheColumnsWidthAndNoMore()
        {
            Assert.Equal(UserFields.MaxPasskeyNameLength, UserFields.NormalizePasskeyName(new string('a', UserFields.MaxPasskeyNameLength)).Length);
            Assert.Throws<InvalidUserInputException>(() => UserFields.NormalizePasskeyName(new string('a', UserFields.MaxPasskeyNameLength + 1)));
        }
    }
}
