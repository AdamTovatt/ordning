namespace Ordning.Server.Locations.Models
{
    /// <summary>
    /// Request model for creating a location.
    /// </summary>
    public class CreateLocationRequest
    {
        /// <summary>
        /// Gets the unique identifier for the location.
        /// </summary>
        public required string Id { get; init; }

        /// <summary>
        /// Gets the name of the location.
        /// </summary>
        public required string Name { get; init; }

        /// <summary>
        /// Gets the description of the location.
        /// </summary>
        public string? Description { get; init; }

        /// <summary>
        /// Gets the parent location identifier.
        /// </summary>
        public string? ParentLocationId { get; init; }
    }
}
