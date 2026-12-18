using EasyReasy.EnvironmentVariables;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Items.Services;

namespace Ordning.Server.Items
{
    /// <summary>
    /// Extension methods for registering the items domain. Named like every domain's registration class (RateLimiting,
    /// ByteShelf, Users), so a rename to tell them apart applies to all of them at once.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Registers the items domain: its repository, its service and its photos, which are stored on the shelf
        /// <see cref="ByteShelf.ServiceCollectionExtensions.AddByteShelf"/> registers, with the photo sweep and its
        /// scheduler. <see cref="EnvironmentVariables.PhotoUrlSigningKey"/> is read here, so a missing one stops the server at
        /// startup.
        /// </summary>
        /// <param name="services">The service collection to add the items domain to.</param>
        /// <returns>The service collection for chaining.</returns>
        public static IServiceCollection AddItemServices(this IServiceCollection services)
        {
            string photoUrlSigningKey = EnvironmentVariables.PhotoUrlSigningKey.GetValue();

            services.TryAddSingleton(TimeProvider.System);
            services.AddSingleton<IPhotoUrlSigner>(provider => new PhotoUrlSigner(photoUrlSigningKey, provider.GetRequiredService<TimeProvider>()));
            services.AddScoped<IItemPhotoStore, ByteShelfItemPhotoStore>();
            services.AddScoped<IItemRepository, ItemRepository>();
            services.AddScoped<IItemService, ItemService>();
            services.AddScoped<IItemPhotoSweep, ItemPhotoSweep>();
            services.AddHostedService<ItemPhotoSweepScheduler>();
            return services;
        }
    }
}
