namespace Ordning.Server.Items.Models
{
    /// <summary>
    /// A location as a <c>moved</c> or <c>added</c> event recorded it: its id, and its name at the time. The id may
    /// name another location now, or none.
    /// </summary>
    public class ItemEventLocation
    {
        /// <summary>
        /// Gets the location's id.
        /// </summary>
        public required string Id { get; init; }

        /// <summary>
        /// Gets the location's name at the time of the event.
        /// </summary>
        public required string Name { get; init; }
    }
}
