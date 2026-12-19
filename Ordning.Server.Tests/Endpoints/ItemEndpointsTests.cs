using System.Net;
using System.Text.Json;
using EasyReasy.Auth;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;

namespace Ordning.Server.Tests.Endpoints
{
    /// <summary>
    /// The item endpoints that take an item out, give it notes, put it back and show its history, through the
    /// server's pipeline: their statuses, who may call them, and the JSON the client reads.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class ItemEndpointsTests : WebHostTestBase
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
        public async Task TakeOutNotesAndPutBack_InTurn_EachAnswerTheItemAndTheHistoryListsThemNewestFirst()
        {
            string token = await SignInWriterAsync();
            Guid itemId = await Rows.CommittedItemAsync();

            using (JsonDocument takenOut = await ReadJsonAsync(await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/take-out", token, new { note = "Lent to Bea", expectedSeq = 0 })))
            {
                JsonElement takeOut = takenOut.RootElement.GetProperty("takeOut");
                Assert.Equal("Lent to Bea", takeOut.GetProperty("note").GetString());
                Assert.True(takeOut.GetProperty("takenOutAt").TryGetDateTimeOffset(out _));
                Assert.Equal(1, takenOut.RootElement.GetProperty("lastSeq").GetInt32());
            }

            using (JsonDocument noted = await ReadJsonAsync(await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/notes", token, new { note = "Bea has it", expectedSeq = 1 })))
            {
                Assert.Equal("Bea has it", noted.RootElement.GetProperty("takeOut").GetProperty("note").GetString());
                Assert.Equal(2, noted.RootElement.GetProperty("lastSeq").GetInt32());
            }

            using (JsonDocument putBack = await ReadJsonAsync(await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/put-back", token, new { expectedSeq = 2 })))
            {
                Assert.Equal(JsonValueKind.Null, putBack.RootElement.GetProperty("takeOut").ValueKind);
                Assert.Equal(3, putBack.RootElement.GetProperty("lastSeq").GetInt32());
            }

            using (JsonDocument history = await ReadJsonAsync(await SendAsync(HttpMethod.Get, $"/api/Item/{itemId}/history", token)))
            {
                JsonElement[] events = history.RootElement.EnumerateArray().ToArray();
                Assert.Equal(new[] { "put_back", "note", "taken_out" }, events.Select(itemEvent => itemEvent.GetProperty("kind").GetString()));
                Assert.Equal(new[] { 3, 2, 1 }, events.Select(itemEvent => itemEvent.GetProperty("seq").GetInt32()));
                Assert.Equal("Lent to Bea", events[2].GetProperty("note").GetString());
                Assert.Equal(JsonValueKind.Null, events[2].GetProperty("move").ValueKind);
                Assert.All(events, itemEvent => Assert.Equal("writer", itemEvent.GetProperty("userName").GetString()));
            }
        }

        [Fact]
        public async Task GetItem_WhenTheItemIsIn_AnswersTakeOutAsNull_AndDeleteAnswers204()
        {
            string token = await SignInWriterAsync();
            Guid itemId = await Rows.CommittedItemAsync();

            using (JsonDocument item = await ReadJsonAsync(await SendAsync(HttpMethod.Get, $"/api/Item/{itemId}", token)))
            {
                Assert.Equal(JsonValueKind.Null, item.RootElement.GetProperty("takeOut").ValueKind);
                Assert.Equal(0, item.RootElement.GetProperty("lastSeq").GetInt32());
            }

            Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(HttpMethod.Delete, $"/api/Item/{itemId}", token)).StatusCode);
        }

        [Fact]
        public async Task TakeOut_WithNoNote_TakesTheItemOutWithoutOne()
        {
            string token = await SignInWriterAsync();
            Guid itemId = await Rows.CommittedItemAsync();

            using (JsonDocument takenOut = await ReadJsonAsync(await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/take-out", token, new { expectedSeq = 0 })))
            {
                JsonElement takeOut = takenOut.RootElement.GetProperty("takeOut");
                Assert.True(takeOut.GetProperty("takenOutAt").TryGetDateTimeOffset(out _));
                Assert.Equal(JsonValueKind.Null, takeOut.GetProperty("note").ValueKind);
            }
        }

        [Theory]
        [InlineData("take-out")]
        [InlineData("notes")]
        [InlineData("put-back")]
        public async Task HistoryWrites_WithoutTheSeqTheyExpect_Answer400AndAppendNothing(string action)
        {
            string token = await SignInWriterAsync();
            Guid itemId = await Rows.CommittedItemAsync();

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/{action}", token, new { note = "a note" });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Empty(await Rows.Events.GetHistoryAsync(itemId));
        }

        [Fact]
        public async Task PutBack_WithAnOlderSeq_Answers409WithTheReasonAndLeavesTheItemOut()
        {
            string token = await SignInWriterAsync();
            Guid itemId = await Rows.CommittedItemAsync();
            await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/take-out", token, new { expectedSeq = 0 });
            await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/put-back", token, new { expectedSeq = 1 });
            await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/take-out", token, new { expectedSeq = 2 });

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/put-back", token, new { expectedSeq = 1 });

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("Someone else changed this item since you last saw it. Check it and try again.", await ReadMessageAsync(response));
            Assert.Equal(3, (await Rows.Events.GetHistoryAsync(itemId)).Count);
        }

        [Theory]
        [InlineData("GET")]
        [InlineData("DELETE")]
        public async Task GetAndDeleteItem_WhenNoSuchItem_Answer404WithTheReason(string method)
        {
            string token = await SignInWriterAsync();
            Guid missing = Guid.NewGuid();

            HttpResponseMessage response = await SendAsync(new HttpMethod(method), $"/api/Item/{missing}", token);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal($"Item with ID '{missing}' does not exist.", await ReadMessageAsync(response));
        }

        [Fact]
        public async Task Move_WhenTheItemIsOut_RecordsWhereFromAndWhereToAndKeepsItOut()
        {
            string token = await SignInWriterAsync();
            string shelf = await Rows.CommittedLocationAsync("Shelf");
            string garage = await Rows.CommittedLocationAsync("Garage");
            Guid itemId = await Rows.CommittedItemAsync(shelf);
            Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/take-out", token, new { expectedSeq = 0 })).StatusCode);

            HttpResponseMessage moved = await SendAsync(HttpMethod.Post, "/api/Item/move", token, new { itemIds = new[] { itemId }, newLocationId = garage });

            Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
            using (JsonDocument item = await ReadJsonAsync(await SendAsync(HttpMethod.Get, $"/api/Item/{itemId}", token)))
            {
                Assert.Equal(garage, item.RootElement.GetProperty("locationId").GetString());
                Assert.Equal(JsonValueKind.Null, item.RootElement.GetProperty("takeOut").GetProperty("note").ValueKind);
            }

            using (JsonDocument history = await ReadJsonAsync(await SendAsync(HttpMethod.Get, $"/api/Item/{itemId}/history", token)))
            {
                JsonElement move = history.RootElement[0].GetProperty("move");
                Assert.Equal("moved", history.RootElement[0].GetProperty("kind").GetString());
                Assert.Equal(shelf, move.GetProperty("from").GetProperty("id").GetString());
                Assert.Equal("Shelf", move.GetProperty("from").GetProperty("name").GetString());
                Assert.Equal(garage, move.GetProperty("to").GetProperty("id").GetString());
                Assert.Equal("Garage", move.GetProperty("to").GetProperty("name").GetString());
            }
        }

        [Fact]
        public async Task TakeOut_WhenTheItemIsOutAlready_Answers409WithTheReason()
        {
            string token = await SignInWriterAsync();
            Guid itemId = await Rows.CommittedItemAsync();
            await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/take-out", token, new { expectedSeq = 0 });

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/take-out", token, new { note = "again", expectedSeq = 1 });

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("This item is already taken out.", await ReadMessageAsync(response));
            Assert.Single(await Rows.Events.GetHistoryAsync(itemId));
        }

        [Theory]
        [InlineData("notes")]
        [InlineData("put-back")]
        public async Task NotesAndPutBack_WhenTheItemIsNotOut_Answer409(string action)
        {
            string token = await SignInWriterAsync();
            Guid itemId = await Rows.CommittedItemAsync();

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/{action}", token, new { note = "a note", expectedSeq = 0 });

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("This item is not taken out.", await ReadMessageAsync(response));
            Assert.Empty(await Rows.Events.GetHistoryAsync(itemId));
        }

        [Fact]
        public async Task Notes_WithABlankNote_Answers400()
        {
            string token = await SignInWriterAsync();
            Guid itemId = await Rows.CommittedItemAsync();
            await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/take-out", token, new { expectedSeq = 0 });

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/notes", token, new { note = "   ", expectedSeq = 1 });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("A note is required.", await ReadMessageAsync(response));
        }

        [Theory]
        [InlineData("POST", "take-out")]
        [InlineData("POST", "notes")]
        [InlineData("POST", "put-back")]
        [InlineData("GET", "history")]
        public async Task HistoryEndpoints_WhenNoSuchItem_Answer404(string method, string action)
        {
            string token = await SignInWriterAsync();

            HttpResponseMessage response = await SendAsync(new HttpMethod(method), $"/api/Item/{Guid.NewGuid()}/{action}", token, method == "POST" ? new { note = "a note", expectedSeq = 0 } : null);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task UpdateAndMove_WhenNoSuchItem_Answer404()
        {
            string token = await SignInWriterAsync();
            string shelf = await Rows.CommittedLocationAsync("Shelf");

            HttpResponseMessage update = await SendAsync(HttpMethod.Put, $"/api/Item/{Guid.NewGuid()}", token, new { name = "Hammer" });
            HttpResponseMessage move = await SendAsync(HttpMethod.Post, "/api/Item/move", token, new { itemIds = new[] { Guid.NewGuid() }, newLocationId = shelf });

            Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, move.StatusCode);
        }

        [Theory]
        [InlineData("take-out")]
        [InlineData("notes")]
        [InlineData("put-back")]
        public async Task HistoryWrites_ByAnAccountWithoutTheWriteRole_Answer403(string action)
        {
            await CreateAccountAsync("reader@example.com", Array.Empty<string>());
            AuthResponse reader = await SignInAsync("reader@example.com");
            Guid itemId = await Rows.CommittedItemAsync();

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/{action}", reader.Token, new { note = "a note", expectedSeq = 0 });

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Empty(await Rows.Events.GetHistoryAsync(itemId));
        }

        [Fact]
        public async Task History_ByAnAccountWithoutRoles_IsReadable()
        {
            string writer = await SignInWriterAsync();
            await CreateAccountAsync("reader@example.com", Array.Empty<string>());
            AuthResponse reader = await SignInAsync("reader@example.com");
            Guid itemId = await Rows.CommittedItemAsync();
            await SendAsync(HttpMethod.Post, $"/api/Item/{itemId}/take-out", writer, new { note = "Lent to Bea", expectedSeq = 0 });

            using (JsonDocument history = await ReadJsonAsync(await SendAsync(HttpMethod.Get, $"/api/Item/{itemId}/history", reader.Token)))
            {
                Assert.Equal(1, history.RootElement.GetArrayLength());
            }
        }

        private async Task<string> SignInWriterAsync()
        {
            await CreateAccountAsync("writer@example.com", new[] { UserRole.Write });
            return (await SignInAsync("writer@example.com")).Token;
        }

        private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        }

        private static async Task<string?> ReadMessageAsync(HttpResponseMessage response)
        {
            using (JsonDocument body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync()))
            {
                return body.RootElement.GetProperty("message").GetString();
            }
        }
    }
}
