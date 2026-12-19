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
        /// Gets or sets the child location nodes.
        /// </summary>
        public required List<LocationTreeNode> Children { get; set; }
    }
}
