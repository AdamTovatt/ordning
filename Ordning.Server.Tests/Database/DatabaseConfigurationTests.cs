using System.Data.Common;
using Microsoft.Extensions.DependencyInjection;
using Ordning.Server.Database;

namespace Ordning.Server.Tests.Database
{
    /// <summary>
    /// The database services as the server registers them.
    /// </summary>
    public class DatabaseConfigurationTests
    {
        [Fact]
        public async Task AddDatabaseServices_WhenTheServicesAreDisposed_DisposesTheDataSource()
        {
            // Nothing listens there: a data source that is not disposed fails to connect instead.
            ServiceProvider services = new ServiceCollection().AddDatabaseServices("Host=127.0.0.1;Port=1").BuildServiceProvider();
            DbDataSource dataSource = services.GetRequiredService<DbDataSource>();

            await services.DisposeAsync();

            await Assert.ThrowsAsync<ObjectDisposedException>(async () => await dataSource.OpenConnectionAsync());
        }
    }
}
