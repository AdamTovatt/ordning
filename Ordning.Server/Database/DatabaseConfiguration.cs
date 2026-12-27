using System.Data.Common;
using EasyReasy.Database;

namespace Ordning.Server.Database
{
    /// <summary>
    /// Configures database services for dependency injection.
    /// </summary>
    public static class DatabaseConfiguration
    {
        /// <summary>
        /// Adds database services to the service collection.
        /// </summary>
        /// <param name="services">The service collection to add services to.</param>
        /// <param name="connectionString">The PostgreSQL connection string the services connect with.</param>
        /// <returns>The service collection for chaining.</returns>
        public static IServiceCollection AddDatabaseServices(this IServiceCollection services, string connectionString)
        {
            NpgsqlDataSourceFactory dataSourceFactory = new NpgsqlDataSourceFactory();

            // Made by the container, which disposes only what it makes: the pool's connections close with the services.
            services.AddSingleton<DbDataSource>(_ => dataSourceFactory.CreateDataSource(connectionString));
            services.AddScoped<IDbSessionFactory, DbSessionFactory>();
            services.AddScoped<IDatabaseIdentityRepository, DatabaseIdentityRepository>();
            return services;
        }
    }
}
