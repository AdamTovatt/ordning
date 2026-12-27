using Microsoft.Extensions.DependencyInjection.Extensions;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Items.Services;

namespace Ordning.Server.Items
{
    /// <summary>
    /// Extension methods for registering the items domain. Named like the registration classes of RateLimiting, ByteShelf
    /// and Users, so a rename to tell them apart applies to all of them at once.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Registers the items domain: its repositories, its services and its photos, which are stored on the shelf
        /// <see cref="ByteShelf.ServiceCollectionExtensions.AddByteShelf"/> registers, with the photo sweep and its
        /// scheduler.
        /// </summary>
        /// <param name="services">The service collection to add the items domain to.</param>
        /// <param name="photoUrlSigningKey">The secret photo URLs are signed with.</param>
        /// <returns>The service collection for chaining.</returns>
        public static IServiceCollection AddItemServices(this IServiceCollection services, string photoUrlSigningKey)
        {
            services.TryAddSingleton(TimeProvider.System);
            services.AddSingleton<IPhotoUrlSigner>(provider => new PhotoUrlSigner(photoUrlSigningKey, provider.GetRequiredService<TimeProvider>()));
            services.AddScoped<IItemPhotoStore, ByteShelfItemPhotoStore>();
            services.AddScoped<IItemRepository, ItemRepository>();
            services.AddScoped<IItemEventRepository, ItemEventRepository>();
            services.AddSingleton<ItemMapper>();
            services.AddScoped<ItemPlacement>();
            services.AddScoped<ItemHistoryWriterFactory>();
            services.AddScoped<IItemService, ItemService>();
            services.AddScoped<IItemHistoryService, ItemHistoryService>();
            services.AddScoped<IItemPhotoSweep, ItemPhotoSweep>();
            services.AddHostedService<ItemPhotoSweepScheduler>();
            return services;
        }
    }
}
