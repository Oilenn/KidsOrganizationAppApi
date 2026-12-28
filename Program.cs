using System.Net;
using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using KidsOrganizationApp;
using KidsOrganizationApp.Configuration;
using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Repository;
using KidsOrganizationApp.Repository.Interface;
using KidsOrganizationApp.Service;
using KidsOrganizationApp.Service.Mapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

if (builder.Configuration["DataProtection:Directory"] is { Length: > 0 } keyDirectory)
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    options.AllowInputFormatterExceptionMessages = false;
});
builder.Services.AddSwaggerGen(options =>
{
    options.DescribeAllParametersInCamelCase();
    options.MapType<DateOnly>(() => new OpenApiSchema { Type = "string", Format = "date" });
    options.AddSecurityDefinition(SessionHandler.SchemeName, new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        Description = "Токен из POST /api/auth/login"
    });
    options.OperationFilter<ApiOperationFilter>();
    options.SchemaFilter<AccountSchemaFilter>();
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddAuthentication(SessionHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, SessionHandler>(SessionHandler.SchemeName, _ => { });
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
        .RequireRole(Roles.Admin, Roles.Editor, Roles.Viewer).Build();
});
builder.Services.Configure<PasswordHasherOptions>(options => options.IterationCount = 220_000);
builder.Services.AddScoped<IPasswordHasher<UserAccount>, PasswordHasher<UserAccount>>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1) }));
    options.OnRejected = async (rejection, token) =>
    {
        await Results.Problem(statusCode: 429, title: "Слишком много попыток. Повторите через минуту.")
            .ExecuteAsync(rejection.HttpContext);
    };
});

var connection = new SqliteConnectionStringBuilder(
    builder.Configuration.GetConnectionString("Default") ?? "Data Source=kids_org.db")
{
    ForeignKeys = true
};
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection.ToString()));

builder.Services.AddScoped<IChildRepository, ChildRepository>();
builder.Services.AddScoped<IParentRepository, ParentRepository>();
builder.Services.AddScoped<IEventRepository, EventRepository>();

builder.Services.AddScoped<IParentService, ParentService>();
builder.Services.AddScoped<IChildService, ChildService>();
builder.Services.AddScoped<DocumentService>();
builder.Services.AddScoped<IEventService, EventService>();
builder.Services.AddScoped<FamilyService>();
builder.Services.AddScoped<ExportService>();

builder.Services.AddScoped<ChildMapper>();
builder.Services.AddScoped<EventMapper>();
builder.Services.AddScoped<ParentMapper>();

var app = builder.Build();
await app.InitializeAsync();

app.UseRouting();
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        return Task.CompletedTask;
    });

    var address = context.Connection.RemoteIpAddress;
    if (!context.Request.IsHttps && !(app.Environment.IsDevelopment() && address != null && IPAddress.IsLoopback(address)))
    {
        await Results.Problem(statusCode: 400, title: "Требуется HTTPS.").ExecuteAsync(context);
        return;
    }

    var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
    var resourceId = context.Request.RouteValues["id"] ?? context.Request.RouteValues["childId"];
    var parentId = context.Request.RouteValues["parentId"];
    await next();
    if (route != null)
    {
        app.Logger.LogInformation("API {Method} {Route} {ResourceId} {ParentId} {Status} User {AccountId} Trace {TraceId}",
            context.Request.Method, route, resourceId, parentId, context.Response.StatusCode,
            context.User.FindFirstValue(ClaimTypes.NameIdentifier), context.TraceIdentifier);
    }
});
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
    app.UseSwagger(options => options.RouteTemplate = "openapi/{documentName}.json");

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
