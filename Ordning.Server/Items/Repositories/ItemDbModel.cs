using Ordning.Server.Items.Models;
using System.Text.Json;

namespace Ordning.Server.Items.Repositories
{
    /// <summary>
    /// Database model representing an item in the database.
    /// </summary>
    public class ItemDbModel
    {
        /// <summary>
        /// Gets or sets the unique identifier for the item.
        /// </summary>
        public Guid Id { get; set; }

        /// <summary>
        /// Gets or sets the name of the item.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the description of the item.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Gets or sets the location identifier where the item is stored.
        /// </summary>
        public string LocationId { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the properties as a JSONB string (stored as JSON object in database).
        /// </summary>
        public string PropertiesJson { get; set; } = "{}";

        /// <summary>
        /// Gets or sets the ByteShelf file id of the item's photo, if it has one.
        /// </summary>
        public Guid? PhotoFileId { get; set; }

        /// <summary>
        /// Gets or sets the UTC timestamp when the item was created.
        /// </summary>
        public DateTimeOffset CreatedAt { get; set; }

        /// <summary>
        /// Gets or sets the UTC timestamp when the item was last updated.
        /// </summary>
        public DateTimeOffset UpdatedAt { get; set; }

        /// <summary>
        /// Gets or sets when the item was taken out, from the <c>item_take_out</c> view; null while it is in its
        /// usual location.
        /// </summary>
        public DateTimeOffset? TakenOutAt { get; set; }

        /// <summary>
        /// Gets or sets the taken-out item's current note, from the <c>item_take_out</c> view.
        /// </summary>
        public string? TakeOutNote { get; set; }

        /// <summary>
        /// Converts the database model to a domain Item model.
        /// </summary>
        /// <param name="photo">The URLs issued for the item's photo, or null when it has none.</param>
        /// <returns>An Item domain model.</returns>
        public Item ToDomainItem(ItemPhoto? photo)
        {
            Dictionary<string, string> properties = new Dictionary<string, string>();
            if (!string.IsNullOrWhiteSpace(PropertiesJson))
            {
                try
                {
                    Dictionary<string, string>? propertiesDict = JsonSerializer.Deserialize<Dictionary<string, string>>(PropertiesJson);
                    properties = propertiesDict ?? new Dictionary<string, string>();
                }
                catch
                {
                    properties = new Dictionary<string, string>();
                }
            }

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
            };
        }
    }
}
