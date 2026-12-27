using System.Collections.Specialized;
using System.Globalization;
using System.Web;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Template;
using Ordning.Server.Items;
using Ordning.Server.Items.Photos;

namespace Ordning.Server.Tests.Photos
{
    /// <summary>
    /// Reads an issued photo URL back as the photo route binds it: through the route template itself, so a URL the route
    /// would not match fails here.
    /// </summary>
    internal static class TestPhotoLinks
    {
        private static readonly TemplateMatcher PhotoRoute = new TemplateMatcher(
            TemplateParser.Parse($"{ItemRoutes.Controller}/{ItemRoutes.PhotoOfSize}"),
            new RouteValueDictionary());

        public static SignedPhotoLink LinkFrom(string url)
        {
            string[] pathAndQuery = url.Split('?', 2);
            RouteValueDictionary routeValues = new RouteValueDictionary();
            if (!PhotoRoute.TryMatch(pathAndQuery[0], routeValues))
            {
                throw new InvalidOperationException($"The photo route does not match the URL {url}.");
            }

            NameValueCollection query = HttpUtility.ParseQueryString(pathAndQuery[1]);
            string size = routeValues["size"] as string ?? string.Empty;
            return new SignedPhotoLink
            {
                ItemId = Guid.Parse(routeValues["id"] as string ?? string.Empty),
                Size = PhotoSizes.Parse(size) ?? throw new InvalidOperationException($"The URL names no size: {url}"),
                FileId = Guid.Parse(query[ItemRoutes.PhotoFileQuery] ?? string.Empty),
                Expires = long.Parse(query[ItemRoutes.PhotoExpiresQuery] ?? string.Empty, CultureInfo.InvariantCulture),
                Signature = query[ItemRoutes.PhotoSignatureQuery] ?? string.Empty,
            };
        }
    }
}
