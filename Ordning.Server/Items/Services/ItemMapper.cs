using Ordning.Server.Items.Models;
using Ordning.Server.Items.Photos;
using Ordning.Server.Items.Repositories;

namespace Ordning.Server.Items.Services
{
    /// <summary>
    /// Turns the rows <see cref="IItemRepository"/> reads into the items the services answer with. The one place an
    /// item's <see cref="Item.Photo"/> is set.
    /// </summary>
    public class ItemMapper
    {
        private readonly IPhotoUrlSigner _photoUrlSigner;

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemMapper"/> class.
        /// </summary>
        /// <param name="photoUrlSigner">Issues the URLs a browser gets a photo from.</param>
        public ItemMapper(IPhotoUrlSigner photoUrlSigner)
        {
            _photoUrlSigner = photoUrlSigner;
        }

        /// <summary>
        /// Converts a database model to an item, issuing its photo's URLs when it has a photo.
        /// </summary>
        /// <param name="itemDbModel">The item as the repository read it.</param>
        /// <returns>The item.</returns>
        public Item ToItem(ItemDbModel itemDbModel)
        {
            ItemPhoto? photo = itemDbModel.PhotoFileId is Guid photoFileId ? _photoUrlSigner.Issue(itemDbModel.Id, photoFileId) : null;
            return itemDbModel.ToDomainItem(photo);
        }
    }
}
