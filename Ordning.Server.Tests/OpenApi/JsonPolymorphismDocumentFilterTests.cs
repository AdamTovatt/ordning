using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Ordning.Server.OpenApi;
using Ordning.Server.Tests.TestUtilities;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Ordning.Server.Tests.OpenApi
{
    /// <summary>
    /// Unit tests for JsonPolymorphismDocumentFilter on documents of polymorphic types of its own, accepted and
    /// answered by operations built here. The API's own document is in ApiDocumentTests.
    /// </summary>
    public class JsonPolymorphismDocumentFilterTests
    {
        private const string OtherExtension = "x-other";

        [Fact]
        public void Apply_WhenOnlyTheBasesOneOfRefersToADerivedType_KeepsTheDocumentAndRemovesOnlyTheMark()
        {
            OpenApiDocument document = Document(answered: new[] { typeof(IShape) });
            OpenApiSchema circle = document.Components.Schemas[nameof(Circle)];
            circle.Extensions.Add(OtherExtension, new OpenApiBoolean(true));

            Apply(document);

            Assert.Equal(nameof(Circle), Assert.Single(document.Components.Schemas[nameof(IShape)].OneOf).Reference.Id);
            Assert.False(circle.Extensions.ContainsKey(JsonPolymorphismSchemaFilter.DerivedTypeExtension));
            Assert.True(circle.Extensions.ContainsKey(OtherExtension));
        }

        [Fact]
        public void Apply_WhenAResponseRefersToADerivedType_Throws()
        {
            OpenApiDocument document = Document(answered: new[] { typeof(IShape), typeof(Circle) });

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Apply(document));

            Assert.Contains($"{nameof(Circle)} at #/paths/~1{nameof(Circle)}/get/responses/200", exception.Message);
        }

        [Fact]
        public void Apply_WhenARequestBodyRefersToADerivedType_Throws()
        {
            OpenApiDocument document = Document(answered: new[] { typeof(IShape) }, accepted: new[] { typeof(Circle) });

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Apply(document));

            Assert.Contains($"{nameof(Circle)} at #/paths/~1{nameof(Circle)}/post/requestBody", exception.Message);
        }

        [Fact]
        public void Apply_WhenAMemberRefersToADerivedTypeWhoseBaseTheDocumentNeverNames_Throws()
        {
            OpenApiDocument document = Document(answered: new[] { typeof(Frame) });

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Apply(document));

            Assert.Contains($"{nameof(Circle)} at #/components/schemas/{nameof(Frame)}/properties/circle", exception.Message);
        }

        // A document with a GET at "/{type name}" answering each answered type and a POST at "/{type name}" taking
        // each accepted one as its body.
        private static OpenApiDocument Document(Type[] answered, Type[]? accepted = null)
        {
            SchemaGenerator generator = PolymorphismSchemaGenerator.Create();
            SchemaRepository repository = new SchemaRepository();
            OpenApiPaths paths = new OpenApiPaths();

            foreach (Type type in answered)
            {
                OpenApiResponse response = new OpenApiResponse();
                response.Content.Add("application/json", new OpenApiMediaType { Schema = generator.GenerateSchema(type, repository) });
                PathFor(paths, type).Operations.Add(OperationType.Get, new OpenApiOperation { Responses = new OpenApiResponses { ["200"] = response } });
            }

            foreach (Type type in accepted ?? Array.Empty<Type>())
            {
                OpenApiRequestBody body = new OpenApiRequestBody();
                body.Content.Add("application/json", new OpenApiMediaType { Schema = generator.GenerateSchema(type, repository) });
                PathFor(paths, type).Operations.Add(OperationType.Post, new OpenApiOperation { RequestBody = body, Responses = new OpenApiResponses() });
            }

            return new OpenApiDocument { Paths = paths, Components = new OpenApiComponents { Schemas = repository.Schemas } };
        }

        private static OpenApiPathItem PathFor(OpenApiPaths paths, Type type)
        {
            string path = $"/{type.Name}";
            if (!paths.TryGetValue(path, out OpenApiPathItem? item))
            {
                item = new OpenApiPathItem();
                paths.Add(path, item);
            }

            return item;
        }

        private static void Apply(OpenApiDocument document)
        {
            new JsonPolymorphismDocumentFilter().Apply(document, new DocumentFilterContext(Array.Empty<ApiDescription>(), PolymorphismSchemaGenerator.Create(), new SchemaRepository()));
        }

        [JsonDerivedType(typeof(Circle), "circle")]
        private interface IShape
        {
        }

        private sealed class Circle : IShape
        {
            public required double Radius { get; init; }
        }

        private sealed class Frame
        {
            public required Circle Circle { get; init; }
        }
    }
}
