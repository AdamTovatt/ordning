using ByteShelfClient;
using ByteShelfCommon;
using Ordning.Server.ByteShelf;
using Ordning.Server.Database;

namespace Ordning.Server.Items.Photos
{
    /// <summary>
    /// The items' photos on the server's ByteShelf shelf, through its client, each database's in a directory of its own.
    /// </summary>
    public sealed class ByteShelfItemPhotoStore : IItemPhotoStore
    {
        private readonly IShelfClient _shelf;
        private readonly IDatabaseIdentityRepository _databaseIdentity;

        /// <summary>
        /// Initializes a new instance of the <see cref="ByteShelfItemPhotoStore"/> class.
        /// </summary>
        /// <param name="shelf">The shelf the photos are kept on.</param>
        /// <param name="databaseIdentity">The id of the database whose items' photos these are, which names their directory.</param>
        public ByteShelfItemPhotoStore(IShelfClient shelf, IDatabaseIdentityRepository databaseIdentity)
        {
            _shelf = shelf;
            _databaseIdentity = databaseIdentity;
        }

        /// <summary>
        /// Builds the shelf path a photo of an item is stored at:
        /// <c>/&lt;databaseId&gt;/items/&lt;itemId&gt;.&lt;uploadId&gt;.&lt;ext&gt;</c>. With <see cref="DirectoryOf"/>, the only
        /// place that layout is defined. No directory is made per item, since trashing a file leaves its directory behind.
        /// </summary>
        /// <param name="databaseId">The id of the database the item is in.</param>
        /// <param name="itemId">The item's id.</param>
        /// <param name="uploadId">An id unique to the upload, so a new photo never overwrites the file of an earlier one.</param>
        /// <param name="format">The photo's format.</param>
        /// <returns>The path on the shelf.</returns>
        public static string PathOf(Guid databaseId, Guid itemId, Guid uploadId, PhotoFormat format)
        {
            return $"{DirectoryOf(databaseId)}/{itemId}.{uploadId}.{format.Extension}";
        }

        /// <summary>
        /// Builds the path of the directory a database's items' photos are stored in, which nothing else is stored in.
        /// </summary>
        /// <param name="databaseId">The database's id.</param>
        /// <returns>The directory's path on the shelf.</returns>
        private static string DirectoryOf(Guid databaseId)
        {
            return $"/{databaseId}/items";
        }

        /// <inheritdoc />
        public async Task<Guid> StoreAsync(Guid itemId, Stream content, PhotoFormat format, CancellationToken cancellationToken)
        {
            string path = PathOf(await _databaseIdentity.GetDatabaseIdAsync(), itemId, Guid.NewGuid(), format);
            return await CallAsync($"storing the photo {path}", async () =>
            {
                ShelfFile stored = await _shelf.UploadAsync(path, content, new UploadOptions { ContentType = format.ContentType }, cancellationToken);
                return stored.Id;
            }, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<StoredPhotoFile>> ListAsync(CancellationToken cancellationToken)
        {
            string directory = DirectoryOf(await _databaseIdentity.GetDatabaseIdAsync());
            return await CallAsync<IReadOnlyList<StoredPhotoFile>>($"listing the photo files under {directory}", async () =>
            {
                List<StoredPhotoFile> files = new List<StoredPhotoFile>();
                string? cursor = null;
                do
                {
                    DirectoryTree page;
                    try
                    {
                        page = await _shelf.ListTreeAsync(new TreeQuery { Under = directory, Limit = TreeQuery.MaxLimit, After = cursor }, cancellationToken);
                    }
                    catch (ByteShelfException exception) when (exception.IsNotFound)
                    {
                        // No photo has been stored yet, so there is no directory for them.
                        return files;
                    }

                    files.AddRange(page.Files.Select(file => new StoredPhotoFile { FileId = file.Id, StoredAt = file.CreatedAt }));
                    cursor = page.NextCursor;
                }
                while (cursor != null);

                return files;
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
        public Task<StoredPhotoResult> OpenAsync(Guid fileId, PhotoSize size, CancellationToken cancellationToken)
        {
            DerivedKind kind = size switch
            {
                PhotoSize.Thumbnail => DerivedKind.Thumbnail,
                PhotoSize.Preview => DerivedKind.Preview,
                _ => throw new ArgumentOutOfRangeException(nameof(size), size, "There is no such photo size."),
            };

            return CallAsync<StoredPhotoResult>($"opening the {PhotoSizes.NameOf(size)} of the photo file {fileId}", async () =>
            {
                try
                {
                    DerivedFileContent derived = await _shelf.OpenDerivedAsync(fileId, kind, cancellationToken);
                    return new StoredPhoto(derived.ContentType, derived.Content);
                }
                catch (ByteShelfException exception) when (exception.IsNotReady)
                {
                    return new StoredPhotoNotReady();
                }
                catch (ByteShelfException exception) when (exception.IsNotFound)
                {
                    // The file is gone, or ByteShelf could not make this size from it.
                    return new StoredPhotoMissing();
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
