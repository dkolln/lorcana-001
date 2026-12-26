// A stand-in for the Lorcast API, served from a downloaded snapshot.
//   dotnet CardApi.dll              serve the snapshot
//   dotnet CardApi.dll download     create the snapshot (needs the internet)
//   dotnet CardApi.dll download --refresh

using CardApi;

var builder = WebApplication.CreateBuilder(args);
var snapshot = new Snapshot(builder.Configuration["SnapshotDirectory"] ?? "/snapshot");

if (args.Contains("download"))
{
    using var loggers = LoggerFactory.Create(logging => logging.AddSimpleConsole(o => o.SingleLine = true));
    using var http = new HttpClient
    {
        BaseAddress = new Uri("https://api.lorcast.com"),
        Timeout = TimeSpan.FromSeconds(60),
    };
    http.DefaultRequestHeaders.UserAgent.ParseAdd("card-snapshot/1.0");

    var downloader = new SnapshotDownloader(http, snapshot, loggers.CreateLogger<SnapshotDownloader>());
    return await downloader.RunAsync(refresh: args.Contains("--refresh")) ? 0 : 1;
}

var app = builder.Build();

if (!snapshot.IsComplete)
{
    app.Logger.LogError("There is no complete card snapshot yet. Run the download command first.");
}

app.MapGet("/v0/sets", () => snapshot.IsComplete
    ? Results.Text(File.ReadAllText(snapshot.SetListPath), "application/json")
    : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

app.MapGet("/v0/sets/{idOrCode}/cards", async (string idOrCode, HttpRequest request) =>
{
    var json = await snapshot.ReadSetAsync(idOrCode, $"{request.Scheme}://{request.Host}");
    return json == null ? Results.NotFound() : Results.Text(json, "application/json");
});

app.MapGet("/images/{cardId}.avif", (string cardId) =>
    Snapshot.IsSafeId(cardId) && File.Exists(snapshot.ImagePath(cardId))
        ? Results.File(Path.GetFullPath(snapshot.ImagePath(cardId)), "image/avif")
        : Results.NotFound());

app.Run();
return 0;
