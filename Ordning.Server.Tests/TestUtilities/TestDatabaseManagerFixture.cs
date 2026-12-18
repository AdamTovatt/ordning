using EasyReasy.Database;
using EasyReasy.Database.Testing;
using EasyReasy.EnvironmentVariables;
using Microsoft.Extensions.Logging;
using Ordning.Server.Database;

namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// Assembly-level fixture that sets up the test database manager and runs migrations once per test run.
    /// </summary>
    public static class TestDatabaseManagerFixture
    {
        private static readonly Lazy<Task<TestDatabaseManager>> LazyInstance = new Lazy<Task<TestDatabaseManager>>(
            async () => await InitializeAsync());

        /// <summary>
        /// The variables the server requires that no test uses for real, with values that pass validation. The tests never
        /// reach ByteShelf.
        /// </summary>
        private static readonly IReadOnlyDictionary<string, string> PlaceholderVariables = new Dictionary<string, string>
        {
            ["BYTESHELF_URL"] = "https://byteshelf.example/",
            ["BYTESHELF_SHELF"] = "ordning-test",
            ["BYTESHELF_KEY"] = "bsk_tests-never-reach-byteshelf",
            ["PHOTO_URL_SIGNING_KEY"] = "some-photo-url-signing-key-minimum-32-chars-long",
        };

        /// <summary>
        /// Gets the test database manager instance for use in repository tests.
        /// This should be accessed after async initialization is complete.
        /// </summary>
        public static async Task<TestDatabaseManager> GetInstanceAsync()
        {
            return await LazyInstance.Value;
        }

        /// <summary>
        /// Initializes the test database manager and runs migrations asynchronously.
        /// </summary>
        private static async Task<TestDatabaseManager> InitializeAsync()
        {
            // Load environment variables from file
            string environmentVariablesFilePath = Path.Combine("..", "..", "EnvironmentVariables.txt");

            if (!File.Exists(environmentVariablesFilePath))
            {
                string exampleContent = EnvironmentVariableHelper.GetExampleContent(
                    "DATABASE_CONNECTION_STRING",
                    "Host=localhost;Port=5432;Database=ordning_test;Username=postgres;Password=postgres");

                File.WriteAllText(environmentVariablesFilePath, exampleContent);
            }

            EnvironmentVariableHelper.LoadVariablesFromFile(environmentVariablesFilePath);

            // The registrations of the shelf and the items read these when the web host starts.
            foreach (KeyValuePair<string, string> variable in PlaceholderVariables)
            {
                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(variable.Key)))
                {
                    Environment.SetEnvironmentVariable(variable.Key, variable.Value);
                }
            }

            // The connection string is the one variable the tests read; a test that starts the web host gives it
            // the rest itself (WebHostTestBase). GetValue throws naming the variable when it is missing.
            string connectionString = EnvironmentVariables.DatabaseConnectionString.GetValue();

            // Create data source factory
            IDataSourceFactory dataSourceFactory = new NpgsqlDataSourceFactory();

            // Create test database manager
            TestDatabaseManager testDatabaseManager = new TestDatabaseManager(
                dataSourceFactory,
                () => connectionString);

            // Setup database (empty implementation, migrations handle schema)
            ITestDatabaseSetup testDatabaseSetup = new TestDatabaseSetup();
            await testDatabaseManager.EnsureCleanDatabaseSetupAsync(testDatabaseSetup);

            // Run migrations using the migrator from the main project
            ILoggerFactory loggerFactory = LoggerFactory.Create(config => config.AddConsole().SetMinimumLevel(LogLevel.Information));
            ILogger logger = loggerFactory.CreateLogger(typeof(TestDatabaseManagerFixture));
            DatabaseMigrator.RunMigrations(connectionString, logger);

            return testDatabaseManager;
        }
    }
}
