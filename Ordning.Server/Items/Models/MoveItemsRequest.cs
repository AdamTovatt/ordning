namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// Request model for moving items.
    /// </summary>
    public class MoveItemsRequest
    {
        /// <summary>
        /// Gets the unique identifiers of the items to move.
        /// </summary>
        public IEnumerable<Guid> ItemIds { get; init; } = Array.Empty<Guid>();

        /// <summary>
        /// Gets the unique identifier of the new location.
        /// </summary>
        public required string NewLocationId { get; init; }
    }
}
