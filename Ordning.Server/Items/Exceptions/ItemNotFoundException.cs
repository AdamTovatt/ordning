using Ordning.Server.Refusals;

namespace Ordning.Server.Items.Exceptions
{
    /// <summary>
    /// No item has the id asked for.
    /// </summary>
    public class ItemNotFoundException : RefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ItemNotFoundException"/> class.
        /// </summary>
        /// <param name="itemId">The id asked for.</param>
        public ItemNotFoundException(Guid itemId)
            : base($"Item with ID '{itemId}' does not exist.")
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.NotFound;
    }
}
