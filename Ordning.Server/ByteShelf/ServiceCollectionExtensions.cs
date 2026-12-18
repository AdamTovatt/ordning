using ByteShelfClient;
using ByteShelfClient.Http;
using EasyReasy.EnvironmentVariables;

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
        /// Registers <see cref="IShelfClient"/> for the shelf named by <see cref="EnvironmentVariables.ByteShelfShelf"/> on the
        /// server at <see cref="EnvironmentVariables.ByteShelfUrl"/>, using <see cref="EnvironmentVariables.ByteShelfKey"/>. One
        /// HTTP client serves the whole process; its connections are renewed periodically, so a change of the server's address
        /// is picked up. The variables are read here, so a malformed value stops the server at startup. Nothing contacts
        /// ByteShelf until the shelf is first used.
        /// </summary>
        /// <param name="services">The service collection to add the shelf to.</param>
        /// <returns>The service collection for chaining.</returns>
        /// <exception cref="FormatException">The address or the key is malformed.</exception>
        public static IServiceCollection AddByteShelf(this IServiceCollection services)
        {
            Uri address = ByteShelfAddress.Parse(EnvironmentVariables.ByteShelfUrl.GetValue());
            string shelf = EnvironmentVariables.ByteShelfShelf.GetValue();
            ByteShelfKey key = ByteShelfKey.Parse(EnvironmentVariables.ByteShelfKey.GetValue());

            // Keyed, so only the shelf gets it: nothing else that asks for an HttpClient gets its address or timeout.
            services.AddKeyedSingleton(ShelfHttpClient, (_, _) => new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15) })
            {
                BaseAddress = address,
                Timeout = RequestTimeout,
            });
            services.AddSingleton<IShelfClient>(provider => new ByteShelfHttpClient(provider.GetRequiredKeyedService<HttpClient>(ShelfHttpClient), new ShelfKeyCredentials(key.Secret)).Shelf(shelf));
            return services;
        }
    }
}
