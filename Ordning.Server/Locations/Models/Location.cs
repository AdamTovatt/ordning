namespace Ordning.Server.Locations.Models
{
    /// <summary>
    /// Represents a location in the system.
    /// </summary>
    public class Location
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
        /// Gets the description of the location, if any.
        /// </summary>
        public required string? Description { get; init; }

        /// <summary>
        /// Gets the parent location identifier, if any.
        /// </summary>
        public required string? ParentLocationId { get; init; }

        /// <summary>
        /// Gets the UTC timestamp when the location was created.
        /// </summary>
        public required DateTimeOffset CreatedAt { get; init; }

        /// <summary>
        /// Gets the UTC timestamp when the location was last updated.
        /// </summary>
        public required DateTimeOffset UpdatedAt { get; init; }
    }
}
