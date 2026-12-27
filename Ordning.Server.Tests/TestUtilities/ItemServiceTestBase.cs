using EasyReasy.Database;
using Moq;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Locations.Repositories;

namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// Base class for the unit tests of the item services: mocked items and locations, and the one transaction
    /// each write opens, with rows to answer with and checks on whether the write committed.
    /// </summary>
    public abstract class ItemServiceTestBase
    {
        /// <summary>A location that takes items.</summary>
        protected const string Shelf = "shelf";

        /// <summary>Another location that takes items.</summary>
        protected const string Garage = "garage";

        /// <summary>When the rows were created.</summary>
        protected static readonly DateTimeOffset Created = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

        /// <summary>When a taken-out row was taken out.</summary>
        protected static readonly DateTimeOffset TakenOut = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemServiceTestBase"/> class, with every transaction
        /// opened being <see cref="MockSession"/>.
        /// </summary>
        protected ItemServiceTestBase()
        {
            MockSessionFactory.Setup(f => f.CreateSessionWithTransactionAsync()).ReturnsAsync(MockSession.Object);
        }

        /// <summary>Gets the items.</summary>
        protected Mock<IItemRepository> MockItems { get; } = new Mock<IItemRepository>();

        /// <summary>Gets the locations.</summary>
        protected Mock<ILocationRepository> MockLocations { get; } = new Mock<ILocationRepository>();

        /// <summary>Gets the factory that opens <see cref="MockSession"/>.</summary>
        protected Mock<IDbSessionFactory> MockSessionFactory { get; } = new Mock<IDbSessionFactory>();

        /// <summary>Gets the transaction a write runs in.</summary>
        protected Mock<IDbTransactionSession> MockSession { get; } = new Mock<IDbTransactionSession>();

        /// <summary>
        /// An item as the repository reads it: named Hammer, with no description, properties or photo, and no
        /// history, unless the test gives it them.
        /// </summary>
        /// <param name="id">Its id.</param>
        /// <param name="locationId">Its usual location.</param>
        /// <param name="takenOutAt">When it was taken out; null while it is in.</param>
        /// <param name="takeOutNote">Its current note while it is out.</param>
        /// <param name="lastSeq">The seq of its last event; 0 for none.</param>
        /// <param name="name">Its name.</param>
        /// <param name="description">Its description.</param>
        /// <param name="propertiesJson">Its properties, as the column holds them.</param>
        /// <param name="photoFileId">Its photo's file id; null for none.</param>
        /// <returns>The row.</returns>
        protected static ItemDbModel Row(
            Guid id,
            string locationId,
            DateTimeOffset? takenOutAt = null,
            string? takeOutNote = null,
            int lastSeq = 0,
            string name = "Hammer",
            string? description = null,
            string propertiesJson = "{}",
            Guid? photoFileId = null)
        {
            return new ItemDbModel
            {
                Id = id,
                Name = name,
                Description = description,
                LocationId = locationId,
                PropertiesJson = propertiesJson,
                PhotoFileId = photoFileId,
                CreatedAt = Created,
                UpdatedAt = Created,
                TakenOutAt = takenOutAt,
                TakeOutNote = takeOutNote,
                LastSeq = lastSeq,
            };
        }

        /// <summary>
        /// Makes a location exist, as a write's transaction reads it.
        /// </summary>
        /// <param name="id">Its id.</param>
        /// <param name="name">Its name.</param>
        /// <param name="hasChildren">Whether it has child locations, and so takes no items.</param>
        protected void GivenLocation(string id, string name, bool hasChildren = false)
        {
            MockLocations.Setup(r => r.GetByIdAsync(id, MockSession.Object)).ReturnsAsync(new LocationDbModel { Id = id, Name = name });
            MockLocations.Setup(r => r.HasChildrenAsync(id, MockSession.Object)).ReturnsAsync(hasChildren);
        }

        /// <summary>Checks that the write committed its transaction, once.</summary>
        protected void VerifyCommitted()
        {
            MockSession.Verify(s => s.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        /// <summary>Checks that the write committed nothing.</summary>
        protected void VerifyNotCommitted()
        {
            MockSession.Verify(s => s.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
