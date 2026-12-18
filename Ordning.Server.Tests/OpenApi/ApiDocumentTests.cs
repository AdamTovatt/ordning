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
        [InlineData("ItemEvent", "move", "ItemEventMove")]
        public void GetSwagger_MarksAPropertyOfAClassTypeThatMayBeNullAsNullable(string schema, string property, string referenced)
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            // The client's generated type is then "T | null", and its pages handle the null.
            OpenApiSchema value = document.Components.Schemas[schema].Properties[property];
            Assert.True(value.Nullable);
            Assert.Equal(referenced, Assert.Single(value.AllOf).Reference.Id);
            Assert.Contains(property, document.Components.Schemas[schema].Required);
        }

        [Fact]
        public void GetSwagger_NamesTheKindsOfItemEventsAsTheDatabaseDoes()
        {
            OpenApiDocument document = App.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");

            Assert.Equal(new[] { "taken_out", "note", "put_back", "moved" }, document.Components.Schemas["ItemEventKind"].Enum.Select(value => ((OpenApiString)value).Value));
        }
    }
}
