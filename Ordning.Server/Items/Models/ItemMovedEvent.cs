namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// The item was moved to another location, which became its usual one.
    /// </summary>
    public class ItemMovedEvent : ItemEvent
    {
        /// <summary>
        /// Gets the location the item was moved from.
        /// </summary>
        public required ItemEventLocation From { get; init; }

        /// <summary>
        /// Gets the location the item was moved to.
        /// </summary>
        public required ItemEventLocation To { get; init; }
    }
}
