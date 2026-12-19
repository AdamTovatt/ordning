namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// Represents an item in the system.
    /// </summary>
    public class Item
    {
        /// <summary>
        /// Gets the unique identifier for the item.
        /// </summary>
        public required Guid Id { get; init; }

        /// <summary>
        /// Gets the name of the item.
        /// </summary>
        public required string Name { get; init; }

        /// <summary>
        /// Gets the description of the item, if any.
        /// </summary>
        public required string? Description { get; init; }

        /// <summary>
        /// Gets the identifier of the item's usual location. A taken-out item keeps it the whole time it is out.
        /// </summary>
        public required string LocationId { get; init; }

        /// <summary>
        /// Gets the optional properties of the item as key/value pairs.
        /// </summary>
        public required IReadOnlyDictionary<string, string> Properties { get; init; }

        /// <summary>
        /// Gets the URLs of the item's photo, or null when it has none.
        /// </summary>
        public required ItemPhoto? Photo { get; init; }

        /// <summary>
        /// Gets the UTC timestamp when the item was created.
        /// </summary>
        public required DateTimeOffset CreatedAt { get; init; }

        /// <summary>
        /// Gets the UTC timestamp when the item was last updated.
        /// </summary>
        public required DateTimeOffset UpdatedAt { get; init; }

        /// <summary>
        /// Gets when the item was taken out of its usual location and why, as its history says; null while it is
        /// in its usual location.
        /// </summary>
        public required ItemTakeOut? TakeOut { get; init; }

        /// <summary>
        /// Gets the seq of the latest event in the item's history, 0 when it has none. A write to its history sends
        /// it back as the seq it expects, and is refused when the history has gone on since.
        /// </summary>
        public required int LastSeq { get; init; }
    }
}
