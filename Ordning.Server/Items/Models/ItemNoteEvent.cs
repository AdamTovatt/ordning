namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// A new note was given while the item was out, replacing the current one.
    /// </summary>
    public class ItemNoteEvent : ItemEvent
    {
        /// <summary>
        /// Gets the note.
        /// </summary>
        public required string Note { get; init; }
    }
}
