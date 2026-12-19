namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// Request model for putting a taken-out item back in its usual location.
    /// </summary>
    public class PutBackItemRequest
    {
        /// <summary>
        /// Gets or sets the item's <see cref="Item.LastSeq"/> as the caller last saw it.
        /// </summary>
        public required int ExpectedSeq { get; set; }
    }
}
