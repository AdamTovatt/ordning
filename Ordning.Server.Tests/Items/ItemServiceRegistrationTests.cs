using ByteShelfClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Ordning.Server.ByteShelf;
using Ordning.Server.Database;
using Ordning.Server.Items;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Items.Services;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Tests.Items
{
    /// <summary>
    /// Tests that the items domain's registrations build, factory lambdas included, which the container's own validation
    /// does not run.
    /// </summary>
    public class ItemServiceRegistrationTests
    {
        // A host that never resolves, so a service that connected while it was built would fail the test.
        private const string UnreachableDatabase = "Host=database.invalid;Database=ordning";

        [Fact]
        public void AddItemServices_WithAddByteShelf_ResolvesEveryItemService()
        {
            // Arrange
            ServiceCollection services = new ServiceCollection();
            services.AddLogging();
            services.AddDatabaseServices(UnreachableDatabase);
            services.AddScoped<ILocationRepository, LocationRepository>();
            services.AddScoped<IUserRepository, UserRepository>();

            // Act
            services.AddByteShelf(TestPhotoSettings.ByteShelf);
            services.AddItemServices(TestPhotoSettings.PhotoUrlSigningKey);
            using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            using IServiceScope scope = provider.CreateScope();

            // Assert
            Assert.IsType<ItemService>(scope.ServiceProvider.GetRequiredService<IItemService>());
            Assert.IsType<ItemHistoryService>(scope.ServiceProvider.GetRequiredService<IItemHistoryService>());
            Assert.IsType<ItemEventRepository>(scope.ServiceProvider.GetRequiredService<IItemEventRepository>());
            Assert.IsType<PhotoUrlSigner>(provider.GetRequiredService<IPhotoUrlSigner>());
            Assert.IsType<ByteShelfItemPhotoStore>(scope.ServiceProvider.GetRequiredService<IItemPhotoStore>());
            Assert.Equal(TestPhotoSettings.ByteShelf.Shelf, provider.GetRequiredService<IShelfClient>().Name);
            Assert.IsType<ItemPhotoSweep>(scope.ServiceProvider.GetRequiredService<IItemPhotoSweep>());
            Assert.Contains(provider.GetServices<IHostedService>(), service => service is ItemPhotoSweepScheduler);
        }
    }
}
