using Ordning.Server.Items.Models;
using Ordning.Server.Items.Repositories;

namespace Ordning.Server.Tests.Repositories
{
    /// <summary>
    /// Unit tests for how an <c>item_event</c> row becomes an <see cref="ItemEvent"/>, rows the table's check would
    /// refuse included.
    /// </summary>
    public class ItemEventDbModelTests
    {
        [Fact]
        public void ToDomainEvent_WhenTheKindIsUnknown_Throws()
        {
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Row("lost").ToDomainEvent());

            Assert.Contains("'lost'", exception.Message);
        }

        [Theory]
        [InlineData(null, "Shelf", "garage", "Garage")]
        [InlineData("shelf", null, "garage", "Garage")]
        [InlineData("shelf", "Shelf", null, "Garage")]
        [InlineData("shelf", "Shelf", "garage", null)]
        public void ToDomainEvent_WhenAMoveLacksALocation_Throws(string? fromId, string? fromName, string? toId, string? toName)
        {
            Assert.Throws<InvalidOperationException>(() => Row(ItemEventKindNames.Moved, fromId, fromName, toId, toName).ToDomainEvent());
        }

        [Theory]
        [InlineData(null, "Garage")]
        [InlineData("garage", null)]
        public void ToDomainEvent_WhenAnAddedEventLacksItsLocation_Throws(string? toId, string? toName)
        {
            Assert.Throws<InvalidOperationException>(() => Row(ItemEventKindNames.Added, toId: toId, toName: toName).ToDomainEvent());
        }

        [Fact]
        public void ToDomainEvent_WhenANoteLacksItsNote_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => Row(ItemEventKindNames.Note).ToDomainEvent());
        }

        [Fact]
        public void ToDomainEvent_WhenAnAddedEvent_AnswersWhereTo()
        {
            ItemAddedEvent added = Assert.IsType<ItemAddedEvent>(Row(ItemEventKindNames.Added, toId: "garage", toName: "Garage").ToDomainEvent());

            Assert.Equal("garage", added.To.Id);
            Assert.Equal("Garage", added.To.Name);
        }

        [Fact]
        public void ToDomainEvent_WhenAMove_AnswersWhereFromAndWhereTo()
        {
            ItemMovedEvent moved = Assert.IsType<ItemMovedEvent>(Row(ItemEventKindNames.Moved, "shelf", "Shelf", "garage", "Garage").ToDomainEvent());

            Assert.Equal("shelf", moved.From.Id);
            Assert.Equal("Shelf", moved.From.Name);
            Assert.Equal("garage", moved.To.Id);
            Assert.Equal("Garage", moved.To.Name);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("Lent to Bea")]
        public void ToDomainEvent_WhenATakeOut_AnswersItsNoteIfAny(string? note)
        {
            ItemTakenOutEvent takenOut = Assert.IsType<ItemTakenOutEvent>(Row(ItemEventKindNames.TakenOut, note: note).ToDomainEvent());

            Assert.Equal(note, takenOut.Note);
        }

        [Fact]
        public void ToDomainEvent_WhenANote_AnswersIt()
        {
            ItemNoteEvent noted = Assert.IsType<ItemNoteEvent>(Row(ItemEventKindNames.Note, note: "Bea has it").ToDomainEvent());

            Assert.Equal("Bea has it", noted.Note);
        }

        [Theory]
        [InlineData(ItemEventKindNames.Added, typeof(ItemAddedEvent))]
        [InlineData(ItemEventKindNames.TakenOut, typeof(ItemTakenOutEvent))]
        [InlineData(ItemEventKindNames.Note, typeof(ItemNoteEvent))]
        [InlineData(ItemEventKindNames.PutBack, typeof(ItemPutBackEvent))]
        [InlineData(ItemEventKindNames.Moved, typeof(ItemMovedEvent))]
        public void ToDomainEvent_AnswersTheTypeOfItsKind_WithTheRowsPlaceWhoDidItAndWhen(string kind, Type expected)
        {
            // Every column set, so the row is whole for any kind.
            ItemEventDbModel row = Row(kind, "shelf", "Shelf", "garage", "Garage", note: "Bea has it");

            ItemEvent itemEvent = row.ToDomainEvent();

            Assert.IsType(expected, itemEvent);
            Assert.Equal(row.Id, itemEvent.Id);
            Assert.Equal(row.Seq, itemEvent.Seq);
            Assert.Equal(row.UserName, itemEvent.UserName);
            Assert.Equal(row.OccurredAt, itemEvent.OccurredAt);
        }

        private static ItemEventDbModel Row(string kind, string? fromId = null, string? fromName = null, string? toId = null, string? toName = null, string? note = null)
        {
            return new ItemEventDbModel
            {
                Id = Guid.NewGuid(),
                Seq = 4,
                Kind = kind,
                Note = note,
                FromLocationId = fromId,
                FromLocationName = fromName,
                ToLocationId = toId,
                ToLocationName = toName,
                UserName = "Ada",
                OccurredAt = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero),
            };
        }
    }
}
