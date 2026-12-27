using System.Reflection;
using DbUp;
using DbUp.Engine;
using Npgsql;

namespace Ordning.Server.Database
{
    /// <summary>
    /// Handles database migrations using DbUp.
    /// </summary>
    public static class DatabaseMigrator
    {
        /// <summary>
        /// Runs database migrations from embedded SQL scripts.
        /// </summary>
        /// <param name="connectionString">The PostgreSQL connection string of the database to migrate.</param>
        /// <param name="logger">Logger for migration output.</param>
        /// <exception cref="InvalidOperationException">Thrown if migrations fail.</exception>
        public static void RunMigrations(string connectionString, ILogger logger)
        {
            UpgradeEngine upgrader = DeployChanges.To
                .PostgresqlDatabase(connectionString)
                .WithScriptsEmbeddedInAssembly(
                    Assembly.GetExecutingAssembly(),
                    (string scriptName) =>
                    {
                        return scriptName.Contains("Migrations", StringComparison.Ordinal) && scriptName.Split('.').Last() == "sql";
                    })
                .WithTransaction()
                .LogToConsole()
                .Build();

            DatabaseUpgradeResult result = upgrader.PerformUpgrade();

            if (result.Error != null && result.Error is PostgresException postgresException)
            {
                if (postgresException.SqlState.Trim() == "28P01")
                {
                    throw new InvalidOperationException("Cannot connect to database, please check your connection string.");
                }
            }

            if (!result.Successful)
            {
                throw new InvalidOperationException($"Error when performing database upgrade, failing on script: {result.ErrorScript?.Name ?? "(null)"} with error {result.Error}");
            }
            else
            {
                logger.LogInformation("Database is up to date.");
            }
        }
    }
}
