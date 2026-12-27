namespace Ordning.Server.Locations.Models
{
    /// <summary>
    /// Represents a location node in a hierarchical tree structure.
    /// </summary>
    public class LocationTreeNode
    {
        /// <summary>
        /// Gets the location data.
        /// </summary>
        public required Location Location { get; init; }

        /// <summary>
        /// Gets the child location nodes, by name.
        /// </summary>
        public required IReadOnlyList<LocationTreeNode> Children { get; init; }
    }
}
