namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// Request model for taking an item out of its usual location.
    /// </summary>
    public class TakeOutItemRequest
    {
        /// <summary>
        /// Gets or sets why the item is being taken out; optional.
        /// </summary>
        public string? Note { get; set; }
    }
}
