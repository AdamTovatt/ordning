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
    }
}
