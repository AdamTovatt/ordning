using EasyReasy.Auth;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Ordning.Server.OpenApi
{
    /// <summary>
    /// WebAuthn's own JSON in the API document, as open objects: EasyReasy.Auth's converters write and read it
    /// whatever the C# types look like, so describing those types would describe the wrong shape. The client
    /// types it as the browser's own <c>PublicKeyCredential*JSON</c> (<c>lib/webauthn.ts</c>).
    /// </summary>
    public static class WebAuthnSchemas
    {
        /// <summary>
        /// Maps the WebAuthn options and answers to open objects.
        /// </summary>
        /// <param name="options">Swashbuckle's generator options.</param>
        public static void MapWebAuthnTypes(this SwaggerGenOptions options)
        {
            options.MapType<PublicKeyCredentialCreationOptions>(OpenObject);
            options.MapType<PublicKeyCredentialRequestOptions>(OpenObject);
            options.MapType<WebAuthnRegistrationResponse>(OpenObject);
            options.MapType<WebAuthnAuthenticationResponse>(OpenObject);
        }

        private static OpenApiSchema OpenObject()
        {
            // Any member of any value: the browser's types say what each one is.
            return new OpenApiSchema { Type = JsonSchemaType.Object, AdditionalProperties = new OpenApiSchema() };
        }
    }
}
