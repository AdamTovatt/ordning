namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// The item was taken out of its usual location, to somewhere outside Ordning.
    /// </summary>
    public class ItemTakenOutEvent : ItemEvent
    {
        /// <summary>
        /// Gets why it was taken out; null when no note was given.
        /// </summary>
        public required string? Note { get; init; }
    }
}
