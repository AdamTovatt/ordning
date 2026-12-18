namespace Ordning.Server.ByteShelf
{
    /// <summary>
    /// Where the server's ByteShelf shelf is, and the key the server reaches it with.
    /// </summary>
    public sealed class ByteShelfSettings
    {
        /// <summary>Gets the ByteShelf server's address (<see cref="ByteShelfAddress"/>).</summary>
        public required Uri Address { get; init; }

        /// <summary>Gets the name of the shelf the item photos are kept on.</summary>
        public required string Shelf { get; init; }

        /// <summary>Gets the key, with read and write access to <see cref="Shelf"/>.</summary>
        public required ByteShelfKey Key { get; init; }
    }
}
