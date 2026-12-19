using Ordning.Server.Items.Models;
using System.Text.Json;

namespace Ordning.Server.Items.Repositories
{
    /// <summary>
    /// An item as <see cref="ItemRepository"/> reads it.
    /// </summary>
    public class ItemDbModel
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
        /// Gets the description of the item.
        /// </summary>
        public required string? Description { get; init; }

        /// <summary>
        /// Gets the location identifier where the item is stored.
        /// </summary>
        public required string LocationId { get; init; }

        /// <summary>
        /// Gets the properties as the JSON object the <c>properties</c> column holds.
        /// </summary>
        public required string PropertiesJson { get; init; }

        /// <summary>
        /// Gets the ByteShelf file id of the item's photo, if it has one.
        /// </summary>
        public required Guid? PhotoFileId { get; init; }

        /// <summary>
        /// Gets the UTC timestamp when the item was created.
        /// </summary>
        public required DateTimeOffset CreatedAt { get; init; }

        /// <summary>
        /// Gets the UTC timestamp when the item was last updated.
        /// </summary>
        public required DateTimeOffset UpdatedAt { get; init; }

        /// <summary>
        /// Gets when the item was taken out, from the <c>item_take_out</c> view; null while it is in its usual
        /// location.
        /// </summary>
        public required DateTimeOffset? TakenOutAt { get; init; }

        /// <summary>
        /// Gets the taken-out item's current note, from the <c>item_take_out</c> view.
        /// </summary>
        public required string? TakeOutNote { get; init; }

        /// <summary>
        /// Gets the seq of the item's last event, from the <c>item_last_seq</c> view; 0 when it has none.
        /// </summary>
        public required int LastSeq { get; init; }

        /// <summary>
        /// Gets the seq the item's next event is appended at.
        /// </summary>
        public int NextSeq => LastSeq + 1;

        /// <summary>
        /// Converts the database model to a domain Item model.
        /// </summary>
        /// <param name="photo">The URLs issued for the item's photo, or null when it has none.</param>
        /// <returns>An Item domain model.</returns>
        public Item ToDomainItem(ItemPhoto? photo)
        {
            // The column is JSONB NOT NULL, written only from a Dictionary<string, string>, so it always reads back
            // as one; anything else is a fault, never a value to make the best of.
            Dictionary<string, string> properties = JsonSerializer.Deserialize<Dictionary<string, string>>(PropertiesJson)
                ?? throw new JsonException($"Item {Id}'s properties are JSON null.");

            return new Item
            {
                Id = Id,
                Name = Name,
                Description = Description,
                LocationId = LocationId,
                Properties = properties,
                Photo = photo,
                CreatedAt = CreatedAt,
                UpdatedAt = UpdatedAt,
                TakeOut = TakenOutAt is DateTimeOffset takenOutAt
                    ? new ItemTakeOut { TakenOutAt = takenOutAt, Note = TakeOutNote }
                    : null,
                LastSeq = LastSeq,
            };
        }
    }
}
