using Lorcana_001.Components;
using Lorcana_001.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.StaticFiles;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient();

// Lorcast API client: fail fast instead of the default 100s timeout.
// DataManagementService retries timed-out set requests itself.
builder.Services.AddHttpClient(DataManagementService.LorcastClientName, client =>
{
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
builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

// First run: create the admin account and give it the inventory from before there were users
var admin = await app.Services.GetRequiredService<UserStore>().EnsureAdminAsync();
if (admin != null)
{
    app.Services.GetRequiredService<InventoryProvider>().ImportSharedInventory(admin.Username);
}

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

app.MapPost("/logout", async (HttpContext context, IAntiforgery antiforgery) =>
{
    await antiforgery.ValidateRequestAsync(context);
    await context.SignOutAsync();
    return Results.LocalRedirect("/login");
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
