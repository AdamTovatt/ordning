namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// Request model for moving items.
    /// </summary>
    public class MoveItemsRequest
    {
        /// <summary>
        /// Gets or sets the unique identifiers of the items to move.
        /// </summary>
        public IEnumerable<Guid> ItemIds { get; set; } = Array.Empty<Guid>();

        /// <summary>
        /// Gets or sets the unique identifier of the new location.
        /// </summary>
        public string NewLocationId { get; set; } = string.Empty;
    }
}
