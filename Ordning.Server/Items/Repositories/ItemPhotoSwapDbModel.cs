namespace Ordning.Server.Items.Repositories
{
    /// <summary>
    /// An item's row after its photo was set or cleared, with the photo it had before.
    /// </summary>
    public class ItemPhotoSwapDbModel : ItemDbModel
    {
        /// <summary>
        /// Gets or sets the ByteShelf file id of the photo the item had before, if it had one.
        /// </summary>
        public Guid? PreviousPhotoFileId { get; set; }
    }
}
