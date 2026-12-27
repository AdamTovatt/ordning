using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Ordning.Server.OpenApi
{
    /// <summary>
    /// Describes a type System.Text.Json writes polymorphically, one listing its <see cref="JsonDerivedTypeAttribute"/>
    /// types, as it is written: the base's schema is a <c>oneOf</c> of them, with a discriminator mapping each one's
    /// name to it, and each derived type's schema holds every member it is written with, the discriminator first,
    /// holding only its own name. The client's generated base type is then a union keyed on the discriminator.
    /// Swashbuckle reads none of these attributes itself.
    /// </summary>
    public sealed class JsonPolymorphismSchemaFilter : ISchemaFilter
    {
        /// <summary>
        /// The extension that marks a derived type's schema, for <see cref="JsonPolymorphismDocumentFilter"/> to
        /// check every reference to it by, and remove.
        /// </summary>
        public const string DerivedTypeExtension = "x-json-derived-type";

        // What System.Text.Json writes the discriminator as when no JsonPolymorphicAttribute names another.
        private const string DefaultDiscriminatorName = "$type";

        /// <inheritdoc />
        public void Apply(OpenApiSchema schema, SchemaFilterContext context)
        {
            // Only a type's own schema; a member or parameter of the type refers to it.
            if (context.MemberInfo != null || context.ParameterInfo != null)
            {
                return;
            }

            if (DerivedTypes(context.Type).Any())
            {
                DescribeAsUnion(schema, context);
            }

            Type? polymorphicBase = PolymorphicBaseOf(context.Type);
            if (polymorphicBase != null)
            {
                AddDiscriminator(schema, polymorphicBase, context.Type);
            }
        }

        private static void DescribeAsUnion(OpenApiSchema schema, SchemaFilterContext context)
        {
            // Every member is written on a derived type, so the base is only the choice between them.
            schema.Type = null;
            schema.Properties.Clear();
            schema.Required.Clear();
            schema.AdditionalPropertiesAllowed = true;
            schema.Discriminator = new OpenApiDiscriminator { PropertyName = DiscriminatorName(context.Type) };

            foreach (JsonDerivedTypeAttribute derived in DerivedTypes(context.Type))
            {
                OpenApiSchema reference = context.SchemaGenerator.GenerateSchema(derived.DerivedType, context.SchemaRepository);
                schema.OneOf.Add(reference);
                schema.Discriminator.Mapping.Add(DiscriminatorValue(derived, context.Type), reference.Reference.ReferenceV3);
            }
        }

        private static void AddDiscriminator(OpenApiSchema schema, Type polymorphicBase, Type derivedType)
        {
            string name = DiscriminatorName(polymorphicBase);
            JsonDerivedTypeAttribute derived = DerivedTypes(polymorphicBase).Single(attribute => attribute.DerivedType == derivedType);

            // First, where the serializer writes it. A member of the same name throws here, as it does there.
            Dictionary<string, OpenApiSchema> properties = new Dictionary<string, OpenApiSchema>
            {
                [name] = new OpenApiSchema
                {
                    Type = "string",
                    Enum = new List<IOpenApiAny> { new OpenApiString(DiscriminatorValue(derived, polymorphicBase)) },
                },
            };
            foreach (KeyValuePair<string, OpenApiSchema> property in schema.Properties)
            {
                properties.Add(property.Key, property.Value);
            }

            schema.Properties = properties;
            schema.Required.Add(name);
            schema.Extensions[DerivedTypeExtension] = new OpenApiBoolean(true);
        }

        private static Type? PolymorphicBaseOf(Type type)
        {
            List<Type> bases = Supertypes(type)
                .Where(supertype => DerivedTypes(supertype).Any(derived => derived.DerivedType == type))
                .ToList();

            if (bases.Count > 1)
            {
                throw new InvalidOperationException(
                    $"{type.Name} is a derived type of {string.Join(" and ", bases.Select(supertype => supertype.Name))}, so its schema can hold only one of their discriminators.");
            }

            return bases.SingleOrDefault();
        }

        private static IEnumerable<Type> Supertypes(Type type)
        {
            for (Type? baseType = type.BaseType; baseType != null; baseType = baseType.BaseType)
            {
                yield return baseType;
            }

            foreach (Type implemented in type.GetInterfaces())
            {
                yield return implemented;
            }
        }

        private static IEnumerable<JsonDerivedTypeAttribute> DerivedTypes(Type polymorphicBase)
        {
            return polymorphicBase.GetCustomAttributes<JsonDerivedTypeAttribute>(inherit: false);
        }

        private static string DiscriminatorName(Type polymorphicBase)
        {
            return polymorphicBase.GetCustomAttribute<JsonPolymorphicAttribute>(inherit: false)?.TypeDiscriminatorPropertyName
                ?? DefaultDiscriminatorName;
        }

        private static string DiscriminatorValue(JsonDerivedTypeAttribute derived, Type polymorphicBase)
        {
            // An OpenAPI discriminator maps strings; a derived type named by a number, or by nothing, is not written
            // with one.
            return derived.TypeDiscriminator as string
                ?? throw new InvalidOperationException(
                    $"{derived.DerivedType.Name} is a derived type of {polymorphicBase.Name} without a string discriminator, which OpenAPI's discriminator needs.");
        }
    }
}
