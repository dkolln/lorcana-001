using Lorcana_001.Components;
using Lorcana_001.Models;
using Lorcana_001.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.StaticFiles;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient();

// Where card data comes from. Docker points this at the stand-in API.
var cardApiUrl = builder.Configuration["CardApi:BaseUrl"] ?? "https://api.lorcast.com";

// Card API client: fail fast instead of the default 100s timeout.
// DataManagementService retries timed-out requests itself.
builder.Services.AddHttpClient(DataManagementService.LorcastClientName, client =>
{
    client.BaseAddress = new Uri(cardApiUrl);
    client.Timeout = TimeSpan.FromSeconds(20);
});

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddSingleton<CardManagerService>();
builder.Services.AddSingleton<ManualCardService>();
builder.Services.AddSingleton<InventoryProvider>();
builder.Services.AddSingleton<UserStore>();
builder.Services.AddSingleton<TodoService>();
builder.Services.AddSingleton<DataManagementService>();
builder.Services.AddScoped<GameService>();
builder.Services.AddSingleton<CardImageService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/denied";
        options.Events.OnValidatePrincipal = UserSession.ValidateAsync;
    });
builder.Services.AddAuthorization();
// Keep the sign-in cookie keys with the accounts, so restarting a container keeps people signed in
builder.Services.AddDataProtection().PersistKeysToFileSystem(
    new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")));
builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

// First run: create the accounts and hand out inventories
var seedUsers = app.Configuration.GetSection("SeedUsers").Get<List<SeedUser>>();
var admin = await app.Services.GetRequiredService<UserStore>().EnsureAdminAsync(seedUsers);
if (admin != null)
{
    app.Services.GetRequiredService<InventoryProvider>().ImportSharedInventory(admin.Username);
}
app.Services.GetRequiredService<InventoryProvider>().ImportStartingInventories();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

// 1. Force Security First
app.UseHttpsRedirection();

// 2. Set up AVIF Support
var provider = new FileExtensionContentTypeProvider();
provider.Mappings[".avif"] = "image/avif";

// The data folder sits in the web root, but no browser needs to download it
app.Use((context, next) =>
{
    if (!context.Request.Path.StartsWithSegments("/data")) return next(context);

    context.Response.StatusCode = StatusCodes.Status404NotFound;
    return Task.CompletedTask;
});

// 3. Serve Files (now secured by the redirect above)
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = provider
});

// 4. Everything else
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// Card images are fetched the first time a page shows them, then served from disk
app.MapGet("/images/cards/{id}.avif", async (string id, CardManagerService cards, CardImageService images) =>
{
    var all = cards.AllCards.Count > 0 ? cards.AllCards : await cards.LoadLocalAsync();
    var card = all.FirstOrDefault(c => c.Id == id);
    var path = card == null ? null : await images.EnsureDownloadedAsync(card);

    return path == null ? Results.NotFound() : TypedResults.PhysicalFile(path, "image/avif");
}).RequireAuthorization();

app.MapPost("/logout", async (HttpContext context, IAntiforgery antiforgery) =>
{
    await antiforgery.ValidateRequestAsync(context);
    await context.SignOutAsync();
    return Results.LocalRedirect("/login");
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
