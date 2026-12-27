using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Ordning.Server.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Ordning.Server.Tests.OpenApi
{
    /// <summary>
    /// Unit tests for JsonPolymorphismSchemaFilter on polymorphic types of its own, the shapes the API's types do not
    /// take included. The API's ItemEvent is in ApiDocumentTests.
    /// </summary>
    public class JsonPolymorphismSchemaFilterTests
    {
        // As the web host writes JSON.
        private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        [Fact]
        public void GenerateSchema_WhenAnInterfaceListsItsTypesWithoutNamingTheDiscriminator_DescribesThemUnderSystemTextJsonsDefault()
        {
            SchemaRepository repository = new SchemaRepository();

            Generator().GenerateSchema(typeof(IShape), repository);

            // As the serializer writes a circle: its discriminator first, then its members.
            using JsonDocument written = JsonDocument.Parse(JsonSerializer.Serialize<IShape>(new Circle { Radius = 2 }, SerializerOptions));
            JsonProperty[] members = written.RootElement.EnumerateObject().ToArray();
            OpenApiSchema shape = repository.Schemas[nameof(IShape)];
            Assert.Equal(members[0].Name, shape.Discriminator.PropertyName);
            KeyValuePair<string, string> mapping = Assert.Single(shape.Discriminator.Mapping);
            Assert.Equal(members[0].Value.GetString(), mapping.Key);
            Assert.Equal("#/components/schemas/Circle", mapping.Value);
            OpenApiSchema circle = repository.Schemas[nameof(Circle)];
            Assert.Equal(members.Select(member => member.Name), circle.Properties.Keys);
            Assert.Equal(mapping.Key, ((OpenApiString)Assert.Single(circle.Properties[members[0].Name].Enum)).Value);
        }

        [Fact]
        public void GenerateSchema_WhenAMemberIsOfAPolymorphicType_RefersToItsSchema()
        {
            SchemaRepository repository = new SchemaRepository();

            Generator().GenerateSchema(typeof(Drawing), repository);

            OpenApiSchema shape = repository.Schemas[nameof(Drawing)].Properties["shape"];
            Assert.Equal(nameof(IShape), Assert.Single(shape.AllOf).Reference.Id);
            Assert.Empty(shape.OneOf);
            Assert.Null(shape.Discriminator);
        }

        [Fact]
        public void GenerateSchema_WhenADerivedTypeIsNamedByANumber_Throws()
        {
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Generator().GenerateSchema(typeof(Numbered), new SchemaRepository()));

            Assert.Contains(nameof(NumberedOne), exception.Message);
        }

        [Fact]
        public void GenerateSchema_WhenTwoBasesListTheSameType_Throws()
        {
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Generator().GenerateSchema(typeof(Listed), new SchemaRepository()));

            Assert.Contains($"{nameof(ListingBase)} and {nameof(IListing)}", exception.Message);
        }

        private static SchemaGenerator Generator()
        {
            // A member of a class type is wrapped in allOf, as the web host's document does, and filtered as itself.
            SchemaGeneratorOptions options = new SchemaGeneratorOptions { UseAllOfToExtendReferenceSchemas = true };
            options.SchemaFilters.Add(new JsonPolymorphismSchemaFilter());
            return new SchemaGenerator(options, new JsonSerializerDataContractResolver(SerializerOptions));
        }

        [JsonDerivedType(typeof(Circle), "circle")]
        private interface IShape
        {
        }

        private sealed class Circle : IShape
        {
            public required double Radius { get; init; }
        }

        private sealed class Drawing
        {
            public required IShape Shape { get; init; }
        }

        [JsonDerivedType(typeof(NumberedOne), 1)]
        private abstract class Numbered
        {
        }

        private sealed class NumberedOne : Numbered
        {
        }

        [JsonDerivedType(typeof(Listed), "listed")]
        private interface IListing
        {
        }

        [JsonDerivedType(typeof(Listed), "listed")]
        private abstract class ListingBase
        {
        }

        private sealed class Listed : ListingBase, IListing
        {
        }
    }
}
