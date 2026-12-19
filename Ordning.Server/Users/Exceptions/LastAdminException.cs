using Ordning.Server.Refusals;

namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// A role change would leave no admin, so nobody could manage users from the web app again.
    /// </summary>
    public class LastAdminException : UserRefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="LastAdminException"/> class.
        /// </summary>
        public LastAdminException()
            : base("This is the only admin; make someone else an admin first.")
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.Conflict;
    }
}
