using Ordning.Server.Auth;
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
            Assert.Throws<ArgumentException>(() => UserFields.NormalizeRoles(new[] { UserRole.Write, role }));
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
            Assert.Throws<ArgumentException>(() => UserFields.NormalizeEmail(email));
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

            Assert.Throws<ArgumentException>(() => UserFields.NormalizeEmail(email));
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        [InlineData("Ada\u0000")]
        public void NormalizeDisplayName_WhenRefused_Throws(string displayName)
        {
            Assert.Throws<ArgumentException>(() => UserFields.NormalizeDisplayName(displayName));
        }

        [Fact]
        public void NormalizeDisplayName_WhenLongerThanTheColumn_Throws()
        {
            Assert.Throws<ArgumentException>(() => UserFields.NormalizeDisplayName(new string('a', UserFields.MaxDisplayNameLength + 1)));
        }
    }
}
