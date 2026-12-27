using System.Text.Json;
using Ordning.Server.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Ordning.Server.Tests.TestUtilities
{
    /// <summary>
    /// Makes schemas of polymorphic types as the web host's API document does, for the OpenApi filters' unit tests:
    /// JSON as the web host writes it, a member of a class type wrapped in allOf, and
    /// <see cref="JsonPolymorphismSchemaFilter"/> applied.
    /// </summary>
    public static class PolymorphismSchemaGenerator
    {
        /// <summary>Gets the options the web host writes JSON with.</summary>
        public static JsonSerializerOptions SerializerOptions { get; } = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        /// <summary>
        /// Creates a schema generator.
        /// </summary>
        /// <returns>The generator.</returns>
        public static SchemaGenerator Create()
        {
            SchemaGeneratorOptions options = new SchemaGeneratorOptions { UseAllOfToExtendReferenceSchemas = true };
            options.SchemaFilters.Add(new JsonPolymorphismSchemaFilter());
            return new SchemaGenerator(options, new JsonSerializerDataContractResolver(SerializerOptions));
        }
    }
}
