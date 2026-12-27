using Ordning.Server.Items.Models;

namespace Ordning.Server.Items.Repositories
{
    /// <summary>
    /// Database model of a row in <c>item_event</c>, an entry in an item's history.
    /// </summary>
    public class ItemEventDbModel
    {
        /// <summary>Gets the event's id.</summary>
        public required Guid Id { get; init; }

        /// <summary>Gets the event's place in its item's history.</summary>
        public required int Seq { get; init; }

        /// <summary>Gets what happened: one of the <see cref="ItemEventKindNames"/>.</summary>
        public required string Kind { get; init; }

        /// <summary>Gets the note given, if any.</summary>
        public required string? Note { get; init; }

        /// <summary>Gets, for a move, the id of the location moved from.</summary>
        public required string? FromLocationId { get; init; }

        /// <summary>Gets, for a move, the name the location moved from had at the time.</summary>
        public required string? FromLocationName { get; init; }

        /// <summary>Gets, for a move or an <c>added</c> event, the id of the location moved or added to.</summary>
        public required string? ToLocationId { get; init; }

        /// <summary>Gets, for a move or an <c>added</c> event, the name the location moved or added to had at the time.</summary>
        public required string? ToLocationName { get; init; }

        /// <summary>Gets the display name, at the time, of the person who did it.</summary>
        public required string UserName { get; init; }

        /// <summary>Gets when it happened.</summary>
        public required DateTimeOffset OccurredAt { get; init; }

        /// <summary>
        /// Converts the row to a domain <see cref="ItemEvent"/>.
        /// </summary>
        /// <returns>The event.</returns>
        /// <exception cref="InvalidOperationException">The row breaks <c>ck_item_event_kind</c>, which the database does not let happen.</exception>
        public ItemEvent ToDomainEvent()
        {
            ItemEventKind kind = Kind switch
            {
                ItemEventKindNames.Added => ItemEventKind.Added,
                ItemEventKindNames.TakenOut => ItemEventKind.TakenOut,
                ItemEventKindNames.Note => ItemEventKind.Note,
                ItemEventKindNames.PutBack => ItemEventKind.PutBack,
                ItemEventKindNames.Moved => ItemEventKind.Moved,
                _ => throw new InvalidOperationException($"Item event {Id} has the unknown kind '{Kind}'."),
            };

            return new ItemEvent
            {
                Id = Id,
                Seq = Seq,
                Kind = kind,
                Note = Note,
                Move = kind == ItemEventKind.Moved ? ToMove() : null,
                AddedTo = kind == ItemEventKind.Added ? ToDestination() : null,
                UserName = UserName,
                OccurredAt = OccurredAt,
            };
        }

        private ItemEventMove ToMove()
        {
            if (FromLocationId == null || FromLocationName == null)
            {
                throw new InvalidOperationException($"Moved item event {Id} lacks the location it was moved from.");
            }

            return new ItemEventMove
            {
                From = new ItemEventLocation { Id = FromLocationId, Name = FromLocationName },
                To = ToDestination(),
            };
        }

        private ItemEventLocation ToDestination()
        {
            if (ToLocationId == null || ToLocationName == null)
            {
                throw new InvalidOperationException($"Item event {Id} ({Kind}) lacks the location it went to.");
            }

            return new ItemEventLocation { Id = ToLocationId, Name = ToLocationName };
        }
    }
}
