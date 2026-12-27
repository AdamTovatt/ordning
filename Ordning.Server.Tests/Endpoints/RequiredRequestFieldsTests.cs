using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ordning.Server.Auth;
using Ordning.Server.Tests.TestUtilities;

namespace Ordning.Server.Tests.Endpoints
{
    /// <summary>
    /// What the item and location endpoints ask of a request's body: a required field left out or null is refused by
    /// name before anything is written, and an optional one may be left out.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class RequiredRequestFieldsTests : WebHostTestBase
    {
        private const string AnyId = "11111111-1111-1111-1111-111111111111";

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

        public static TheoryData<string, string, string, string> RequiredFields => new TheoryData<string, string, string, string>
        {
            { "POST", "/api/Item", """{ "name": "Hammer", "locationId": "nowhere" }""", "name" },
            { "POST", "/api/Item", """{ "name": "Hammer", "locationId": "nowhere" }""", "locationId" },
            { "PUT", $"/api/Item/{AnyId}", """{ "name": "Hammer" }""", "name" },
            { "POST", "/api/Item/move", $$"""{ "itemIds": ["{{AnyId}}"], "newLocationId": "nowhere" }""", "newLocationId" },
            { "POST", "/api/Location", """{ "id": "nowhere", "name": "Shelf", "parentLocationId": "no-parent" }""", "id" },
            { "POST", "/api/Location", """{ "id": "nowhere", "name": "Shelf", "parentLocationId": "no-parent" }""", "name" },
            { "PUT", "/api/Location/nowhere", """{ "name": "Shelf" }""", "name" },
        };

        [Theory]
        [MemberData(nameof(RequiredFields))]
        public async Task Write_WithARequiredFieldLeftOut_Answers400NamingIt(string method, string path, string body, string field)
        {
            JsonObject request = JsonNode.Parse(body)!.AsObject();
            Assert.True(request.Remove(field));

            await AssertRefusedForAsync(field, await SendAsync(new HttpMethod(method), path, await SignInWriterAsync(), request));
        }

        [Theory]
        [MemberData(nameof(RequiredFields))]
        public async Task Write_WithARequiredFieldNull_Answers400NamingIt(string method, string path, string body, string field)
        {
            JsonObject request = JsonNode.Parse(body)!.AsObject();
            request[field] = null;

            await AssertRefusedForAsync(field, await SendAsync(new HttpMethod(method), path, await SignInWriterAsync(), request));
        }

        [Fact]
        public async Task Write_WithOnlyTheRequiredFields_Succeeds()
        {
            string token = await SignInWriterAsync();
            string locationId = Rows.CommittedLocationId();

            HttpResponseMessage location = await SendAsync(HttpMethod.Post, "/api/Location", token, new { id = locationId, name = "Shelf" });
            Assert.Equal(HttpStatusCode.Created, location.StatusCode);
            HttpResponseMessage renamed = await SendAsync(HttpMethod.Put, $"/api/Location/{locationId}", token, new { name = "Top shelf" });
            Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
            HttpResponseMessage item = await SendAsync(HttpMethod.Post, "/api/Item", token, new { name = "Hammer", locationId });
            Assert.Equal(HttpStatusCode.Created, item.StatusCode);
            HttpResponseMessage changed = await SendAsync(HttpMethod.Put, item.Headers.Location!.ToString(), token, new { name = "Mallet" });
            Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        }

        private async Task<string> SignInWriterAsync()
        {
            await CreateAccountAsync("writer@example.com", new[] { UserRole.Write });
            return (await SignInAsync("writer@example.com")).Token;
        }

        // The other refusals of these requests, such as an unknown location, are 400s too, but have no "errors".
        private static async Task AssertRefusedForAsync(string field, HttpResponseMessage response)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            using (JsonDocument body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync()))
            {
                // Left out, the field is named in the message, in quotes; null, it is the error's key.
                IEnumerable<string> named = body.RootElement.GetProperty("errors").EnumerateObject()
                    .SelectMany(error => error.Value.EnumerateArray().Select(message => message.GetString()).Prepend($"'{error.Name}'"))
                    .OfType<string>();
                Assert.Contains(named, text => text.Contains($"'{field}'", StringComparison.OrdinalIgnoreCase));
            }
        }
    }
}
