namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// One entry in an item's history: what happened, when, and who did it. Never changed once recorded.
    /// </summary>
    public class ItemEvent
    {
        /// <summary>
        /// Gets the event's unique identifier.
        /// </summary>
        public required Guid Id { get; init; }

        /// <summary>
        /// Gets the event's place in its item's history, counting from 1.
        /// </summary>
        public required int Seq { get; init; }

        /// <summary>
        /// Gets what happened.
        /// </summary>
        public required ItemEventKind Kind { get; init; }

        /// <summary>
        /// Gets the note given: always for <see cref="ItemEventKind.Note"/>, when one was for
        /// <see cref="ItemEventKind.TakenOut"/>, and never for the other kinds.
        /// </summary>
        public required string? Note { get; init; }

        /// <summary>
        /// Gets where the item was moved from and to, for <see cref="ItemEventKind.Moved"/> alone.
        /// </summary>
        public required ItemEventMove? Move { get; init; }

        /// <summary>
        /// Gets the location the item was added to, for <see cref="ItemEventKind.Added"/> alone.
        /// </summary>
        public required ItemEventLocation? AddedTo { get; init; }

        /// <summary>
        /// Gets the display name, at the time, of the person who did it.
        /// </summary>
        public required string UserName { get; init; }

        /// <summary>
        /// Gets when it happened, by the server's clock.
        /// </summary>
        public required DateTimeOffset OccurredAt { get; init; }
    }
}
