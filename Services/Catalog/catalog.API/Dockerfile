# Build context: repository root (see docker-compose.yml catalog.api service).

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /repo

COPY ["src/Services/Catalog/catalog.API/catalog.API.csproj", "src/Services/Catalog/catalog.API/"]
COPY ["src/BuildingBlocks/BuildingBlocks/BuildingBlocks.csproj", "src/BuildingBlocks/BuildingBlocks/"]
COPY ["src/BuildingBlocks/BuildingBlocks.AI/BuildingBlocks.AI.csproj", "src/BuildingBlocks/BuildingBlocks.AI/"]
COPY ["src/BuildingBlocks/ServiceDefaults/ServiceDefaults.csproj", "src/BuildingBlocks/ServiceDefaults/"]
RUN dotnet restore "src/Services/Catalog/catalog.API/catalog.API.csproj"

COPY src ./src
WORKDIR "/repo/src/Services/Catalog/catalog.API"
RUN dotnet build "./catalog.API.csproj" -c $BUILD_CONFIGURATION -o /app/build --no-restore

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./catalog.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "catalog.API.dll"]
