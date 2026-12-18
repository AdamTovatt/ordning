using Ordning.Server.Users.Models;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// Accounts: checking a password, making an account, changing or resetting its password, and setting its
    /// roles. The one home of hashing, <see cref="PasswordPolicy"/> and the last-admin rule, for the web app and
    /// the server's user commands alike.
    /// </summary>
    public interface IUserService
    {
        /// <summary>
        /// Checks an email and password against the account's password login.
        /// </summary>
        /// <param name="email">The email, compared without case.</param>
        /// <param name="password">The password.</param>
        /// <returns>The account when the password is its own; otherwise null.</returns>
        Task<User?> ValidateCredentialsAsync(string email, string password);

        /// <summary>
        /// Gets an account by its id.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <returns>The account, or null.</returns>
        Task<User?> GetUserByIdAsync(Guid userId);

        /// <summary>
        /// Gets an account by its email, compared without case.
        /// </summary>
        /// <param name="email">The email.</param>
        /// <returns>The account, or null.</returns>
        Task<User?> GetUserByEmailAsync(string email);

        /// <summary>
        /// Gets every account, by display name.
        /// </summary>
        /// <returns>The accounts.</returns>
        Task<IReadOnlyList<User>> GetAllUsersAsync();

        /// <summary>
        /// Gets how many accounts there are.
        /// </summary>
        /// <returns>The number of accounts.</returns>
        Task<int> GetUserCountAsync();

        /// <summary>
        /// Creates an account and its password login in one transaction.
        /// </summary>
        /// <param name="email">The email the account signs in with.</param>
        /// <param name="displayName">The name the page shows.</param>
        /// <param name="password">The account's first password.</param>
        /// <param name="roles">The roles it starts with: <c>--create-user</c>'s; none from the web app, which sets
        /// roles only through <see cref="SetRolesAsync"/>.</param>
        /// <returns>The account created.</returns>
        /// <exception cref="Exceptions.InvalidUserInputException">The email, display name, password or a role is refused.</exception>
        /// <exception cref="Exceptions.DuplicateEmailException">An account has the email already.</exception>
        Task<User> CreateUserAsync(string email, string displayName, string password, IReadOnlyList<string> roles);

        /// <summary>
        /// The signed-in user's account, once <paramref name="currentPassword"/> is checked as its password: what
        /// a signed-in user gives before a change a stolen session alone must not make.
        /// </summary>
        /// <param name="userId">The signed-in account's id.</param>
        /// <param name="currentPassword">The password the user typed.</param>
        /// <returns>The account.</returns>
        /// <exception cref="Auth.AuthenticatedUserException">The account no longer exists (answered 401).</exception>
        /// <exception cref="Exceptions.WrongCurrentPasswordException">The password is not the account's.</exception>
        Task<User> CheckCurrentPasswordAsync(Guid userId, string currentPassword);

        /// <summary>
        /// Changes the signed-in user's password once the current one is checked, and ends the account's other
        /// sessions at their next request; the session making the change carries on.
        /// </summary>
        /// <param name="userId">The signed-in account's id.</param>
        /// <param name="currentFamilyId">The refresh-token family of the session making the change.</param>
        /// <param name="currentPassword">The password the account has now.</param>
        /// <param name="newPassword">The new password.</param>
        /// <returns>A task that completes when the password is changed.</returns>
        /// <exception cref="Exceptions.InvalidUserInputException">The new password breaks the policy.</exception>
        /// <exception cref="Exceptions.WrongCurrentPasswordException">The current password is wrong.</exception>
        /// <exception cref="Auth.AuthenticatedUserException">The account no longer exists.</exception>
        Task UpdatePasswordAsync(Guid userId, string currentFamilyId, string currentPassword, string newPassword);

        /// <summary>
        /// Sets an account's password without the current one, for whoever runs <c>--reset-password</c> on the
        /// server, and ends every session of it at its next request, since the old password may be known to
        /// someone else.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="newPassword">The new password.</param>
        /// <returns>A task that completes when the password is set.</returns>
        /// <exception cref="Exceptions.InvalidUserInputException">The new password breaks the policy.</exception>
        /// <exception cref="Exceptions.UserNotFoundException">There is no such account; nothing changed.</exception>
        Task ResetPasswordAsync(Guid userId, string newPassword);

        /// <summary>
        /// Replaces an account's roles with <paramref name="roles"/>, refusing to take admin from the last admin.
        /// The admins are counted in the same transaction that writes the roles, so two changes at once cannot
        /// both remove the last two.
        /// </summary>
        /// <param name="userId">The account's id.</param>
        /// <param name="roles">The account's roles from now on.</param>
        /// <returns>A task that completes when the roles are set.</returns>
        /// <exception cref="Exceptions.InvalidUserInputException">A role is not one of <see cref="Auth.UserRole.All"/>.</exception>
        /// <exception cref="Exceptions.LastAdminException">It would take admin from the last admin.</exception>
        /// <exception cref="Exceptions.UserNotFoundException">There is no such account; nothing changed.</exception>
        Task SetRolesAsync(Guid userId, IEnumerable<string> roles);
    }
}
