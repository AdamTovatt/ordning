using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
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
        public void GetSwagger_ForAListOfRoles_RefersToTheOneListOfThem()
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            IOpenApiSchema role = SchemaIn(document, UserRoleSchemaFilter.SchemaId);
            Assert.Equal(UserRole.All, EnumNames(role));
            Assert.Equal(UserRoleSchemaFilter.SchemaId, ReferencedId(PropertyIn(document, "User", "roles").Items));
            Assert.Equal(UserRoleSchemaFilter.SchemaId, ReferencedId(PropertyIn(document, "UpdateRolesRequest", "roles").Items));
        }

        [Theory]
        [InlineData("Item", "takeOut", "ItemTakeOut")]
        [InlineData("Item", "photo", "ItemPhoto")]
        [InlineData("ItemEvent", "move", "ItemEventMove")]
        public void GetSwagger_ForAPropertyOfAClassTypeThatMayBeNull_MarksItNullable(string schema, string property, string referenced)
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            // The client's generated type is then "T | null", and its pages handle the null.
            IOpenApiSchema value = PropertyIn(document, schema, property);
            Assert.True(IsNullable(value));
            Assert.Equal(referenced, ReferencedId(Assert.Single(value.AllOf ?? [])));
            Assert.Contains(property, SchemaIn(document, schema).Required ?? new HashSet<string>());
        }

        [Theory]
        [InlineData("ItemEventMove", "from")]
        [InlineData("ItemEventMove", "to")]
        [InlineData("LocationTreeNode", "location")]
        [InlineData("Item", "name")]
        [InlineData("ItemEvent", "userName")]
        public void GetSwagger_ForAPropertyThatIsNeverNull_MarksItNotNullable(string schema, string property)
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            // As its C# annotation says, so the client's generated type holds no null it would have to handle.
            Assert.False(IsNullable(PropertyIn(document, schema, property)));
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
        [InlineData("CreateItemRequest", "name")]
        [InlineData("CreateItemRequest", "locationId")]
        [InlineData("UpdateItemRequest", "name")]
        [InlineData("MoveItemsRequest", "newLocationId")]
        [InlineData("CreateLocationRequest", "id")]
        [InlineData("CreateLocationRequest", "name")]
        [InlineData("UpdateLocationRequest", "name")]
        [InlineData("ItemPhoto", "thumbnailUrl")]
        [InlineData("ItemPhoto", "previewUrl")]
        [InlineData("ItemSearchResponse", "results")]
        [InlineData("LocationSearchResponse", "hasMore")]
        [InlineData("Passkey", "lastUsedAt")]
        public void GetSwagger_ForARequiredMember_ListsItsPropertyAsRequired(string schema, string property)
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            // So the client's generated type has it always, not as an optional "?:" its pages must fall back from.
            Assert.Contains(property, SchemaIn(document, schema).Required ?? new HashSet<string>());
        }

        [Fact]
        public void GetSwagger_ForTheKindsOfItemEvents_NamesThemAsTheDatabaseDoes()
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            Assert.Equal(new[] { "taken_out", "note", "put_back", "moved" }, EnumNames(SchemaIn(document, "ItemEventKind")));
        }

        [Theory]
        [InlineData("PasskeyRegistrationCeremony", "options")]
        [InlineData("PasskeySignInCeremony", "options")]
        [InlineData("AddPasskeyRequest", "credential")]
        [InlineData("PasskeySignInRequest", "credential")]
        public void GetSwagger_ForWebAuthnsOwnJson_DescribesAnObjectOfAnyMembers(string schema, string property)
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            // EasyReasy.Auth's converters write another shape than the C# types have, so none may be described.
            IOpenApiSchema value = PropertyIn(document, schema, property);
            Assert.IsType<OpenApiSchema>(value);
            Assert.Equal(JsonSchemaType.Object, value.Type);
            Assert.Null(value.Properties);
            Assert.NotNull(value.AdditionalProperties);
            Assert.Null(value.AdditionalProperties.Type);
        }

        private static IOpenApiSchema SchemaIn(OpenApiDocument document, string schema)
        {
            return Assert.Contains(schema, document.Components?.Schemas ?? new Dictionary<string, IOpenApiSchema>());
        }

        private static IOpenApiSchema PropertyIn(OpenApiDocument document, string schema, string property)
        {
            return Assert.Contains(property, SchemaIn(document, schema).Properties ?? new Dictionary<string, IOpenApiSchema>());
        }

        private static string? ReferencedId(IOpenApiSchema? schema)
        {
            return Assert.IsType<OpenApiSchemaReference>(schema).Reference.Id;
        }

        private static bool IsNullable(IOpenApiSchema schema)
        {
            return schema.Type?.HasFlag(JsonSchemaType.Null) == true;
        }

        private static IEnumerable<string> EnumNames(IOpenApiSchema schema)
        {
            return (schema.Enum ?? []).Select(value => value.GetValue<string>());
        }
    }
}
