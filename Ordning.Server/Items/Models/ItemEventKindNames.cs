namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// The name of each kind of <see cref="ItemEvent"/>, one for the API and the database alike: the JSON writes it
    /// as the event's <c>kind</c> and <c>item_event.kind</c> stores it.
    /// </summary>
    public static class ItemEventKindNames
    {
        /// <summary>The name of <see cref="ItemAddedEvent"/>.</summary>
        public const string Added = "added";

        /// <summary>The name of <see cref="ItemTakenOutEvent"/>.</summary>
        public const string TakenOut = "taken_out";

        /// <summary>The name of <see cref="ItemNoteEvent"/>.</summary>
        public const string Note = "note";

        /// <summary>The name of <see cref="ItemPutBackEvent"/>.</summary>
        public const string PutBack = "put_back";

        /// <summary>The name of <see cref="ItemMovedEvent"/>.</summary>
        public const string Moved = "moved";
    }
}
