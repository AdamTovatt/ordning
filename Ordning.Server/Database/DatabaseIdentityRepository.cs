using System.Data.Common;
using Dapper;
using EasyReasy.Database;

namespace Ordning.Server.Database
{
    /// <summary>
    /// Reads the database's own id from the one row of <c>database_identity</c>.
    /// </summary>
    public class DatabaseIdentityRepository : RepositoryBase, IDatabaseIdentityRepository
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DatabaseIdentityRepository"/> class.
        /// </summary>
        /// <param name="dataSource">The database data source.</param>
        /// <param name="sessionFactory">The session factory for creating database sessions.</param>
        public DatabaseIdentityRepository(DbDataSource dataSource, IDbSessionFactory sessionFactory)
            : base(dataSource, sessionFactory)
        {
        }

        /// <inheritdoc />
        public async Task<Guid> GetDatabaseIdAsync(IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = @"
                    SELECT id
                    FROM database_identity";

                // Single, not SingleOrDefault: a database without its id is broken, and making it a new one would hide
                // its photos.
                return await dbSession.Connection.QuerySingleAsync<Guid>(
                    query,
                    transaction: dbSession.Transaction);
            }, session);
        }
    }
}
