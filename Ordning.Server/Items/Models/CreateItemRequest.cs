namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// Request model for creating an item.
    /// </summary>
    public class CreateItemRequest
    {
        /// <summary>
        /// Gets the name of the item.
        /// </summary>
        public required string Name { get; init; }

        /// <summary>
        /// Gets the description of the item.
        /// </summary>
        public string? Description { get; init; }

        /// <summary>
        /// Gets the location identifier where the item is stored.
        /// </summary>
        public required string LocationId { get; init; }

        /// <summary>
        /// Gets the optional properties of the item as key/value pairs.
        /// </summary>
        public Dictionary<string, string>? Properties { get; init; }
    }
}
