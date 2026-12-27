using EasyReasy.Database;
using Ordning.Server.Auth;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Repositories;

namespace Ordning.Server.Items.Services
{
    /// <summary>
    /// Makes the <see cref="ItemHistoryWriter"/> each write to items' histories appends through, creating an item
    /// included: one per transaction, as the account that does the write.
    /// </summary>
    public class ItemHistoryWriterFactory
    {
        private readonly IUserRepository _userRepository;
        private readonly IItemEventRepository _itemEventRepository;

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemHistoryWriterFactory"/> class.
        /// </summary>
        /// <param name="userRepository">The accounts, for who did what in an item's history.</param>
        /// <param name="itemEventRepository">The items' histories.</param>
        public ItemHistoryWriterFactory(IUserRepository userRepository, IItemEventRepository itemEventRepository)
        {
            _userRepository = userRepository;
            _itemEventRepository = itemEventRepository;
        }

        /// <summary>
        /// Makes a write's history writer, reading the account that does it. A write makes it first, so an account
        /// that is gone is refused before anything is written.
        /// </summary>
        /// <param name="actorId">The signed-in account's id.</param>
        /// <param name="session">The write's session, with its transaction.</param>
        /// <returns>The writer.</returns>
        /// <exception cref="AuthenticatedUserException">The account no longer exists.</exception>
        public async Task<ItemHistoryWriter> CreateAsync(Guid actorId, IDbSession session)
        {
            User actor = await _userRepository.GetByIdAsync(actorId, session) ?? throw AuthenticatedUserException.AccountGone();
            return new ItemHistoryWriter(_itemEventRepository, actor, session);
        }
    }
}
