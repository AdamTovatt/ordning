namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// Request model for updating an item.
    /// </summary>
    public class UpdateItemRequest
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
        /// Gets the optional properties of the item as key/value pairs.
        /// </summary>
        public Dictionary<string, string>? Properties { get; init; }
    }
}
