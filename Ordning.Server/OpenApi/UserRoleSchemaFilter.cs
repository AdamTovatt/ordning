using System.Reflection;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Ordning.Server.Auth;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Ordning.Server.OpenApi
{
    /// <summary>
    /// Lists the roles in the API document: a <see cref="SchemaId"/> schema whose values are
    /// <see cref="UserRole.All"/>, which every property marked <see cref="UserRolesAttribute"/> holds a list of.
    /// The client's generated types then carry the set, as a type and as a list of its values.
    /// </summary>
    public sealed class UserRoleSchemaFilter : ISchemaFilter
    {
        /// <summary>The name of the schema the roles are listed in.</summary>
        public const string SchemaId = "UserRole";

        /// <inheritdoc />
        public void Apply(OpenApiSchema schema, SchemaFilterContext context)
        {
            if (context.MemberInfo?.GetCustomAttribute<UserRolesAttribute>() == null)
            {
                return;
            }

            if (schema.Type != "array")
            {
                throw new InvalidOperationException(
                    $"{context.MemberInfo.DeclaringType?.Name}.{context.MemberInfo.Name} is marked as holding roles but is no list.");
            }

            if (!context.SchemaRepository.Schemas.ContainsKey(SchemaId))
            {
                context.SchemaRepository.AddDefinition(SchemaId, new OpenApiSchema
                {
                    Type = "string",
                    Description = "A role an account can hold: admin manages users, write changes items and locations.",
                    Enum = UserRole.All.Select(role => (IOpenApiAny)new OpenApiString(role)).ToList(),
                });
            }

            schema.Items = new OpenApiSchema
            {
                Reference = new OpenApiReference { Type = ReferenceType.Schema, Id = SchemaId },
            };
        }
    }
}
