namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// Request model for giving a taken-out item a new note.
    /// </summary>
    public class AddItemNoteRequest
    {
        /// <summary>
        /// Gets or sets the note, which becomes the item's current one.
        /// </summary>
        public string? Note { get; set; }
    }
}
