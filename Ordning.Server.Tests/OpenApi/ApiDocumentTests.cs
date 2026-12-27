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
        // What every kind of item event is written with.
        private static readonly string[] MembersOfEveryItemEvent = { "kind", "id", "seq", "userName", "occurredAt" };

        // Each kind of item event, by the name item_event.kind stores: its schema, and what else it is written with.
        private static readonly Dictionary<string, (string Schema, string[] OwnMembers)> ItemEventKinds = new Dictionary<string, (string Schema, string[] OwnMembers)>
        {
            ["added"] = ("ItemAddedEvent", new[] { "to" }),
            ["taken_out"] = ("ItemTakenOutEvent", new[] { "note" }),
            ["note"] = ("ItemNoteEvent", new[] { "note" }),
            ["put_back"] = ("ItemPutBackEvent", Array.Empty<string>()),
            ["moved"] = ("ItemMovedEvent", new[] { "from", "to" }),
        };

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
        [InlineData("ItemTakenOutEvent", "note")]
        [InlineData("Location", "description")]
        public void GetSwagger_MarksAStringThatMayBeNullAsNullable(string schema, string property)
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            // The client's generated type is then "string | null", and its pages handle the null.
            Assert.True(document.Components.Schemas[schema].Properties[property].Nullable);
        }

        [Theory]
        [InlineData("ItemMovedEvent", "from")]
        [InlineData("ItemMovedEvent", "to")]
        [InlineData("ItemAddedEvent", "to")]
        [InlineData("ItemNoteEvent", "note")]
        [InlineData("LocationTreeNode", "location")]
        [InlineData("Item", "name")]
        [InlineData("ItemPutBackEvent", "userName")]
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
        [InlineData("ItemTakenOutEvent", "note")]
        [InlineData("ItemMovedEvent", "seq")]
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
        public void GetSwagger_DescribesAnItemEventAsOneOfItsKinds_EachNamedAsTheDatabaseDoes()
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            // The client's generated ItemEvent is then a union it narrows by kind.
            OpenApiSchema itemEvent = document.Components.Schemas["ItemEvent"];
            Assert.Equal(ItemEventKinds.Values.Select(kind => kind.Schema).Order(), itemEvent.OneOf.Select(kind => kind.Reference.Id).Order());
            Assert.Null(itemEvent.Type);
            Assert.Empty(itemEvent.Properties);
            Assert.Empty(itemEvent.Required);
            Assert.True(itemEvent.AdditionalPropertiesAllowed);
            Assert.Equal("kind", itemEvent.Discriminator.PropertyName);
            Assert.Equal(ItemEventKinds.ToDictionary(kind => kind.Key, kind => $"#/components/schemas/{kind.Value.Schema}"), itemEvent.Discriminator.Mapping);
        }

        [Fact]
        public void GetSwagger_DescribesEachKindOfItemEventByItsNameFirst_ThenEveryOtherMemberItIsWrittenWith()
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            Assert.All(ItemEventKinds, kind =>
            {
                OpenApiSchema schema = document.Components.Schemas[kind.Value.Schema];
                // First, as the serializer writes it.
                Assert.Equal("kind", schema.Properties.Keys.First());
                Assert.Equal(kind.Key, ((OpenApiString)Assert.Single(schema.Properties["kind"].Enum)).Value);
                Assert.Contains("kind", schema.Required);
                Assert.Equal(MembersOfEveryItemEvent.Concat(kind.Value.OwnMembers).Order(), schema.Properties.Keys.Order());
                Assert.Empty(schema.AllOf);
                // The mark the document's check reads is gone from what is published.
                Assert.False(schema.Extensions.ContainsKey(JsonPolymorphismSchemaFilter.DerivedTypeExtension));
            });
        }
    }
}
