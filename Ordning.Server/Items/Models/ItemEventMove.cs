namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// Where a <see cref="ItemEventKind.Moved"/> event moved its item from and to.
    /// </summary>
    public class ItemEventMove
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
