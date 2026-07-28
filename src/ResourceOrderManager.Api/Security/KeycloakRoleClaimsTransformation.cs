using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace ResourceOrderManager.Api.Security;

public sealed class KeycloakRoleClaimsTransformation(IConfiguration configuration) : IClaimsTransformation
{
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated) return Task.FromResult(principal);
        AddRoles(identity, principal.FindFirst("realm_access")?.Value, "roles");
        var resourceAccess = principal.FindFirst("resource_access")?.Value;
        if (!string.IsNullOrWhiteSpace(resourceAccess))
        {
            using var doc = JsonDocument.Parse(resourceAccess);
            var clientId = configuration["Keycloak:ApiClientId"] ?? "resourceflow-api";
            if (doc.RootElement.TryGetProperty(clientId, out var client)) AddRoles(identity, client.GetRawText(), "roles");
        }
        return Task.FromResult(principal);
    }

    private static void AddRoles(ClaimsIdentity identity, string? json, string property)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty(property, out var roles)) return;
        foreach (var role in roles.EnumerateArray().Select(x=>x.GetString()).Where(x=>x is not null))
            if (!identity.HasClaim(ClaimTypes.Role, role!)) identity.AddClaim(new Claim(ClaimTypes.Role, role!));
    }
}
