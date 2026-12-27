using Ordning.Server.CommandLine;
using Ordning.Server.Database;
using Ordning.Server.Hosting;
using Ordning.Server.Users.Commands;

namespace Ordning.Server
{
    /// <summary>
    /// The server's entry point, in one of two modes: a user command (<see cref="UserCommand.Flags"/>), which
    /// changes accounts on the server's machine and exits, or, by default, the web host.
    /// </summary>
    public sealed class Program
    {
        /// <summary>
        /// Runs the user command <paramref name="args"/> name, before anything of the web host is made or its
        /// variables checked, or else the web host.
        /// </summary>
        /// <param name="args">The process's arguments.</param>
        /// <returns>The process's exit status.</returns>
        public static async Task<int> Main(string[] args)
        {
            if (UserCommand.Flags.Any(args.Contains))
            {
                return await UserCommandHost.RunAsync(args, new SystemConsole());
            }

            await RunWebHostAsync(args);
            return 0;
        }

        private static async Task RunWebHostAsync(string[] args)
        {
            WebHostSettings settings = WebHostSettings.FromEnvironment();

            WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

            // Migrations run before the app is built, with a logger of their own.
            using (ILoggerFactory loggerFactory = LoggerFactory.Create(config => config.AddConsole().SetMinimumLevel(LogLevel.Information)))
            {
                DatabaseMigrator.RunMigrations(settings.DatabaseConnectionString, loggerFactory.CreateLogger<Program>());
            }

            builder.Services.AddServerServices(settings);

            WebApplication app = builder.Build();
            app.UseServerPipeline();

            await app.RunAsync();
        }
    }
}
