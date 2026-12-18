namespace Ordning.Server.Items.Repositories
{
    /// <summary>
    /// An item as a write to its history reads it: the item, its take-out state and the seq of its last event,
    /// all from one statement, so they agree with each other.
    /// </summary>
    public class ItemForWriteDbModel : ItemDbModel
    {
        /// <summary>
        /// Gets or sets the seq of the item's last event, from the <c>item_history_summary</c> view; 0 when it
        /// has none.
        /// </summary>
        public int LastSeq { get; set; }

        /// <summary>
        /// Gets the seq the item's next event is appended at.
        /// </summary>
        public int NextSeq => LastSeq + 1;
    }
}
