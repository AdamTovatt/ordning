using EasyReasy.EnvironmentVariables;
using Ordning.Server.CommandLine;
using Ordning.Server.Database;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Users.Commands
{
    /// <summary>
    /// Runs a <see cref="UserCommand"/> as the server's entry point does when it is given one of
    /// <see cref="UserCommand.Flags"/>: before any web host is made, reading only
    /// <c>DATABASE_CONNECTION_STRING</c>, against the database migrated first, so it works on a server whose
    /// service has not started this version yet.
    /// </summary>
    public static class UserCommandHost
    {
        /// <summary>
        /// Parses <paramref name="args"/> and runs the command they name.
        /// </summary>
        /// <param name="args">The process's arguments.</param>
        /// <param name="console">The terminal the command talks through.</param>
        /// <returns>The process's exit status (<see cref="UserCommand.Done"/>, <see cref="UserCommand.Refused"/> or <see cref="UserCommand.Usage"/>).</returns>
        public static async Task<int> RunAsync(IReadOnlyList<string> args, ICommandConsole console)
        {
            UserCommandArguments? arguments = UserCommand.Parse(args);
            if (arguments == null)
            {
                console.WriteError(UserCommand.UsageText);
                return UserCommand.Usage;
            }

            string connectionString;
            try
            {
                connectionString = EnvironmentVariables.DatabaseConnectionString.GetValue();
            }
            catch (InvalidOperationException missing)
            {
                console.WriteError(missing.Message);
                return UserCommand.Usage;
            }

            using (ILoggerFactory loggerFactory = LoggerFactory.Create(config => config.AddConsole().SetMinimumLevel(LogLevel.Warning)))
            {
                DatabaseMigrator.RunMigrations(connectionString, loggerFactory.CreateLogger(typeof(UserCommandHost)));
            }

            await using (ServiceProvider services = BuildServices(connectionString))
            await using (AsyncServiceScope scope = services.CreateAsyncScope())
            {
                UserCommand command = new UserCommand(
                    scope.ServiceProvider.GetRequiredService<IUserService>(),
                    scope.ServiceProvider.GetRequiredService<IPasskeyService>(),
                    console);
                return await command.RunAsync(arguments);
            }
        }

        /// <summary>
        /// The services a user command runs on: the database and the accounts (<see cref="ServiceCollectionExtensions.AddUserAccountServices"/>),
        /// the same registrations the web host builds on. Every registration is checked as it is built, so one
        /// missing fails here rather than when a command reaches it.
        /// </summary>
        /// <param name="connectionString">The database's connection string.</param>
        /// <returns>The services, which the caller disposes.</returns>
        public static ServiceProvider BuildServices(string connectionString)
        {
            ServiceCollection services = new ServiceCollection();
            services.AddLogging();
            services.AddDatabaseServices(connectionString);
            services.AddUserAccountServices();

            return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        }
    }
}
