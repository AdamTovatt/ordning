using Ordning.Server.Refusals;

namespace Ordning.Server.Items.Exceptions
{
    /// <summary>
    /// The item is in its usual location, so there is nothing to put back and no take-out to give a note to.
    /// </summary>
    public class ItemNotTakenOutException : RefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ItemNotTakenOutException"/> class.
        /// </summary>
        public ItemNotTakenOutException()
            : base("This item is not taken out.")
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.Conflict;
    }
}
