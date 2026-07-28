using System.Security.Claims;

namespace ResourceOrderManager.Api.Application;

public interface ICurrentUser
{
    string UserId { get; }
    bool IsAdmin { get; }
}

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;
    public string UserId => Principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? "system";
    public bool IsAdmin => Principal?.IsInRole(AppRoles.Admin) == true;
}

public static class AppRoles
{
    public const string Admin = "admin";
    public const string User = "user";
}

public sealed class DomainException(string message) : Exception(message);
public sealed class ForbiddenException(string message) : Exception(message);
