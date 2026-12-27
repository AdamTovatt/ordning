using EasyReasy.Database;
using Ordning.Server.Auth;
using Ordning.Server.Items.Models;
using Ordning.Server.Locations.Repositories;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Items.Services
{
    /// <summary>
    /// What an item's history records of a write, for every service that appends to one: the account that does it,
    /// and the locations it names, as they are at the time.
    /// </summary>
    public class ItemEventRecording
    {
        private readonly IUserRepository _userRepository;

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemEventRecording"/> class.
        /// </summary>
        /// <param name="userRepository">The accounts, for who did what in an item's history.</param>
        public ItemEventRecording(IUserRepository userRepository)
        {
            _userRepository = userRepository;
        }

        /// <summary>
        /// The account that does a write, as its history records it.
        /// </summary>
        /// <param name="actorId">The signed-in account's id.</param>
        /// <param name="session">The write's session.</param>
        /// <returns>The account.</returns>
        /// <exception cref="AuthenticatedUserException">The account no longer exists.</exception>
        public async Task<User> GetActorAsync(Guid actorId, IDbSession session)
        {
            return await _userRepository.GetByIdAsync(actorId, session) ?? throw AuthenticatedUserException.AccountGone();
        }

        /// <summary>
        /// A location as an event records it: its id, and its name as it is now.
        /// </summary>
        /// <param name="location">The location.</param>
        /// <returns>The location, as recorded.</returns>
        public static ItemEventLocation AsRecorded(LocationDbModel location)
        {
            return new ItemEventLocation { Id = location.Id, Name = location.Name };
        }
    }
}
