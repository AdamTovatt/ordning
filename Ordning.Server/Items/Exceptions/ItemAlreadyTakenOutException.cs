using Ordning.Server.Refusals;

namespace Ordning.Server.Items.Exceptions
{
    /// <summary>
    /// The item asked to be taken out is out already, so its history would hold two take-outs in a row.
    /// </summary>
    public class ItemAlreadyTakenOutException : RefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ItemAlreadyTakenOutException"/> class.
        /// </summary>
        public ItemAlreadyTakenOutException()
            : base("This item is already taken out.")
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.Conflict;
    }
}
