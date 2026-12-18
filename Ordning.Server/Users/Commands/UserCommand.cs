using System.Globalization;
using Ordning.Server.CommandLine;
using Ordning.Server.Users.Exceptions;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Users.Commands
{
    /// <summary>
    /// <c>Ordning.Server --create-user</c>, <c>--reset-password</c> and <c>--set-roles</c>: change accounts from
    /// the server's own machine, run as the service's user with its environment. They go through
    /// <see cref="IUserService"/>, as the web app does, so passwords are hashed and checked by the same
    /// <see cref="PasswordPolicy"/> and the last admin is kept. A new password is read from standard input when
    /// it is redirected, else typed twice at the terminal without echo; never from an argument, which other
    /// users of the machine can read in its process list and which stays in a shell's history.
    /// <para>
    /// A reset also lists the account's passkeys and asks whether to remove them: after a suspected leak they
    /// go, while a routine reset keeps the owner's.
    /// </para>
    /// </summary>
    public sealed class UserCommand
    {
        /// <summary>The exit status of a run that did what it was asked, or found it done already.</summary>
        public const int Done = 0;

        /// <summary>The exit status of a run that was refused; nothing changed.</summary>
        public const int Refused = 1;

        /// <summary>
        /// The exit status of a run given the wrong arguments, or no <c>DATABASE_CONNECTION_STRING</c>; nothing was
        /// tried. A database that cannot be reached is no usage error: it fails the run with the exception.
        /// </summary>
        public const int Usage = 2;

        /// <summary>The flags that name a user command; the server runs the command instead of starting when one is given.</summary>
        public static readonly IReadOnlyList<string> Flags = new[] { "--create-user", "--reset-password", "--set-roles" };

        /// <summary>How to run the commands, shown for wrong arguments.</summary>
        public const string UsageText = """
            Usage, with DATABASE_CONNECTION_STRING set to the server's database:
              Ordning.Server --create-user <email> --name "<display name>" [--roles admin,write]
              Ordning.Server --reset-password <email>        (also asks whether to remove its passkeys)
              Ordning.Server --set-roles <email> <roles>     (comma-separated; "" clears them)
            A new password is read from standard input when it is redirected, else typed twice at the terminal.
            """;

        private readonly IUserService _users;
        private readonly IPasskeyService _passkeys;
        private readonly ICommandConsole _console;

        /// <summary>
        /// Initializes a new instance of the <see cref="UserCommand"/> class.
        /// </summary>
        /// <param name="users">The accounts.</param>
        /// <param name="passkeys">The accounts' passkeys, which a reset may remove.</param>
        /// <param name="console">The terminal the command talks through.</param>
        public UserCommand(IUserService users, IPasskeyService passkeys, ICommandConsole console)
        {
            _users = users;
            _passkeys = passkeys;
            _console = console;
        }

        /// <summary>
        /// What <paramref name="args"/> ask for: exactly one of <see cref="Flags"/> with what it takes, and
        /// nothing else; null when they ask for anything else.
        /// </summary>
        /// <param name="args">The process's arguments.</param>
        /// <returns>The command to run, or null.</returns>
        public static UserCommandArguments? Parse(IReadOnlyList<string> args)
        {
            CommandArguments arguments = new CommandArguments(args);
            string? create = arguments.Value("--create-user");
            string? reset = arguments.Value("--reset-password");
            CommandArgumentPair? setRoles = arguments.Pair("--set-roles");
            string? name = arguments.Value("--name");
            string? roles = arguments.Value("--roles");

            UserCommandArguments? parsed = (create, reset, setRoles) switch
            {
                (string email, null, null) when name != null => new CreateUserArguments(email, name, roles ?? string.Empty),
                (null, string email, null) when name == null && roles == null => new ResetPasswordArguments(email),
                (null, null, CommandArgumentPair pair) when name == null && roles == null => new SetRolesArguments(pair.First, pair.Second),
                _ => null,
            };

            return arguments.AllTaken ? parsed : null;
        }

        /// <summary>
        /// Runs <paramref name="arguments"/>, saying what it did or why it was refused.
        /// </summary>
        /// <param name="arguments">The command, from <see cref="Parse"/>.</param>
        /// <returns>The process's exit status: <see cref="Done"/> or <see cref="Refused"/>.</returns>
        public async Task<int> RunAsync(UserCommandArguments arguments)
        {
            try
            {
                return arguments switch
                {
                    CreateUserArguments create => await CreateUserAsync(create),
                    ResetPasswordArguments reset => await ResetPasswordAsync(reset),
                    SetRolesArguments setRoles => await SetRolesAsync(setRoles),
                    _ => throw new ArgumentOutOfRangeException(nameof(arguments), arguments, "Not a user command."),
                };
            }
            catch (UserRefusalException refusal)
            {
                return Refuse(refusal.Message);
            }
        }

        private async Task<int> CreateUserAsync(CreateUserArguments arguments)
        {
            // Checked before the password is typed, so a mistake is not reported only after it. CreateUserAsync
            // checks them again, as it must for the web app.
            string email = UserFields.NormalizeEmail(arguments.Email);
            string displayName = UserFields.NormalizeDisplayName(arguments.DisplayName);
            IReadOnlyList<string> roles = ParseRoles(arguments.Roles);
            if (await _users.GetUserByEmailAsync(email) != null)
            {
                throw new DuplicateEmailException(email);
            }

            string? password = ReadNewPassword(email);
            if (password == null)
            {
                return Refused;
            }

            User created = await _users.CreateUserAsync(email, displayName, password, roles);
            _console.WriteLine($"Created {created.Email} ({created.DisplayName}) with {Describe(created.Roles)}.");
            return Done;
        }

        private async Task<int> ResetPasswordAsync(ResetPasswordArguments arguments)
        {
            // Looked up first, so a mistyped email is not found only after the password is typed.
            User? user = await _users.GetUserByEmailAsync(arguments.Email);
            if (user == null)
            {
                return Refuse($"No account has the email {arguments.Email}.");
            }

            _console.WriteError($"Setting a new password for {user.Email}. Every session of theirs will end.");
            string? password = ReadNewPassword(user.Email);
            if (password == null)
            {
                return Refused;
            }

            // Asked after the password, so a password piped in alone is the first line and the end of input
            // that follows answers no.
            bool removePasskeys = AskToRemovePasskeys(await _passkeys.ListAsync(user.Id));

            if (!await _users.ResetPasswordAsync(user.Id, password))
            {
                return Refuse($"{user.Email} has no password login.");
            }

            _console.WriteLine($"Set a new password for {user.Email}; every session of theirs has ended.");
            if (removePasskeys)
            {
                int removed = await _passkeys.RemoveAllAsync(user.Id);
                _console.WriteLine($"Removed {removed} passkey{(removed == 1 ? string.Empty : "s")} of {user.Email}.");
            }

            return Done;
        }

        /// <summary>
        /// Lists <paramref name="passkeys"/>, the account's, and asks whether to remove them with the password
        /// reset: whoever knew the old password could have added one of their own, which a new password does not
        /// end. True only for a yes; nothing is asked of an account without any.
        /// </summary>
        private bool AskToRemovePasskeys(IReadOnlyList<Passkey> passkeys)
        {
            if (passkeys.Count == 0)
            {
                return false;
            }

            _console.WriteError("Their passkeys:");
            foreach (Passkey passkey in passkeys)
            {
                string lastUsed = passkey.LastUsedAt is DateTimeOffset at ? $"last used {TimestampOf(at)}" : "never used";
                _console.WriteError($"  {passkey.Name}: added {TimestampOf(passkey.CreatedAt)}, {lastUsed}");
            }

            string? answer = _console.ReadLine("Remove them too? Whoever knew the old password could have added one of their own. [y/N]: ");
            return answer?.Trim().ToUpperInvariant() is "Y" or "YES";
        }

        private static string TimestampOf(DateTimeOffset at)
        {
            return at.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
        }

        private async Task<int> SetRolesAsync(SetRolesArguments arguments)
        {
            User? user = await _users.GetUserByEmailAsync(arguments.Email);
            if (user == null)
            {
                return Refuse($"No account has the email {arguments.Email}.");
            }

            IReadOnlyList<string> roles = ParseRoles(arguments.Roles);
            if (roles.SequenceEqual(UserFields.NormalizeRoles(user.Roles)))
            {
                _console.WriteLine($"{user.Email} has {Describe(roles)} already; nothing to change.");
                return Done;
            }

            if (!await _users.SetRolesAsync(user.Id, roles))
            {
                return Refuse($"No account has the email {arguments.Email}.");
            }

            _console.WriteLine($"{user.Email} now has {Describe(roles)}.");
            return Done;
        }

        /// <summary>
        /// The new password: one line from standard input when it is redirected, else typed twice the same at
        /// the terminal. Null, having said why, when there was none or the two differ.
        /// </summary>
        private string? ReadNewPassword(string email)
        {
            string? password = _console.ReadSecret($"New password for {email}: ");
            if (password == null)
            {
                Refuse("No password was given.");
                return null;
            }

            if (_console.IsInputRedirected)
            {
                return password;
            }

            string? again = _console.ReadSecret("Again: ");
            if (!string.Equals(password, again, StringComparison.Ordinal))
            {
                Refuse("The two passwords typed differ.");
                return null;
            }

            return password;
        }

        private int Refuse(string reason)
        {
            _console.WriteError($"{reason} Nothing changed.");
            return Refused;
        }

        private static IReadOnlyList<string> ParseRoles(string roles)
        {
            return UserFields.NormalizeRoles(roles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        private static string Describe(IReadOnlyList<string> roles)
        {
            return roles.Count == 0 ? "no roles" : $"the roles {string.Join(", ", roles)}";
        }
    }
}
