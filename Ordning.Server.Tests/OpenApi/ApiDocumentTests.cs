using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Ordning.Server.Auth;
using Ordning.Server.OpenApi;
using Ordning.Server.Tests.TestUtilities;
using Swashbuckle.AspNetCore.Swagger;

namespace Ordning.Server.Tests.OpenApi
{
    /// <summary>
    /// The API document the client's types are generated from, as the server composes it.
    /// </summary>
    [Collection(UserAccountsCollection.Name)]
    public class ApiDocumentTests : WebHostTestBase
    {
        [Fact]
        public void GetSwagger_ListsTheRolesOnce_AndEveryRoleListHoldsThem()
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            OpenApiSchema role = document.Components.Schemas[UserRoleSchemaFilter.SchemaId];
            Assert.Equal(UserRole.All, role.Enum.Select(value => ((OpenApiString)value).Value));
            Assert.Equal(UserRoleSchemaFilter.SchemaId, document.Components.Schemas["User"].Properties["roles"].Items.Reference.Id);
            Assert.Equal(UserRoleSchemaFilter.SchemaId, document.Components.Schemas["UpdateRolesRequest"].Properties["roles"].Items.Reference.Id);
        }

        [Theory]
        [InlineData("Item", "takeOut", "ItemTakeOut")]
        [InlineData("Item", "photo", "ItemPhoto")]
        [InlineData("ItemEvent", "move", "ItemEventMove")]
        [InlineData("ItemEvent", "addedTo", "ItemEventLocation")]
        public void GetSwagger_MarksAPropertyOfAClassTypeThatMayBeNullAsNullable(string schema, string property, string referenced)
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            // The client's generated type is then "T | null", and its pages handle the null.
            OpenApiSchema value = document.Components.Schemas[schema].Properties[property];
            Assert.True(value.Nullable);
            Assert.Equal(referenced, Assert.Single(value.AllOf).Reference.Id);
            Assert.Contains(property, document.Components.Schemas[schema].Required);
        }

        [Theory]
        [InlineData("ItemEventMove", "from")]
        [InlineData("ItemEventMove", "to")]
        [InlineData("LocationTreeNode", "location")]
        [InlineData("Item", "name")]
        [InlineData("ItemEvent", "userName")]
        public void GetSwagger_MarksAPropertyThatIsNeverNullAsNotNullable(string schema, string property)
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            // As its C# annotation says, so the client's generated type holds no null it would have to handle.
            Assert.False(document.Components.Schemas[schema].Properties[property].Nullable);
        }

        [Theory]
        [InlineData("Location", "id")]
        [InlineData("Location", "name")]
        [InlineData("Location", "description")]
        [InlineData("LocationTreeNode", "location")]
        [InlineData("LocationTreeNode", "children")]
        [InlineData("Item", "lastSeq")]
        [InlineData("TakeOutItemRequest", "expectedSeq")]
        [InlineData("AddItemNoteRequest", "expectedSeq")]
        [InlineData("PutBackItemRequest", "expectedSeq")]
        [InlineData("ItemPhoto", "thumbnailUrl")]
        [InlineData("ItemPhoto", "previewUrl")]
        [InlineData("ItemSearchResponse", "results")]
        [InlineData("LocationSearchResponse", "hasMore")]
        [InlineData("Passkey", "lastUsedAt")]
        public void GetSwagger_ListsAPropertyOfARequiredMemberAsRequired(string schema, string property)
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            // So the client's generated type has it always, not as an optional "?:" its pages must fall back from.
            Assert.Contains(property, document.Components.Schemas[schema].Required);
        }

        [Fact]
        public void GetSwagger_NamesTheKindsOfItemEventsAsTheDatabaseDoes()
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            Assert.Equal(new[] { "added", "taken_out", "note", "put_back", "moved" }, document.Components.Schemas["ItemEventKind"].Enum.Select(value => ((OpenApiString)value).Value));
        }
    }
}
