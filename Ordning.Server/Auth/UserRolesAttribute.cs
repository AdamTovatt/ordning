namespace Ordning.Server.Auth
{
    /// <summary>
    /// Marks a property that holds <see cref="UserRole"/> names, so the API's schema lists them as the
    /// <c>UserRole</c> values (<c>OpenApi/UserRoleSchemaFilter</c>) and the client's generated types carry the
    /// set.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class UserRolesAttribute : Attribute
    {
    }
}
