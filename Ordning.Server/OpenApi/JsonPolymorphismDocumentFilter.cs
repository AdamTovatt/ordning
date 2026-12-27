using Microsoft.OpenApi.Interfaces;
using Microsoft.OpenApi.Models;
using Microsoft.OpenApi.Services;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Ordning.Server.OpenApi
{
    /// <summary>
    /// Refuses an API document that refers to a derived type's schema anywhere but in its base's <c>oneOf</c>, as
    /// <see cref="JsonPolymorphismSchemaFilter"/> writes them, then removes the extension that filter marks those
    /// schemas with. A derived type's schema holds the discriminator, which System.Text.Json writes only for a value
    /// it writes as the base: a response, request or member of the derived type itself goes without it, and so does
    /// one whose base the document never names, so the schema would describe a member that is never there.
    /// </summary>
    public sealed class JsonPolymorphismDocumentFilter : IDocumentFilter
    {
        /// <inheritdoc />
        public void Apply(OpenApiDocument document, DocumentFilterContext context)
        {
            List<KeyValuePair<string, OpenApiSchema>> derivedTypes = document.Components.Schemas
                .Where(schema => schema.Value.Extensions.ContainsKey(JsonPolymorphismSchemaFilter.DerivedTypeExtension))
                .ToList();

            // Each place a base's oneOf refers to one of its derived types from.
            HashSet<SchemaReference> allowed = new HashSet<SchemaReference>();
            foreach (KeyValuePair<string, OpenApiSchema> polymorphicBase in document.Components.Schemas.Where(schema => schema.Value.Discriminator != null))
            {
                for (int index = 0; index < polymorphicBase.Value.OneOf.Count; index++)
                {
                    allowed.Add(new SchemaReference(polymorphicBase.Value.OneOf[index].Reference.Id, $"#/components/schemas/{polymorphicBase.Key}/oneOf/{index}"));
                }
            }

            SchemaReferences references = new SchemaReferences();
            new OpenApiWalker(references).Walk(document);

            HashSet<string> derivedIds = derivedTypes.Select(derived => derived.Key).ToHashSet();
            List<string> strays = references.Found
                .Where(reference => derivedIds.Contains(reference.Id) && !allowed.Contains(reference))
                .Select(reference => $"{reference.Id} at {reference.Place}")
                .ToList();
            if (strays.Count > 0)
            {
                throw new InvalidOperationException(
                    $"A derived type is referred to outside its base's oneOf, where it is written without its discriminator: {string.Join(", ", strays)}.");
            }

            foreach (KeyValuePair<string, OpenApiSchema> derived in derivedTypes)
            {
                derived.Value.Extensions.Remove(JsonPolymorphismSchemaFilter.DerivedTypeExtension);
            }
        }

        // Every reference to a schema in the document, and where it is.
        private sealed class SchemaReferences : OpenApiVisitorBase
        {
            public List<SchemaReference> Found { get; } = new List<SchemaReference>();

            public override void Visit(IOpenApiReferenceable referenceable)
            {
                if (referenceable is OpenApiSchema && referenceable.Reference.Type == ReferenceType.Schema)
                {
                    Found.Add(new SchemaReference(referenceable.Reference.Id, PathString));
                }
            }
        }

        private sealed record SchemaReference(string Id, string Place);
    }
}
