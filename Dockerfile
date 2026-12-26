# Builds both services. compose.yaml picks one with "target".

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# Restore first, so changing code doesn't download the packages again
COPY Lorcana_001.sln .
COPY src/Lorcana_001.csproj src/
COPY card-api/CardApi.csproj card-api/
COPY tests/Lorcana_001.Tests/Lorcana_001.Tests.csproj tests/Lorcana_001.Tests/
RUN dotnet restore Lorcana_001.sln

# A failing test stops the install
COPY . .
RUN dotnet test Lorcana_001.sln -c Release --no-restore
RUN dotnet publish src/Lorcana_001.csproj -c Release -o /out/app --no-restore
# Without this script no button or search box works
RUN test -f /out/app/wwwroot/_framework/blazor.web.js
RUN dotnet publish card-api/CardApi.csproj -c Release -o /out/card-api --no-restore

# The stand-in card API, which also creates the snapshot
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS card-api
WORKDIR /app
COPY --from=build /out/card-api .
USER $APP_UID
ENTRYPOINT ["dotnet", "CardApi.dll"]

# The web app
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS app
WORKDIR /app
COPY --from=build /out/app .
# Folders the app writes to; volumes mounted here keep this ownership
RUN mkdir -p App_Data wwwroot/data wwwroot/images wwwroot/custom-images \
    && chown -R $APP_UID App_Data wwwroot/data wwwroot/images wwwroot/custom-images
USER $APP_UID
ENTRYPOINT ["dotnet", "Lorcana_001.dll"]
