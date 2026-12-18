namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// An item taken out of its usual location, to somewhere outside Ordning: when, and its current note.
    /// </summary>
    public class ItemTakeOut
    {
        /// <summary>
        /// Gets when the item was taken out.
        /// </summary>
        public required DateTimeOffset TakenOutAt { get; init; }

        /// <summary>
        /// Gets the item's current note: the newest one given since it was taken out, or null when none was.
        /// </summary>
        public required string? Note { get; init; }
    }
}
