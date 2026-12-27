using EasyReasy.Database;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Locations.Repositories;

namespace Ordning.Server.Items.Services
{
    /// <summary>
    /// Which locations items can be put in, for creating an item and for moving items: one that exists and has no
    /// child locations.
    /// </summary>
    public class ItemPlacement
    {
        private readonly ILocationRepository _locationRepository;

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemPlacement"/> class.
        /// </summary>
        /// <param name="locationRepository">The locations.</param>
        public ItemPlacement(ILocationRepository locationRepository)
        {
            _locationRepository = locationRepository;
        }

        /// <summary>
        /// Checks that items can be put in a location: it exists and has no child locations. The location is held
        /// until the write's transaction ends (<see cref="ILocationRepository.GetAndHoldAsync"/>), so the write's
        /// history records the location its items go into, named as it is when they do.
        /// </summary>
        /// <param name="locationId">The location's id.</param>
        /// <param name="session">The write's session, with its transaction.</param>
        /// <returns>The location.</returns>
        /// <exception cref="InvalidItemInputException">The location does not exist or has child locations.</exception>
        public async Task<LocationDbModel> RequireCanHoldItemsAsync(string locationId, IDbSession session)
        {
            LocationDbModel location = await _locationRepository.GetAndHoldAsync(locationId, session)
                ?? throw InvalidItemInputException.LocationMissing(locationId);

            if (await _locationRepository.HasChildrenAsync(locationId, session))
            {
                throw new InvalidItemInputException("Items cannot be added to the selected location because it has child locations. Please select a more specific location.");
            }

            return location;
        }
    }
}
