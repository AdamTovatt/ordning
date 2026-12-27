using System.Text.Json.Serialization;

namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// One entry in an item's history: what happened, when, and who did it. Never changed once recorded. What
    /// happened is the kind of event, written as <c>kind</c> with its name from <see cref="ItemEventKindNames"/>,
    /// and each kind carries only what it records.
    /// </summary>
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
    [JsonDerivedType(typeof(ItemAddedEvent), ItemEventKindNames.Added)]
    [JsonDerivedType(typeof(ItemTakenOutEvent), ItemEventKindNames.TakenOut)]
    [JsonDerivedType(typeof(ItemNoteEvent), ItemEventKindNames.Note)]
    [JsonDerivedType(typeof(ItemPutBackEvent), ItemEventKindNames.PutBack)]
    [JsonDerivedType(typeof(ItemMovedEvent), ItemEventKindNames.Moved)]
    public abstract class ItemEvent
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
        /// Gets the display name, at the time, of the person who did it.
        /// </summary>
        public required string UserName { get; init; }

        /// <summary>
        /// Gets when it happened, by the server's clock.
        /// </summary>
        public required DateTimeOffset OccurredAt { get; init; }
    }
}
