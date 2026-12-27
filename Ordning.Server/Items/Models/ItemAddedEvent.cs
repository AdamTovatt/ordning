namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// The item was added to Ordning, in a location: always the first event of its history.
    /// </summary>
    public class ItemAddedEvent : ItemEvent
    {
        /// <summary>
        /// Gets the location the item was added to.
        /// </summary>
        public required ItemEventLocation To { get; init; }
    }
}
