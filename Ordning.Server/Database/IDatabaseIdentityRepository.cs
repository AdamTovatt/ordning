using EasyReasy.Database;

namespace Ordning.Server.Database
{
    /// <summary>
    /// Reads the database's own id.
    /// </summary>
    public interface IDatabaseIdentityRepository
    {
        /// <summary>
        /// Gets the database's own id, made once by its migrations and kept by a backup restored from it.
        /// </summary>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The database's id.</returns>
        Task<Guid> GetDatabaseIdAsync(IDbSession? session = null);
    }
}
