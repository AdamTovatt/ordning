using Dapper;
using EasyReasy.Database;
using Npgsql;
using Ordning.Server.Items.Exceptions;
using Ordning.Server.Items.Models;
using Ordning.Server.Items.Repositories;
using Ordning.Server.Items.Services;
using Ordning.Server.Tests.TestUtilities;
using Ordning.Server.Users.Models;
using Ordning.Server.Users.Services;

namespace Ordning.Server.Tests.Repositories
{
    /// <summary>
    /// Integration tests for ItemEventRepository and the <c>item_event</c> table's own rules. What an item's history
    /// makes of its state is in ItemRepositoryTests, which reads it. Most write in a transaction they roll back;
    /// the race between two transactions commits, which puts the class among the accounts' tests.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class ItemEventRepositoryTests : UserAccountTestBase
    {
        private ItemHistoryRows Rows { get; set; } = null!;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Rows = new ItemHistoryRows(TestDatabaseManager.DataSource, SessionFactory);
        }

        public override async Task DisposeAsync()
        {
            await Rows.DeleteCommittedAsync();
            await base.DisposeAsync();
        }

        [Fact]
        public async Task GetHistoryAsync_WhenEveryKindIsRecorded_AnswersThemNewestFirstAsRecorded()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string shelf = await Rows.LocationAsync("Shelf", session);
                ItemDbModel item = await Rows.ItemAsync(shelf, "Hammer", session);
                User ada = await Rows.ActorAsync("Ada", session);
                User bea = await Rows.ActorAsync("Bea", session);
                ItemEventLocation from = new ItemEventLocation { Id = shelf, Name = "Shelf" };
                ItemEventLocation to = new ItemEventLocation { Id = "garage-that-was", Name = "Old garage" };

                await Rows.Events.AppendAddedAsync(item.Id, from, bea, session);
                await Rows.Events.AppendTakenOutAsync(item.Id, 2, "Lent to Bea", ada, session);
                await Rows.Events.AppendNoteAsync(item.Id, 3, "Bea has it", bea, session);
                await Rows.Events.AppendMovedAsync(item.Id, 4, from, to, ada, session);
                await Rows.Events.AppendPutBackAsync(item.Id, 5, bea, session);

                IReadOnlyList<ItemEvent> history = (await Rows.Events.GetHistoryAsync(item.Id, session)).Select(row => row.ToDomainEvent()).ToList();

                Assert.Equal(new[] { 5, 4, 3, 2, 1 }, history.Select(itemEvent => itemEvent.Seq));
                Assert.Equal(new[] { ItemEventKind.PutBack, ItemEventKind.Moved, ItemEventKind.Note, ItemEventKind.TakenOut, ItemEventKind.Added }, history.Select(itemEvent => itemEvent.Kind));
                Assert.Equal(new[] { "Bea", "Ada", "Bea", "Ada", "Bea" }, history.Select(itemEvent => itemEvent.UserName));
                Assert.Equal(new string?[] { null, null, "Bea has it", "Lent to Bea", null }, history.Select(itemEvent => itemEvent.Note));
                Assert.Null(history[0].Move);
                Assert.Equal(shelf, history[1].Move?.From.Id);
                Assert.Equal("Shelf", history[1].Move?.From.Name);
                Assert.Equal("garage-that-was", history[1].Move?.To.Id);
                Assert.Equal("Old garage", history[1].Move?.To.Name);
                Assert.Null(history[4].Move);
                Assert.Equal(shelf, history[4].AddedTo?.Id);
                Assert.Equal("Shelf", history[4].AddedTo?.Name);
                Assert.All(history.Take(4), itemEvent => Assert.Null(itemEvent.AddedTo));
                Assert.All(history, itemEvent => Assert.NotEqual(default, itemEvent.OccurredAt));
            }
        }

        [Fact]
        public async Task GetHistoryAsync_WhenTheItemHasNone_AnswersEmpty()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                ItemDbModel item = await Rows.ItemAsync(await Rows.LocationAsync("Shelf", session), "Hammer", session);

                Assert.Empty(await Rows.Events.GetHistoryAsync(item.Id, session));
            }
        }

        [Fact]
        public async Task GetHistoryAsync_WhenOtherItemsHaveHistory_AnswersOnlyThatItemsEvents()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                string shelf = await Rows.LocationAsync("Shelf", session);
                ItemDbModel hammer = await Rows.ItemAsync(shelf, "Hammer", session);
                ItemDbModel drill = await Rows.ItemAsync(shelf, "Drill", session);
                User ada = await Rows.ActorAsync("Ada", session);
                await Rows.Events.AppendTakenOutAsync(hammer.Id, 1, "hammer's", ada, session);
                await Rows.Events.AppendTakenOutAsync(drill.Id, 1, "drill's", ada, session);

                ItemEventDbModel only = Assert.Single(await Rows.Events.GetHistoryAsync(hammer.Id, session));
                Assert.Equal("hammer's", only.Note);
            }
        }

        [Fact]
        public async Task AppendPutBackAsync_WhenTheSeqIsTaken_ThrowsChangedConcurrently()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                ItemDbModel item = await Rows.ItemAsync(await Rows.LocationAsync("Shelf", session), "Hammer", session);
                User ada = await Rows.ActorAsync("Ada", session);
                await Rows.Events.AppendTakenOutAsync(item.Id, 1, null, ada, session);

                await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => Rows.Events.AppendPutBackAsync(item.Id, 1, ada, session));
            }
        }

        [Fact]
        public async Task AppendTakenOutAsync_WhenAnotherTransactionAppendedAtTheSeqUncommitted_WaitsForItsCommitThenThrowsChangedConcurrently()
        {
            Guid itemId = await Rows.CommittedItemAsync();
            User ada = await Rows.ActorAsync("Ada", session: null);

            await using (IDbSession first = await SessionFactory.CreateSessionWithTransactionAsync())
            await using (IDbSession second = await SessionFactory.CreateSessionWithTransactionAsync())
            {
                ItemDbModel firstRead = Assert.Single(await Rows.Items.GetForWriteAsync(new[] { itemId }, first));
                ItemDbModel secondRead = Assert.Single(await Rows.Items.GetForWriteAsync(new[] { itemId }, second));
                Assert.Equal(firstRead.NextSeq, secondRead.NextSeq);

                await Rows.Events.AppendTakenOutAsync(itemId, firstRead.NextSeq, "first", ada, first);
                Task secondAppend = Rows.Events.AppendTakenOutAsync(itemId, secondRead.NextSeq, "second", ada, second);
                await LockWaits.UntilWaitingOnAsync(first, SessionFactory);
                Assert.False(secondAppend.IsCompleted);
                await first.CommitAsync();

                await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => secondAppend);
            }

            ItemEventDbModel only = Assert.Single(await Rows.Events.GetHistoryAsync(itemId));
            Assert.Equal("first", only.Note);
        }

        [Fact]
        public async Task AppendTakenOutAsync_WhenTheItemIsGone_ThrowsChangedConcurrently()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                User ada = await Rows.ActorAsync("Ada", session);

                await Assert.ThrowsAsync<ItemChangedConcurrentlyException>(() => Rows.Events.AppendTakenOutAsync(Guid.NewGuid(), 1, null, ada, session));
            }
        }

        [Fact]
        public async Task AppendTakenOutAsync_WhenTheAccountIsGone_Throws()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                ItemDbModel item = await Rows.ItemAsync(await Rows.LocationAsync("Shelf", session), "Hammer", session);
                User nobody = new User { Id = Guid.NewGuid(), Email = "nobody@example.com", DisplayName = "Nobody", Roles = Array.Empty<string>() };

                // Only a lost race is refused; an account that is gone is the caller's to find first.
                PostgresException exception = await Assert.ThrowsAsync<PostgresException>(() => Rows.Events.AppendTakenOutAsync(item.Id, 1, null, nobody, session));
                Assert.Equal("fk_item_event_user", exception.ConstraintName);
            }
        }

        [Fact]
        public async Task AppendNoteAsync_WhenTheNoteIsAsLongAsItemNoteAllows_StoresAllOfIt()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                ItemDbModel item = await Rows.ItemAsync(await Rows.LocationAsync("Shelf", session), "Hammer", session);
                User ada = await Rows.ActorAsync("Ada", session);
                string longest = new string('n', ItemNote.MaxLength);
                await Rows.Events.AppendTakenOutAsync(item.Id, 1, null, ada, session);

                await Rows.Events.AppendNoteAsync(item.Id, 2, longest, ada, session);

                Assert.Equal(longest, (await Rows.Events.GetHistoryAsync(item.Id, session))[0].Note);
            }
        }

        // Each column that copies a value from elsewhere is as wide as what it copies, or as the limit the code
        // refuses a longer value at, so nothing that passes the code is cut off or refused here.
        public static TheoryData<string, int> CopiedColumnWidths { get; } = new TheoryData<string, int>
        {
            { "note", ItemNote.MaxLength },
            { "user_name", UserFields.MaxDisplayNameLength },
        };

        [Theory]
        [MemberData(nameof(CopiedColumnWidths))]
        public async Task ItemEventColumn_WhenItHoldsALimitedValue_IsAsWideAsTheCodesLimit(string column, int limit)
        {
            Assert.Equal(limit, await WidthOfAsync("item_event", column));
        }

        [Theory]
        [InlineData("from_location_id", "id")]
        [InlineData("to_location_id", "id")]
        [InlineData("from_location_name", "name")]
        [InlineData("to_location_name", "name")]
        public async Task ItemEventColumn_WhenItCopiesALocation_IsAsWideAsTheLocationsColumn(string column, string locationColumn)
        {
            Assert.Equal(await WidthOfAsync("locations", locationColumn), await WidthOfAsync("item_event", column));
        }

        [Theory]
        [InlineData("moved", null, null)]
        [InlineData("moved", "a note", "shelf")]
        [InlineData("note", null, null)]
        [InlineData("put_back", "a note", null)]
        [InlineData("taken_out", null, "shelf")]
        [InlineData("lost", null, null)]
        public async Task InsertIntoItemEvent_WhenTheRowBreaksItsKindsShape_IsRefused(string kind, string? note, string? locationId)
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                ItemDbModel item = await Rows.ItemAsync(await Rows.LocationAsync("Shelf", session), "Hammer", session);
                User ada = await Rows.ActorAsync("Ada", session);

                PostgresException exception = await Assert.ThrowsAsync<PostgresException>(() => session.Connection.ExecuteAsync(
                    @"INSERT INTO item_event (item_id, seq, kind, note, from_location_id, from_location_name, to_location_id, to_location_name, user_id, user_name)
                      VALUES (@ItemId, 1, @Kind, @Note, @LocationId, @LocationId, @LocationId, @LocationId, @UserId, 'Ada')",
                    new { ItemId = item.Id, Kind = kind, Note = note, LocationId = locationId, UserId = ada.Id },
                    transaction: session.Transaction));

                Assert.Equal("ck_item_event_kind", exception.ConstraintName);
            }
        }

        // An added event's shape: seq 1, no note, no location it came from, and the location it went to. Each row
        // here breaks one of those and keeps the rest, so each rule is shown to hold on its own.
        [Theory]
        [InlineData(2, null, null, null, "shelf", "Shelf")]
        [InlineData(1, "a note", null, null, "shelf", "Shelf")]
        [InlineData(1, null, "garage", null, "shelf", "Shelf")]
        [InlineData(1, null, null, "Garage", "shelf", "Shelf")]
        [InlineData(1, null, null, null, null, "Shelf")]
        [InlineData(1, null, null, null, "shelf", null)]
        public async Task InsertIntoItemEvent_WhenAnAddedEventBreaksOneRuleOfItsShape_IsRefused(int seq, string? note, string? fromId, string? fromName, string? toId, string? toName)
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                ItemDbModel item = await Rows.ItemAsync(await Rows.LocationAsync("Shelf", session), "Hammer", session);
                User ada = await Rows.ActorAsync("Ada", session);

                PostgresException exception = await Assert.ThrowsAsync<PostgresException>(() => session.Connection.ExecuteAsync(
                    @"INSERT INTO item_event (item_id, seq, kind, note, from_location_id, from_location_name, to_location_id, to_location_name, user_id, user_name)
                      VALUES (@ItemId, @Seq, 'added', @Note, @FromId, @FromName, @ToId, @ToName, @UserId, 'Ada')",
                    new { ItemId = item.Id, Seq = seq, Note = note, FromId = fromId, FromName = fromName, ToId = toId, ToName = toName, UserId = ada.Id },
                    transaction: session.Transaction));

                Assert.Equal("ck_item_event_kind", exception.ConstraintName);
            }
        }

        [Fact]
        public async Task DeleteAsync_WhenTheItemHasHistory_DeletesItsHistory()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                ItemDbModel item = await Rows.ItemAsync(await Rows.LocationAsync("Shelf", session), "Hammer", session);
                User ada = await Rows.ActorAsync("Ada", session);
                await Rows.Events.AppendTakenOutAsync(item.Id, 1, null, ada, session);

                Assert.True(await Rows.Items.DeleteAsync(item.Id, session));

                Assert.Equal(0, await session.Connection.QuerySingleAsync<int>(
                    "SELECT COUNT(*) FROM item_event WHERE item_id = @Id", new { item.Id }, transaction: session.Transaction));
            }
        }

        [Fact]
        public async Task DeleteFromUserAccount_WhenTheAccountHasHistory_IsRefused()
        {
            await using (IDbSession session = await TestDatabaseManager.CreateTransactionSessionAsync())
            {
                ItemDbModel item = await Rows.ItemAsync(await Rows.LocationAsync("Shelf", session), "Hammer", session);
                User ada = await Rows.ActorAsync("Ada", session);
                await Rows.Events.AppendTakenOutAsync(item.Id, 1, null, ada, session);

                PostgresException exception = await Assert.ThrowsAsync<PostgresException>(() => session.Connection.ExecuteAsync(
                    "DELETE FROM user_account WHERE id = @Id", new { ada.Id }, transaction: session.Transaction));

                Assert.Equal("fk_item_event_user", exception.ConstraintName);
            }
        }

        private async Task<int> WidthOfAsync(string table, string column)
        {
            await using (IDbSession session = await SessionFactory.CreateSessionAsync())
            {
                return await session.Connection.QuerySingleAsync<int>(
                    "SELECT character_maximum_length FROM information_schema.columns WHERE table_name = @Table AND column_name = @Column",
                    new { Table = table, Column = column });
            }
        }
    }
}
