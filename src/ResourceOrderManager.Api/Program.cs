using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ResourceOrderManager.Api.Application;
using ResourceOrderManager.Api.Domain;
using ResourceOrderManager.Api.Endpoints;
using ResourceOrderManager.Api.Infrastructure;
using ResourceOrderManager.Api.Security;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration["FrontendUrl"] ?? "http://localhost:5173").AllowAnyHeader().AllowAnyMethod()));

var authority = builder.Configuration["Keycloak:Authority"] ?? "http://localhost:8080/realms/resourceflow";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.Authority = authority;
    options.MetadataAddress = builder.Configuration["Keycloak:MetadataAddress"] ?? $"{authority}/.well-known/openid-configuration";
    options.Audience = builder.Configuration["Keycloak:ApiClientId"] ?? "resourceflow-api";
    options.RequireHttpsMetadata = builder.Configuration.GetValue("Keycloak:RequireHttpsMetadata", false);
    options.TokenValidationParameters = new TokenValidationParameters { ValidIssuer = authority, NameClaimType = "preferred_username", RoleClaimType = ClaimTypes.Role, ValidateAudience = true };
    options.Events = new JwtBearerEvents
    {
        OnAuthenticationFailed = context =>
        {
            context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Authentication")
                .LogWarning(context.Exception, "Bearer token validation failed");
            return Task.CompletedTask;
        }
    };
});
builder.Services.AddTransient<IClaimsTransformation, KeycloakRoleClaimsTransformation>();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("AdminOnly", policy => policy.RequireRole(AppRoles.Admin))
    .AddPolicy("AppUser", policy => policy.RequireRole(AppRoles.Admin, AppRoles.User));

var app = builder.Build();
app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var exception = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    context.Response.StatusCode = exception switch { KeyNotFoundException => 404, ForbiddenException => 403, DomainException or BadHttpRequestException => 400, _ => 500 };
    await context.Response.WriteAsJsonAsync(new { message = exception is DomainException or ForbiddenException ? exception.Message : "An unexpected error occurred." });
}));
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment()) app.MapOpenApi();

if (builder.Configuration.GetValue("Database:ApplyMigrations", app.Environment.IsDevelopment()))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db);
}

app.MapGet("/health", () => Results.Ok(new { status = "healthy" })).AllowAnonymous();
app.MapGet("/api/me", (ClaimsPrincipal user) => new { id=user.FindFirstValue(ClaimTypes.NameIdentifier), name=user.Identity?.Name, roles=user.FindAll(ClaimTypes.Role).Select(x=>x.Value).Distinct() }).RequireAuthorization();
app.MapGet("/api/dashboard", async (AppDbContext db) => new
{
    resources = await db.Resources.CountAsync(x=>x.IsActive), lowStock = await db.Resources.CountAsync(x=>x.IsActive&&x.TrackInventory&&x.Quantity<=x.ReorderLevel),
    customers = await db.Customers.CountAsync(x=>x.IsActive), counterparties = await db.Counterparties.CountAsync(x=>x.IsActive),
    openOrders = await db.Orders.CountAsync(x=>x.Status==OrderStatus.Draft||x.Status==OrderStatus.Confirmed),
    orderValue = await db.Orders.Where(x=>x.Status!=OrderStatus.Cancelled).SumAsync(x=>(decimal?)x.Total)??0
}).RequireAuthorization();
app.MapMasterDataEndpoints();
app.MapOrderEndpoints();
app.Run();

public partial class Program { }
