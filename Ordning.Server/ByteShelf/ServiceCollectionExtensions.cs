using ByteShelfClient;
using ByteShelfClient.Http;

namespace Ordning.Server.ByteShelf
{
    /// <summary>
    /// Extension methods for reaching the server's ByteShelf shelf.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// How long one request to ByteShelf may take, the upload of one photo included.
        /// </summary>
        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(60);

        /// <summary>
        /// The key the shelf's own HTTP client is registered under.
        /// </summary>
        private const string ShelfHttpClient = "byteshelf";

        /// <summary>
        /// Registers <see cref="IShelfClient"/> for the shelf <paramref name="settings"/> name. One HTTP client serves the whole
        /// process; its connections are renewed periodically, so a change of the IP address the server's host name resolves to is picked
        /// up. Nothing contacts
        /// ByteShelf until the shelf is first used.
        /// </summary>
        /// <param name="services">The service collection to add the shelf to.</param>
        /// <param name="settings">The shelf, its server and the key to reach it with.</param>
        /// <returns>The service collection for chaining.</returns>
        public static IServiceCollection AddByteShelf(this IServiceCollection services, ByteShelfSettings settings)
        {
            // Keyed, so only the shelf gets it: nothing else that asks for an HttpClient gets its address or timeout.
            services.AddKeyedSingleton(ShelfHttpClient, (_, _) => new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15) })
            {
                BaseAddress = settings.Address,
                Timeout = RequestTimeout,
            });
            services.AddSingleton<IShelfClient>(provider => new ByteShelfHttpClient(provider.GetRequiredKeyedService<HttpClient>(ShelfHttpClient), new ShelfKeyCredentials(settings.Key.Secret)).Shelf(settings.Shelf));
            return services;
        }
    }
}
