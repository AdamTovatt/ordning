using System.Data.Common;
using System.Linq;
using System.Text.Json;
using Dapper;
using EasyReasy.Database;
using Npgsql;
using Ordning.Server.Database;

namespace Ordning.Server.Items.Repositories
{
    /// <summary>
    /// Repository implementation for item data access operations.
    /// </summary>
    public class ItemRepository : RepositoryBase, IItemRepository
    {
        // An item's columns as every query here reads them, its take-out state included: one list, since Dapper
        // leaves a property at its default when its column is missing. It names the table "items" unaliased, so it
        // serves a SELECT from items, an INSERT's RETURNING and the join back after search alike. The take-out
        // state comes from the item_take_out view, never from item_event itself.
        private const string ItemColumns = @"
            items.id AS Id,
            items.name AS Name,
            items.description AS Description,
            items.location_id AS LocationId,
            items.properties::text AS PropertiesJson,
            items.photo_file_id AS PhotoFileId,
            items.created_at AS CreatedAt,
            items.updated_at AS UpdatedAt,
            (SELECT take_out.taken_out_at FROM item_take_out take_out WHERE take_out.item_id = items.id) AS TakenOutAt,
            (SELECT take_out.note FROM item_take_out take_out WHERE take_out.item_id = items.id) AS TakeOutNote";

        // Each item's search document, by weight: its name, description, properties, and the notes in its history
        // from the item_history_notes view; and the items whose document matches the query's three forms.
        private const string SearchMatches = @"
            WITH documents AS (
                SELECT
                    items.id,
                    setweight(to_tsvector('english', items.name), 'A') ||
                    setweight(to_tsvector('english', COALESCE(items.description, '')), 'B') ||
                    setweight(to_tsvector('english', COALESCE(items.properties::text, '')), 'C') ||
                    setweight(to_tsvector('english', COALESCE(history_notes.notes, '')), 'D') AS document
                FROM items
                LEFT JOIN item_history_notes history_notes ON history_notes.item_id = items.id
            ),
            matches AS (
                SELECT id, document
                FROM documents
                WHERE document @@ to_tsquery('english', @phraseQuery)
                    OR document @@ to_tsquery('english', @andQuery)
                    OR document @@ to_tsquery('english', @orQuery)
            )";

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemRepository"/> class.
        /// </summary>
        /// <param name="dataSource">The database data source.</param>
        /// <param name="sessionFactory">The session factory for creating database sessions.</param>
        public ItemRepository(DbDataSource dataSource, IDbSessionFactory sessionFactory)
            : base(dataSource, sessionFactory)
        {
        }

        /// <summary>
        /// Gets an item by its unique identifier.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The item database model if found; otherwise, null.</returns>
        public async Task<ItemDbModel?> GetByIdAsync(Guid id, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT {ItemColumns}
                    FROM items
                    WHERE items.id = @{nameof(id)}";

                ItemDbModel? result = await dbSession.Connection.QuerySingleOrDefaultAsync<ItemDbModel>(
                    query,
                    new { id },
                    transaction: dbSession.Transaction);

                return result;
            }, session);
        }

        /// <summary>
        /// Gets items as a write to their histories reads them: each with its take-out state and the seq of its
        /// last event, in one statement.
        /// </summary>
        /// <param name="ids">The items' ids.</param>
        /// <param name="session">The write's session, with its transaction.</param>
        /// <returns>The items that exist, by id.</returns>
        public async Task<IReadOnlyList<ItemForWriteDbModel>> GetForWriteAsync(IEnumerable<Guid> ids, IDbSession session)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                Guid[] idsArray = ids.ToArray();

                // One statement is one snapshot, so the state and the last seq agree: of two writes that read the
                // same last seq, the second to append hits uq_item_event_item_seq. By id, so two writes to the same
                // items append, and wait on each other, in the same order, and never deadlock.
                string query = $@"
                    SELECT
                        {ItemColumns},
                        COALESCE((SELECT last_seq.last_seq FROM item_last_seq last_seq WHERE last_seq.item_id = items.id), 0) AS LastSeq
                    FROM items
                    WHERE items.id = ANY(@{nameof(idsArray)})
                    ORDER BY items.id";

                IEnumerable<ItemForWriteDbModel> result = await dbSession.Connection.QueryAsync<ItemForWriteDbModel>(
                    query,
                    new { idsArray },
                    transaction: dbSession.Transaction);

                return (IReadOnlyList<ItemForWriteDbModel>)result.ToList();
            }, session);
        }

        /// <summary>
        /// Gets all items in the database.
        /// </summary>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>A collection of all item database models.</returns>
        public async Task<IEnumerable<ItemDbModel>> GetAllAsync(IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT {ItemColumns}
                    FROM items
                    ORDER BY items.name";

                IEnumerable<ItemDbModel> result = await dbSession.Connection.QueryAsync<ItemDbModel>(
                    query,
                    transaction: dbSession.Transaction);

                return result;
            }, session);
        }

        /// <summary>
        /// Gets all items in a specific location.
        /// </summary>
        /// <param name="locationId">The unique identifier of the location.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>A collection of item database models in the specified location.</returns>
        public async Task<IEnumerable<ItemDbModel>> GetByLocationIdAsync(string locationId, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT {ItemColumns}
                    FROM items
                    WHERE items.location_id = @{nameof(locationId)}
                    ORDER BY items.name";

                IEnumerable<ItemDbModel> result = await dbSession.Connection.QueryAsync<ItemDbModel>(
                    query,
                    new { locationId },
                    transaction: dbSession.Transaction);

                return result;
            }, session);
        }

        /// <summary>
        /// Creates a new item in the database.
        /// </summary>
        /// <param name="id">The unique identifier for the item.</param>
        /// <param name="name">The name of the item.</param>
        /// <param name="description">The description of the item. Defaults to null.</param>
        /// <param name="locationId">The location identifier where the item is stored.</param>
        /// <param name="properties">The optional properties of the item as key/value pairs. Defaults to null.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The created item database model.</returns>
        public async Task<ItemDbModel> CreateAsync(Guid id, string name, string? description, string locationId, Dictionary<string, string>? properties = null, IDbSession? session = null)
        {
            try
            {
                return await UseSessionAsync(async (dbSession) =>
                {
                    string propertiesJson = JsonSerializer.Serialize(properties ?? new Dictionary<string, string>());

                    string query = $@"
                        INSERT INTO items (id, name, description, location_id, properties)
                        VALUES (@{nameof(id)}, @{nameof(name)}, @{nameof(description)}, @{nameof(locationId)}, @propertiesJson::jsonb)
                        RETURNING {ItemColumns}";

                    ItemDbModel result = await dbSession.Connection.QuerySingleAsync<ItemDbModel>(
                        query,
                        new { id, name, description, locationId, propertiesJson },
                        transaction: dbSession.Transaction);

                    return result;
                }, session);
            }
            catch (PostgresException ex) when (ex.SqlState == "23503")
            {
                // As in MoveItemsAsync: a location deleted from under ItemService's check in the same transaction.
                string constraintName = ex.ConstraintName ?? string.Empty;
                if (constraintName.Contains("fk_items_location"))
                {
                    throw new DatabaseConstraintViolationException("Location does not exist.", ex);
                }

                throw new DatabaseConstraintViolationException("A database constraint violation occurred.", ex);
            }
        }

        /// <summary>
        /// Updates an existing item in the database.
        /// </summary>
        /// <param name="id">The unique identifier of the item to update.</param>
        /// <param name="name">The new name of the item.</param>
        /// <param name="description">The new description of the item. Defaults to null.</param>
        /// <param name="properties">The new properties of the item as key/value pairs. Defaults to null. When null, properties are cleared to an empty dictionary (serialized as <c>{}</c>).</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>True if the item was found and updated; otherwise, false.</returns>
        public async Task<bool> UpdateAsync(Guid id, string name, string? description = null, Dictionary<string, string>? properties = null, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string propertiesJson = JsonSerializer.Serialize(properties ?? new Dictionary<string, string>());

                string query = $@"
                    UPDATE items
                    SET name = @{nameof(name)},
                        description = @{nameof(description)},
                        properties = @propertiesJson::jsonb,
                        updated_at = NOW()
                    WHERE id = @{nameof(id)}";

                int rowsAffected = await dbSession.Connection.ExecuteAsync(
                    query,
                    new { id, name, description, propertiesJson },
                    transaction: dbSession.Transaction);

                return rowsAffected > 0;
            }, session);
        }

        /// <summary>
        /// Deletes an item from the database.
        /// </summary>
        /// <param name="id">The unique identifier of the item to delete.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>True if the item was found and deleted; otherwise, false.</returns>
        public async Task<bool> DeleteAsync(Guid id, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    DELETE FROM items
                    WHERE id = @{nameof(id)}";

                int rowsAffected = await dbSession.Connection.ExecuteAsync(
                    query,
                    new { id },
                    transaction: dbSession.Transaction);

                return rowsAffected > 0;
            }, session);
        }

        /// <summary>
        /// Gets the ByteShelf file id of an item's photo.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The file id of the item's photo; null when the item has no photo or does not exist.</returns>
        public async Task<Guid?> GetPhotoFileIdAsync(Guid id, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT photo_file_id
                    FROM items
                    WHERE id = @{nameof(id)}";

                Guid? result = await dbSession.Connection.QuerySingleOrDefaultAsync<Guid?>(
                    query,
                    new { id },
                    transaction: dbSession.Transaction);

                return result;
            }, session);
        }

        /// <summary>
        /// Gets the ByteShelf file ids of every item's photo.
        /// </summary>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The file id of each item's photo, for the items that have one.</returns>
        public async Task<IReadOnlySet<Guid>> GetPhotoFileIdsAsync(IDbSession? session = null)
        {
            return await UseSessionAsync<IReadOnlySet<Guid>>(async (dbSession) =>
            {
                string query = @"
                    SELECT photo_file_id
                    FROM items
                    WHERE photo_file_id IS NOT NULL";

                IEnumerable<Guid> result = await dbSession.Connection.QueryAsync<Guid>(
                    query,
                    transaction: dbSession.Transaction);

                return result.ToHashSet();
            }, session);
        }

        /// <summary>
        /// Sets or clears an item's photo.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <param name="photoFileId">The ByteShelf file id of the item's new photo, or null to clear it.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The item as it now is, if it was found; otherwise, null.</returns>
        public async Task<ItemDbModel?> SetPhotoFileIdAsync(Guid id, Guid? photoFileId, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    UPDATE items
                    SET photo_file_id = @{nameof(photoFileId)},
                        updated_at = NOW()
                    WHERE id = @{nameof(id)}
                    RETURNING {ItemColumns}";

                ItemDbModel? result = await dbSession.Connection.QuerySingleOrDefaultAsync<ItemDbModel>(
                    query,
                    new { id, photoFileId },
                    transaction: dbSession.Transaction);

                return result;
            }, session);
        }

        /// <summary>
        /// Checks if an item exists in the database.
        /// </summary>
        /// <param name="id">The unique identifier of the item.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>True if the item exists; otherwise, false.</returns>
        public async Task<bool> ExistsAsync(Guid id, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                string query = $@"
                    SELECT COUNT(*)
                    FROM items
                    WHERE id = @{nameof(id)}";

                int count = await dbSession.Connection.QuerySingleAsync<int>(
                    query,
                    new { id },
                    transaction: dbSession.Transaction);

                return count > 0;
            }, session);
        }

        /// <summary>
        /// Moves one or more items to a new location.
        /// </summary>
        /// <param name="itemIds">The unique identifiers of the items to move.</param>
        /// <param name="newLocationId">The unique identifier of the new location.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>The number of items that were moved.</returns>
        public async Task<int> MoveItemsAsync(IEnumerable<Guid> itemIds, string newLocationId, IDbSession? session = null)
        {
            try
            {
                return await UseSessionAsync(async (dbSession) =>
                {
                    Guid[] itemIdsArray = itemIds.ToArray();

                    string query = $@"
                        UPDATE items
                        SET location_id = @{nameof(newLocationId)},
                            updated_at = NOW()
                        WHERE id = ANY(@{nameof(itemIdsArray)})";

                    int rowsAffected = await dbSession.Connection.ExecuteAsync(
                        query,
                        new { newLocationId, itemIdsArray },
                        transaction: dbSession.Transaction);

                    return rowsAffected;
                }, session);
            }
            catch (PostgresException ex) when (ex.SqlState == "23503")
            {
                // ItemService checks the location inside the same transaction, so this is a location deleted from
                // under that check: answered 400, as Locations' own constraint violations are.
                string constraintName = ex.ConstraintName ?? string.Empty;
                if (constraintName.Contains("fk_items_location"))
                {
                    throw new DatabaseConstraintViolationException("Location does not exist.", ex);
                }

                throw new DatabaseConstraintViolationException("A database constraint violation occurred.", ex);
            }
        }

        /// <summary>
        /// Searches items using full-text search with relevance ranking.
        /// </summary>
        /// <param name="searchTerm">The search term to match against item names, descriptions, properties and the notes in their histories.</param>
        /// <param name="offset">The number of results to skip for pagination.</param>
        /// <param name="limit">The maximum number of results to return.</param>
        /// <param name="session">Optional database session. If not provided, a new session will be created.</param>
        /// <returns>A tuple containing the matching items and the total count of matches.</returns>
        public async Task<(IEnumerable<ItemDbModel> Results, int TotalCount)> SearchAsync(string searchTerm, int offset, int limit, IDbSession? session = null)
        {
            return await UseSessionAsync(async (dbSession) =>
            {
                // Sanitize and prepare search terms
                string sanitizedTerm = SanitizeSearchTerm(searchTerm);
                string[] words = sanitizedTerm.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                // Create prefix queries by appending :* to each word for prefix matching
                string[] prefixWords = words.Select(w => w + ":*").ToArray();
                string phraseQuery = string.Join(" & ", prefixWords);
                string andQuery = string.Join(" & ", prefixWords);
                string orQuery = string.Join(" | ", prefixWords);

                // If single word, use same query for all
                if (words.Length == 1)
                {
                    phraseQuery = prefixWords[0];
                    andQuery = prefixWords[0];
                    orQuery = prefixWords[0];
                }

                // Ranked by id alone, then joined back to the items for their columns
                string searchQuery = $@"
                    {SearchMatches}
                    SELECT {ItemColumns}
                    FROM (
                        SELECT
                            id,
                            (
                                -- Phrase match score (highest weight)
                                COALESCE(ts_rank_cd(document, to_tsquery('english', @phraseQuery)), 0) * 3.0 +
                                -- Both words match score
                                COALESCE(ts_rank_cd(document, to_tsquery('english', @andQuery)), 0) * 2.0 +
                                -- Either word match score
                                COALESCE(ts_rank_cd(document, to_tsquery('english', @orQuery)), 0)
                            ) AS relevance_score
                        FROM matches
                    ) AS ranked
                    JOIN items ON items.id = ranked.id
                    ORDER BY ranked.relevance_score DESC, items.name ASC
                    LIMIT @limit OFFSET @offset";

                IEnumerable<ItemDbModel> results = await dbSession.Connection.QueryAsync<ItemDbModel>(
                    searchQuery,
                    new { phraseQuery, andQuery, orQuery, limit, offset },
                    transaction: dbSession.Transaction);

                // Get total count
                string countQuery = $@"
                    {SearchMatches}
                    SELECT COUNT(*)
                    FROM matches";

                int totalCount = await dbSession.Connection.QuerySingleAsync<int>(
                    countQuery,
                    new { phraseQuery, andQuery, orQuery },
                    transaction: dbSession.Transaction);

                return (results, totalCount);
            }, session);
        }

        /// <summary>
        /// Sanitizes a search term for use in PostgreSQL full-text search queries.
        /// Escapes special characters that have meaning in tsquery.
        /// </summary>
        /// <param name="searchTerm">The search term to sanitize.</param>
        /// <returns>The sanitized search term.</returns>
        private static string SanitizeSearchTerm(string searchTerm)
        {
            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                return string.Empty;
            }

            // Trim whitespace
            string sanitized = searchTerm.Trim();

            // Escape special characters for tsquery: & | ! : ' ( )
            // Replace with space, then clean up multiple spaces
            sanitized = System.Text.RegularExpressions.Regex.Replace(
                sanitized,
                @"[&|!:()']",
                " ");

            // Clean up multiple spaces
            sanitized = System.Text.RegularExpressions.Regex.Replace(
                sanitized,
                @"\s+",
                " ");

            return sanitized.Trim();
        }
    }
}
