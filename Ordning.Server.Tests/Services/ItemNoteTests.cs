using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Services;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for ItemNote, the rules every note in an item's history follows.
    /// </summary>
    public class ItemNoteTests
    {
        [Fact]
        public void Optional_WithANoteOfExactlyTheMostItHolds_KeepsIt()
        {
            string note = new string('a', ItemNote.MaxLength);

            Assert.Equal(note, ItemNote.Optional(note));
        }

        [Fact]
        public void Optional_WithANoteTooLongOnlyBeforeItIsTrimmed_KeepsItTrimmed()
        {
            string note = new string('a', ItemNote.MaxLength);

            Assert.Equal(note, ItemNote.Optional($"  {note}  "));
        }

        [Fact]
        public void Optional_WithANoteOneLongerThanItHolds_RefusesSayingHowLongItMayBe()
        {
            InvalidItemInputException refusal = Assert.Throws<InvalidItemInputException>(() => ItemNote.Optional(new string('a', ItemNote.MaxLength + 1)));

            Assert.Equal("A note can be at most 1000 characters long.", refusal.Message);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" \t\n ")]
        public void Optional_WithNoNote_AnswersNull(string? note)
        {
            Assert.Null(ItemNote.Optional(note));
        }

        [Theory]
        [InlineData(null)]
        [InlineData(" \t\n ")]
        public void Required_WithNoNote_RefusesAsRequired(string? note)
        {
            InvalidItemInputException refusal = Assert.Throws<InvalidItemInputException>(() => ItemNote.Required(note));

            Assert.Equal("A note is required.", refusal.Message);
        }

        [Fact]
        public void Required_WithANote_KeepsItTrimmed()
        {
            Assert.Equal("Bea has it", ItemNote.Required("  Bea has it\n"));
        }
    }
}
