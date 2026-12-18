using ByteShelfClient;
using ByteShelfCommon;
using Ordning.Server.ByteShelf;

namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// The items' photos on the server's ByteShelf shelf, through its client.
    /// </summary>
    public sealed class ByteShelfItemPhotoStore : IItemPhotoStore
    {
        private readonly IShelfClient _shelf;

        /// <summary>
        /// Initializes a new instance of the <see cref="ByteShelfItemPhotoStore"/> class.
        /// </summary>
        /// <param name="shelf">The shelf the photos are kept on.</param>
        public ByteShelfItemPhotoStore(IShelfClient shelf)
        {
            _shelf = shelf;
        }

        /// <summary>
        /// Builds the shelf path a photo of an item is stored at: <c>/items/&lt;itemId&gt;/&lt;uploadId&gt;.&lt;ext&gt;</c>. The
        /// only place that layout is defined.
        /// </summary>
        /// <param name="itemId">The item's id.</param>
        /// <param name="uploadId">An id unique to the upload, so a new photo never overwrites the file of an earlier one.</param>
        /// <param name="format">The photo's format.</param>
        /// <returns>The path on the shelf.</returns>
        public static string PathOf(Guid itemId, Guid uploadId, PhotoFormat format)
        {
            return $"/items/{itemId}/{uploadId}.{format.Extension}";
        }

        /// <inheritdoc />
        public Task<Guid> StoreAsync(Guid itemId, Stream content, PhotoFormat format, CancellationToken cancellationToken)
        {
            string path = PathOf(itemId, Guid.NewGuid(), format);
            return CallAsync($"storing the photo {path}", async () =>
            {
                ShelfFile stored = await _shelf.UploadAsync(path, content, new UploadOptions { ContentType = format.ContentType }, cancellationToken);
                return stored.Id;
            }, cancellationToken);
        }

        /// <inheritdoc />
        public Task DeleteAsync(Guid fileId, CancellationToken cancellationToken)
        {
            return CallAsync($"deleting the photo file {fileId}", async () =>
            {
                try
                {
                    await _shelf.DeleteFileAsync(fileId, cancellationToken);
                }
                catch (ByteShelfException exception) when (exception.IsNotFound)
                {
                    // Deleted already.
                }
            }, cancellationToken);
        }

        /// <inheritdoc />
        public Task<PhotoReadResult> OpenAsync(Guid fileId, PhotoSize size, TimeSpan cacheFor, CancellationToken cancellationToken)
        {
            DerivedKind kind = size switch
            {
                PhotoSize.Thumbnail => DerivedKind.Thumbnail,
                PhotoSize.Preview => DerivedKind.Preview,
                _ => throw new ArgumentOutOfRangeException(nameof(size), size, "There is no such photo size."),
            };

            return CallAsync<PhotoReadResult>($"opening the {PhotoSizes.NameOf(size)} of the photo file {fileId}", async () =>
            {
                try
                {
                    DerivedFileContent derived = await _shelf.OpenDerivedAsync(fileId, kind, cancellationToken);
                    return new PhotoReady(derived.ContentType, derived.Content, cacheFor);
                }
                catch (ByteShelfException exception) when (exception.IsNotReady)
                {
                    return new PhotoNotReady();
                }
                catch (ByteShelfException exception) when (exception.IsNotFound)
                {
                    // The file is gone, or ByteShelf could not make this size from it.
                    return new PhotoMissing();
                }
            }, cancellationToken);
        }

        /// <summary>
        /// Runs <paramref name="call"/> against the shelf, rethrowing a failure of ByteShelf's or of the connection to it as
        /// <see cref="ByteShelfUnavailableException"/>.
        /// </summary>
        private async Task CallAsync(string what, Func<Task> call, CancellationToken cancellationToken)
        {
            try
            {
                await call();
            }
            catch (Exception exception) when (AsUnavailable(exception, what, cancellationToken) is ByteShelfUnavailableException unavailable)
            {
                throw unavailable;
            }
        }

        /// <inheritdoc cref="CallAsync(string, Func{Task}, CancellationToken)"/>
        private async Task<T> CallAsync<T>(string what, Func<Task<T>> call, CancellationToken cancellationToken)
        {
            try
            {
                return await call();
            }
            catch (Exception exception) when (AsUnavailable(exception, what, cancellationToken) is ByteShelfUnavailableException unavailable)
            {
                throw unavailable;
            }
        }

        /// <summary>
        /// Translates a failure of ByteShelf's or of the connection to it into a <see cref="ByteShelfUnavailableException"/>
        /// that names <paramref name="what"/> was being done and the shelf.
        /// </summary>
        /// <returns>The translated exception, or null for any other exception, which passes through unchanged.</returns>
        private ByteShelfUnavailableException? AsUnavailable(Exception exception, string what, CancellationToken cancellationToken)
        {
            return exception switch
            {
                ByteShelfException refused when refused.IsAccessRefused =>
                    new ByteShelfUnavailableException($"ByteShelf refused the server's key for the shelf {_shelf.Name} while {what}: {refused.Message}", refused),
                ByteShelfException failed =>
                    new ByteShelfUnavailableException($"ByteShelf failed while {what} on the shelf {_shelf.Name}: {failed.Message}", failed),
                HttpRequestException unreachable =>
                    new ByteShelfUnavailableException($"ByteShelf could not be reached while {what} on the shelf {_shelf.Name}: {unreachable.Message}", unreachable),

                // The caller's token did not fire, so it was the shelf's HTTP client timing out.
                TaskCanceledException timedOut when !cancellationToken.IsCancellationRequested =>
                    new ByteShelfUnavailableException($"ByteShelf did not answer in time while {what} on the shelf {_shelf.Name}.", timedOut),
                _ => null,
            };
        }
    }
}
