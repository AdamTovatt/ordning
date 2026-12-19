namespace Ordning.Server.Search
{
    /// <summary>
    /// A page of search results, as every domain's search answers it.
    /// </summary>
    /// <typeparam name="T">What is searched for.</typeparam>
    public class SearchResponse<T>
    {
        /// <summary>
        /// Gets the search results.
        /// </summary>
        public required IEnumerable<T> Results { get; init; }

        /// <summary>
        /// Gets the total count of matching results.
        /// </summary>
        public required int TotalCount { get; init; }

        /// <summary>
        /// Gets the pagination offset.
        /// </summary>
        public required int Offset { get; init; }

        /// <summary>
        /// Gets the pagination limit.
        /// </summary>
        public required int Limit { get; init; }

        /// <summary>
        /// Gets a value indicating whether there are more results available.
        /// </summary>
        public required bool HasMore { get; init; }
    }
}
