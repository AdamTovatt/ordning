using Ordning.Server.Refusals;

namespace Ordning.Server.Users.Exceptions
{
    /// <summary>
    /// The signed-in account has no passkey of the id asked for.
    /// </summary>
    public class PasskeyNotFoundException : UserRefusalException
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PasskeyNotFoundException"/> class.
        /// </summary>
        public PasskeyNotFoundException()
            : base("The account has no such passkey.")
        {
        }

        /// <inheritdoc />
        public override RefusalKind Kind => RefusalKind.NotFound;
    }
}
