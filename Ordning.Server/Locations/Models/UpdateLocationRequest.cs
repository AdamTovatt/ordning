namespace Ordning.Server.Locations.Models
{
    /// <summary>
    /// Request model for updating a location.
    /// </summary>
    public class UpdateLocationRequest
    {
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
