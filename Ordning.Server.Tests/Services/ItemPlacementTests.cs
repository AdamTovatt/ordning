using EasyReasy.Database;
using Moq;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Services;
using Ordning.Server.Locations.Repositories;

namespace Ordning.Server.Tests.Services
{
    /// <summary>
    /// Unit tests for ItemPlacement, which both creating an item and moving items go through.
    /// </summary>
    public class ItemPlacementTests
    {
        private const string Shelf = "shelf";

        private Mock<ILocationRepository> MockLocations { get; } = new Mock<ILocationRepository>();
        private IDbSession Session { get; } = new Mock<IDbSession>().Object;
        private ItemPlacement Placement { get; }

        public ItemPlacementTests()
        {
            Placement = new ItemPlacement(MockLocations.Object);
        }

        [Fact]
        public async Task RequireCanHoldItemsAsync_WhenTheLocationHasNoChildLocations_AnswersItAsHeldInTheWritesSession()
        {
            // Holding it is GetAndHoldAsync's, tested against the database in ItemPlacementIntegrationTests.
            LocationDbModel shelf = new LocationDbModel { Id = Shelf, Name = "Top shelf" };
            MockLocations.Setup(r => r.GetAndHoldAsync(Shelf, Session)).ReturnsAsync(shelf);
            MockLocations.Setup(r => r.HasChildrenAsync(Shelf, Session)).ReturnsAsync(false);

            LocationDbModel location = await Placement.RequireCanHoldItemsAsync(Shelf, Session);

            Assert.Same(shelf, location);
        }

        [Fact]
        public async Task RequireCanHoldItemsAsync_WhenTheLocationDoesNotExist_RefusesNamingIt()
        {
            MockLocations.Setup(r => r.GetAndHoldAsync("nowhere", Session)).ReturnsAsync((LocationDbModel?)null);

            InvalidItemInputException refusal = await Assert.ThrowsAsync<InvalidItemInputException>(() => Placement.RequireCanHoldItemsAsync("nowhere", Session));

            Assert.Equal("Location with ID 'nowhere' does not exist.", refusal.Message);
        }

        [Fact]
        public async Task RequireCanHoldItemsAsync_WhenTheLocationHasChildLocations_RefusesAskingForAMoreSpecificOne()
        {
            MockLocations.Setup(r => r.GetAndHoldAsync(Shelf, Session)).ReturnsAsync(new LocationDbModel { Id = Shelf, Name = "Top shelf" });
            MockLocations.Setup(r => r.HasChildrenAsync(Shelf, Session)).ReturnsAsync(true);

            InvalidItemInputException refusal = await Assert.ThrowsAsync<InvalidItemInputException>(() => Placement.RequireCanHoldItemsAsync(Shelf, Session));

            Assert.Equal("Items cannot be added to the selected location because it has child locations. Please select a more specific location.", refusal.Message);
        }
    }
}
