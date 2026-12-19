namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// Request model for updating an item.
    /// </summary>
    public class UpdateItemRequest
    {
        /// <summary>
        /// Gets or sets the name of the item.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the description of the item.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Gets or sets the optional properties of the item as key/value pairs.
        /// </summary>
        public Dictionary<string, string>? Properties { get; set; }
    }
}
