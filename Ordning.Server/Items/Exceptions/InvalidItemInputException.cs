using Ordning.Server.Refusals;

namespace Ordning.Server.Items.Exceptions
{
    /// <summary>
    /// A value the Items domain's rules do not allow: a note, a location to put items in, the items to move, or a
    /// page of search results.
    /// </summary>
    public class InvalidItemInputException : RefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="InvalidItemInputException"/> class.
        /// </summary>
        /// <param name="message">What is wrong with the value, for the person who gave it.</param>
        public InvalidItemInputException(string message)
            : base(message)
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.Invalid;
    }
}
