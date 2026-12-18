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

        [Fact]
        public void ToDomainEvent_WhenAnotherKindNamesLocations_LeavesTheMoveOut()
        {
            ItemEvent itemEvent = Row(ItemEventKindNames.PutBack, "shelf", "Shelf", "garage", "Garage").ToDomainEvent();

            Assert.Equal(ItemEventKind.PutBack, itemEvent.Kind);
            Assert.Null(itemEvent.Move);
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
