namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// The name of each <see cref="ItemEventKind"/>, one for the API and the database alike: the JSON writes it and
    /// <c>item_event.kind</c> stores it.
    /// </summary>
    public static class ItemEventKindNames
    {
        /// <summary>The name of <see cref="ItemEventKind.Added"/>.</summary>
        public const string Added = "added";

        /// <summary>The name of <see cref="ItemEventKind.TakenOut"/>.</summary>
        public const string TakenOut = "taken_out";

        /// <summary>The name of <see cref="ItemEventKind.Note"/>.</summary>
        public const string Note = "note";

        /// <summary>The name of <see cref="ItemEventKind.PutBack"/>.</summary>
        public const string PutBack = "put_back";

        /// <summary>The name of <see cref="ItemEventKind.Moved"/>.</summary>
        public const string Moved = "moved";
    }
}
