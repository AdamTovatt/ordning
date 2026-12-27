using Dapper;
using EasyReasy.Database;
using Npgsql;
using Ordning.Server.Database;
using Ordning.Server.Tests.TestUtilities;

namespace Ordning.Server.Tests.Repositories
{
    /// <summary>
    /// Integration tests for DatabaseIdentityRepository and the one row of <c>database_identity</c> it reads.
    /// </summary>
    public class DatabaseIdentityRepositoryTests : RepositoryTestBase
    {
        private DatabaseIdentityRepository Repository { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Repository = new DatabaseIdentityRepository(TestDatabaseManager.DataSource, SessionFactory);
        }

        [Fact]
        public async Task GetDatabaseIdAsync_Always_AnswersTheSameId()
        {
            // Act
            Guid first = await Repository.GetDatabaseIdAsync();
            Guid second = await Repository.GetDatabaseIdAsync();

            // Assert
            Assert.NotEqual(Guid.Empty, first);
            Assert.Equal(first, second);
        }

        [Fact]
        public async Task Migrations_WhenASecondDatabaseIdIsInserted_RefuseIt()
        {
            await using (IDbTransactionSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                // Act
                PostgresException exception = await Assert.ThrowsAsync<PostgresException>(() => session.Connection.ExecuteAsync(
                    "INSERT INTO database_identity (id) VALUES (gen_random_uuid())",
                    transaction: session.Transaction));

                // Assert
                Assert.Equal(PostgresErrorCodes.UniqueViolation, exception.SqlState);
            }
        }
    }
}
