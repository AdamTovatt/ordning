namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// A role change would leave no admin, so nobody could manage users from the web app again. Answered 409;
    /// the server's <c>--set-roles</c> says so and changes nothing.
    /// </summary>
    public class LastAdminException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="LastAdminException"/> class.
        /// </summary>
        public LastAdminException()
            : base("This is the only admin; make someone else an admin first.")
        {
        }
    }
}
