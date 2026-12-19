using Ordning.Server.Refusals;

namespace Ordning.Server.Items.Exceptions
{
    /// <summary>
    /// Another write to the item's history, or its deletion, came after what this write was decided on: after the
    /// caller last saw the item, or between the server's read and its append. What the write meant to change is
    /// then no longer what is stored.
    /// </summary>
    public class ItemChangedConcurrentlyException : RefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ItemChangedConcurrentlyException"/> class.
        /// </summary>
        public ItemChangedConcurrentlyException()
            : base("Someone else changed this item since you last saw it. Check it and try again.")
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.Conflict;
    }
}
