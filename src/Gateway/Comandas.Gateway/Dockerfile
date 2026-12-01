# Gateway (YARP): multi-stage build, same structure as the services. Build from the repository root:
#   docker build -f src/Gateway/Comandas.Gateway/Dockerfile -t comandas/gateway .
# The gateway references only the hosting plumbing (Comandas.ServiceDefaults), no service code.

ARG DOTNET_VERSION=10.0

# ---------- Stage 1: restore and publish with the SDK ----------
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
ARG TARGETARCH
WORKDIR /src

COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/BuildingBlocks/Comandas.ServiceDefaults/Comandas.ServiceDefaults.csproj src/BuildingBlocks/Comandas.ServiceDefaults/
COPY src/Gateway/Comandas.Gateway/Comandas.Gateway.csproj src/Gateway/Comandas.Gateway/
RUN dotnet restore src/Gateway/Comandas.Gateway/Comandas.Gateway.csproj --arch $TARGETARCH

COPY src/BuildingBlocks/Comandas.ServiceDefaults/ src/BuildingBlocks/Comandas.ServiceDefaults/
COPY src/Gateway/ src/Gateway/
RUN dotnet publish src/Gateway/Comandas.Gateway/Comandas.Gateway.csproj \
    --configuration Release \
    --arch $TARGETARCH \
    --no-restore \
    --output /app/publish \
    -p:UseAppHost=false \
    -p:SatelliteResourceLanguages=en

# ---------- Stage 2: run with the ASP.NET runtime only ----------
# Decision D8 as for the services. The gateway needs neither ICU nor tzdata, but using the same base image as the
# services means one image layer shared on disk instead of two.
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION}-noble-chiseled-extra AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID

# The service addresses come from environment variables (ReverseProxy__Clusters__...), set by compose.
EXPOSE 8080
ENTRYPOINT ["dotnet", "Comandas.Gateway.dll"]
