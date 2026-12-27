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
        public void ToDomainEvent_WhenAnAddedEvent_AnswersAddedToAndNoMove()
        {
            ItemEvent itemEvent = Row(ItemEventKindNames.Added, toId: "garage", toName: "Garage").ToDomainEvent();

            Assert.Equal(ItemEventKind.Added, itemEvent.Kind);
            Assert.Equal("garage", itemEvent.AddedTo?.Id);
            Assert.Equal("Garage", itemEvent.AddedTo?.Name);
            Assert.Null(itemEvent.Move);
        }

        [Fact]
        public void ToDomainEvent_WhenAMove_LeavesAddedToOut()
        {
            ItemEvent itemEvent = Row(ItemEventKindNames.Moved, "shelf", "Shelf", "garage", "Garage").ToDomainEvent();

            Assert.Equal("garage", itemEvent.Move?.To.Id);
            Assert.Null(itemEvent.AddedTo);
        }

        [Fact]
        public void ToDomainEvent_WhenAnotherKindNamesLocations_LeavesTheMoveAndAddedToOut()
        {
            ItemEvent itemEvent = Row(ItemEventKindNames.PutBack, "shelf", "Shelf", "garage", "Garage").ToDomainEvent();

            Assert.Equal(ItemEventKind.PutBack, itemEvent.Kind);
            Assert.Null(itemEvent.Move);
            Assert.Null(itemEvent.AddedTo);
        }

        private static ItemEventDbModel Row(string kind, string? fromId = null, string? fromName = null, string? toId = null, string? toName = null)
        {
            return new ItemEventDbModel
            {
                Id = Guid.NewGuid(),
                Seq = 1,
                Kind = kind,
                Note = null,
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
