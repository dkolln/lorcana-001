using Lorcana_001.Components;
using Lorcana_001.Services;
using Microsoft.AspNetCore.StaticFiles;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddSingleton<CardManagerService>();
builder.Services.AddSingleton<ManualCardService>();
builder.Services.AddSingleton<CardMergeService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddSingleton<DataManagementService>();
builder.Services.AddSingleton<LorcastImageService>();
builder.Services.AddScoped<MigrationService>();
builder.Services.AddScoped<MigrationAutomationService>();

var app = builder.Build();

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

// 3. Serve Files (now secured by the redirect above)
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = provider
});

// 4. Everything else
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
