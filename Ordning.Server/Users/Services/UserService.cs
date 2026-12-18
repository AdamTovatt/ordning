using EasyReasy.Auth;
using EasyReasy.Database;
using Npgsql;
using Ordning.Server.Auth;
using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Users.Services
{
    /// <summary>
    /// Implementation of <see cref="IUserService"/> over the <c>user_account</c> and <c>user_login</c> tables.
    /// </summary>
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;
        private readonly IUserLoginRepository _userLoginRepository;
        private readonly IUserSessionStore _sessionStore;
        private readonly IPasswordHasher _passwordHasher;
        private readonly DecoyPasswordHash _decoyPasswordHash;
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Initializes a new instance of the <see cref="UserService"/> class.
        /// </summary>
        /// <param name="userRepository">The accounts.</param>
        /// <param name="userLoginRepository">The accounts' logins, where the password hashes are.</param>
        /// <param name="sessionStore">Ends an account's sessions: all of them, or all but the caller's.</param>
        /// <param name="passwordHasher">Hashes and checks passwords.</param>
        /// <param name="decoyPasswordHash">What a sign-in for an email with no password login is checked against.</param>
        /// <param name="timeProvider">The clock a reset's end of sessions is read from.</param>
        public UserService(
            IUserRepository userRepository,
            IUserLoginRepository userLoginRepository,
            IUserSessionStore sessionStore,
            IPasswordHasher passwordHasher,
            DecoyPasswordHash decoyPasswordHash,
            TimeProvider timeProvider)
        {
            _userRepository = userRepository;
            _userLoginRepository = userLoginRepository;
            _sessionStore = sessionStore;
            _passwordHasher = passwordHasher;
            _decoyPasswordHash = decoyPasswordHash;
            _timeProvider = timeProvider;
        }

        /// <inheritdoc />
        public async Task<User?> ValidateCredentialsAsync(string email, string password)
        {
            // The hasher throws past the most it hashes; at sign-in that is a wrong password like any other. It
            // is refused before the account is looked up, so it takes as long whether or not the email has one.
            if (!PasswordPolicy.FitsTheHasher(password))
            {
                return null;
            }

            UserCredentials? credentials = await _userLoginRepository.GetCredentialsByEmailAsync(email);
            if (credentials == null)
            {
                _passwordHasher.ValidatePassword(password, _decoyPasswordHash.Value);
                return null;
            }

            return _passwordHasher.ValidatePassword(password, credentials.PasswordHash) ? credentials.User : null;
        }

        /// <inheritdoc />
        public async Task<User?> GetUserByIdAsync(Guid userId)
        {
            return await _userRepository.GetByIdAsync(userId);
        }

        /// <inheritdoc />
        public async Task<User?> GetUserByEmailAsync(string email)
        {
            return await _userRepository.GetByEmailAsync(email);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<User>> GetAllUsersAsync()
        {
            return await _userRepository.GetAllAsync();
        }

        /// <inheritdoc />
        public async Task<int> GetUserCountAsync()
        {
            return await _userRepository.GetCountAsync();
        }

        /// <inheritdoc />
        public async Task<User> CreateUserAsync(string email, string displayName, string password, IReadOnlyList<string> roles)
        {
            string normalizedEmail = UserFields.NormalizeEmail(email);
            string normalizedDisplayName = UserFields.NormalizeDisplayName(displayName);
            IReadOnlyList<string> normalizedRoles = UserFields.NormalizeRoles(roles);
            PasswordPolicy.Validate(password);

            string passwordHash = _passwordHasher.HashPassword(password);

            try
            {
                await using (IDbSession session = await _userRepository.CreateSessionWithTransactionAsync())
                {
                    User created = await _userRepository.CreateAsync(normalizedEmail, normalizedDisplayName, normalizedRoles, session);
                    await _userLoginRepository.CreateLoginAsync(
                        userId: created.Id,
                        provider: UserLoginRepository.LocalProvider,
                        providerUserId: normalizedEmail,
                        credential: passwordHash,
                        session: session);

                    await session.CommitAsync();
                    return created;
                }
            }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                throw new DuplicateEmailException(normalizedEmail, exception);
            }
        }

        /// <inheritdoc />
        public async Task<User> CheckCurrentPasswordAsync(Guid userId, string currentPassword)
        {
            User user = await _userRepository.GetByIdAsync(userId) ?? throw AuthenticatedUserException.AccountGone();
            if (await ValidateCredentialsAsync(user.Email, currentPassword) == null)
            {
                throw new WrongCurrentPasswordException();
            }

            return user;
        }

        /// <inheritdoc />
        public async Task UpdatePasswordAsync(Guid userId, string? currentFamilyId, string currentPassword, string newPassword)
        {
            PasswordPolicy.Validate(newPassword);
            await CheckCurrentPasswordAsync(userId, currentPassword);

            string passwordHash = _passwordHasher.HashPassword(newPassword);
            bool updated = await _userLoginRepository.UpdateCredentialAsync(userId, UserLoginRepository.LocalProvider, passwordHash);
            if (!updated)
            {
                // The password was checked a moment ago, so its login went with the account since.
                throw AuthenticatedUserException.AccountGone();
            }

            // After the new password is in place, so no other session can refresh past it. Their access tokens
            // last out their hour; only a reset (sessions_ended_at) ends sessions at once.
            await _sessionStore.InvalidateOtherFamiliesAsync(UserSessions.SubjectOf(userId), keepFamilyId: currentFamilyId);
        }

        /// <inheritdoc />
        public async Task<bool> ResetPasswordAsync(Guid userId, string newPassword)
        {
            PasswordPolicy.Validate(newPassword);

            string passwordHash = _passwordHasher.HashPassword(newPassword);
            await using (IDbSession session = await _userRepository.CreateSessionWithTransactionAsync())
            {
                if (!await _userLoginRepository.UpdateCredentialAsync(userId, UserLoginRepository.LocalProvider, passwordHash, session))
                {
                    return false;
                }

                await _userRepository.EndSessionsAsync(userId, _timeProvider.GetUtcNow(), session);
                await session.CommitAsync();
            }

            // After the commit, so no refresh racing the reset can keep a session past it.
            await _sessionStore.InvalidateOtherFamiliesAsync(UserSessions.SubjectOf(userId), keepFamilyId: null);
            return true;
        }

        /// <inheritdoc />
        public async Task<bool> SetRolesAsync(Guid userId, IEnumerable<string> roles)
        {
            IReadOnlyList<string> normalizedRoles = UserFields.NormalizeRoles(roles);

            await using (IDbSession session = await _userRepository.CreateSessionWithTransactionAsync())
            {
                IReadOnlyList<Guid> adminIds = await _userRepository.LockAdminIdsAsync(session);
                if (await _userRepository.GetByIdAsync(userId, session) == null)
                {
                    return false;
                }

                bool removesAdmin = adminIds.Contains(userId) && !normalizedRoles.Contains(UserRole.Admin);
                if (removesAdmin && adminIds.Count <= 1)
                {
                    throw new LastAdminException();
                }

                await _userRepository.UpdateRolesAsync(userId, normalizedRoles, session);
                await session.CommitAsync();
                return true;
            }
        }
    }
}
