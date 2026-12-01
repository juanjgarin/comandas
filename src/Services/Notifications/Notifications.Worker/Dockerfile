# Notifications worker: multi-stage build, same structure as the APIs. Build from the repository root:
#   docker build -f src/Services/Notifications/Notifications.Worker/Dockerfile -t comandas/notifications-worker .

ARG DOTNET_VERSION=10.0

# ---------- Stage 1: restore and publish with the SDK ----------
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
ARG TARGETARCH
WORKDIR /src

# Every project the worker depends on must be listed here: a new project reference means a new line.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/BuildingBlocks/Comandas.Contracts/Comandas.Contracts.csproj src/BuildingBlocks/Comandas.Contracts/
COPY src/BuildingBlocks/Comandas.ServiceDefaults/Comandas.ServiceDefaults.csproj src/BuildingBlocks/Comandas.ServiceDefaults/
COPY src/Services/Notifications/Notifications.Worker/Notifications.Worker.csproj src/Services/Notifications/Notifications.Worker/
RUN dotnet restore src/Services/Notifications/Notifications.Worker/Notifications.Worker.csproj --arch $TARGETARCH

COPY src/BuildingBlocks/ src/BuildingBlocks/
COPY src/Services/Notifications/ src/Services/Notifications/
RUN dotnet publish src/Services/Notifications/Notifications.Worker/Notifications.Worker.csproj \
    --configuration Release \
    --arch $TARGETARCH \
    --no-restore \
    --output /app/publish \
    -p:UseAppHost=false \
    -p:SatelliteResourceLanguages=en

# ---------- Stage 2: run with the ASP.NET runtime only (D8) ----------
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION}-noble-chiseled-extra AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID

# Port 8080 only answers the health probes; the work comes from RabbitMQ.
EXPOSE 8080
ENTRYPOINT ["dotnet", "Notifications.Worker.dll"]
