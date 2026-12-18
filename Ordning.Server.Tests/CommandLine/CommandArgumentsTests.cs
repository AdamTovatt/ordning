using Ordning.Server.CommandLine;

namespace Ordning.Server.Tests.CommandLine
{
    /// <summary>
    /// Unit tests for CommandArguments.
    /// </summary>
    public class CommandArgumentsTests
    {
        [Fact]
        public void Value_TakesTheFlagAndItsValue()
        {
            CommandArguments arguments = new CommandArguments(new[] { "--name", "Ada" });

            Assert.Equal("Ada", arguments.Value("--name"));
            Assert.True(arguments.AllTaken);
        }

        [Fact]
        public void Value_WhenTheFlagIsAbsent_ReturnsNullAndLeavesTheRest()
        {
            CommandArguments arguments = new CommandArguments(new[] { "--name", "Ada" });

            Assert.Null(arguments.Value("--roles"));
            Assert.False(arguments.AllTaken);
        }

        [Fact]
        public void Value_WhenTheNextArgumentIsAFlag_IsNotWellFormed()
        {
            CommandArguments arguments = new CommandArguments(new[] { "--name", "--roles", "write" });

            Assert.Null(arguments.Value("--name"));
            Assert.Equal("write", arguments.Value("--roles"));
            Assert.False(arguments.AllTaken);
        }

        [Fact]
        public void Value_TakesAnEmptyValue()
        {
            CommandArguments arguments = new CommandArguments(new[] { "--roles", string.Empty });

            Assert.Equal(string.Empty, arguments.Value("--roles"));
            Assert.True(arguments.AllTaken);
        }

        [Fact]
        public void Pair_TakesTheFlagAndBothValues()
        {
            CommandArguments arguments = new CommandArguments(new[] { "--set-roles", "ada@example.com", "admin,write" });

            Assert.Equal(new CommandArgumentPair("ada@example.com", "admin,write"), arguments.Pair("--set-roles"));
            Assert.True(arguments.AllTaken);
        }

        [Theory]
        [InlineData("--set-roles", "ada@example.com")]
        [InlineData("--set-roles", "ada@example.com", "--name")]
        [InlineData("--set-roles", "--name", "write")]
        public void Pair_WhenEitherValueIsMissing_IsNotWellFormed(params string[] args)
        {
            CommandArguments arguments = new CommandArguments(args);

            Assert.Null(arguments.Pair("--set-roles"));
            Assert.False(arguments.AllTaken);
        }
    }
}
