using Ordning.Server.Refusals;

namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// No account has the id asked for.
    /// </summary>
    public class UserNotFoundException : UserRefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="UserNotFoundException"/> class.
        /// </summary>
        public UserNotFoundException()
            : base("There is no such account.")
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.NotFound;
    }
}
