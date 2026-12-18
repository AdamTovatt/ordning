using Ordning.Server.Refusals;

namespace Ordning.Server.Items.Exceptions
{
    /// <summary>
    /// Another write to the item's history, or its deletion, got there first, so what this write was decided on
    /// is no longer what is stored.
    /// </summary>
    public class ItemChangedConcurrentlyException : RefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ItemChangedConcurrentlyException"/> class.
        /// </summary>
        public ItemChangedConcurrentlyException()
            : base("Someone else changed this item at the same time. Reload it and try again.")
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.Conflict;
    }
}
