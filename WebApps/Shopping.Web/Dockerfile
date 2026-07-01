# Build context: src/

FROM node:22-alpine AS tailwind
WORKDIR /web
COPY WebApps/Shopping.Web/package.json WebApps/Shopping.Web/package-lock.json* ./
RUN npm install
COPY WebApps/Shopping.Web/tailwind.config.js WebApps/Shopping.Web/postcss.config.js ./
COPY WebApps/Shopping.Web/Tailwind ./Tailwind
COPY WebApps/Shopping.Web/wwwroot ./wwwroot
RUN npm run build:css

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["WebApps/Shopping.Web/Shopping.Web.csproj", "WebApps/Shopping.Web/"]
COPY ["BuildingBlocks/ServiceDefaults/ServiceDefaults.csproj", "BuildingBlocks/ServiceDefaults/"]
RUN dotnet restore "./WebApps/Shopping.Web/Shopping.Web.csproj"

COPY . .
COPY --from=tailwind /web/wwwroot/css/app.css ./WebApps/Shopping.Web/wwwroot/css/app.css
WORKDIR "/src/WebApps/Shopping.Web"
RUN dotnet build "./Shopping.Web.csproj" -c $BUILD_CONFIGURATION -o /app/build --no-restore

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Shopping.Web.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Shopping.Web.dll"]
