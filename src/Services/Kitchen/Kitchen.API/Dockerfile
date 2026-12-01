# Kitchen.API: multi-stage build (same structure as Orders.API). Build from the repository root:
#   docker build -f src/Services/Kitchen/Kitchen.API/Dockerfile -t comandas/kitchen-api .
#
# Stage 1 (build) has the .NET SDK; stage 2 (final) has only the ASP.NET runtime and the published app.
# The SDK, the source code and the build tools never reach the image that runs.

ARG DOTNET_VERSION=10.0

# ---------- Stage 1: restore, build and publish with the SDK ----------
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
# Filled in by BuildKit with the platform being built (amd64, arm64): the app is restored and published for
# that Linux architecture only, so native libraries for Windows/macOS (~27 MB) are left out.
ARG TARGETARCH
WORKDIR /src

# 1a. Only what affects package restore. Docker caches this layer: while no project file or package version
#     changes, editing code does not download the NuGet packages again.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
#     (Every project the API depends on must be listed here: a new project reference means a new line.)
COPY src/BuildingBlocks/Comandas.SharedKernel/Comandas.SharedKernel.csproj src/BuildingBlocks/Comandas.SharedKernel/
COPY src/BuildingBlocks/Comandas.Contracts/Comandas.Contracts.csproj       src/BuildingBlocks/Comandas.Contracts/
COPY src/BuildingBlocks/Comandas.ServiceDefaults/Comandas.ServiceDefaults.csproj src/BuildingBlocks/Comandas.ServiceDefaults/
COPY src/BuildingBlocks/Comandas.ServiceDefaults.SqlServer/Comandas.ServiceDefaults.SqlServer.csproj src/BuildingBlocks/Comandas.ServiceDefaults.SqlServer/
COPY src/Services/Kitchen/Kitchen.Domain/Kitchen.Domain.csproj                       src/Services/Kitchen/Kitchen.Domain/
COPY src/Services/Kitchen/Kitchen.Application/Kitchen.Application.csproj             src/Services/Kitchen/Kitchen.Application/
COPY src/Services/Kitchen/Kitchen.Infrastructure/Kitchen.Infrastructure.csproj       src/Services/Kitchen/Kitchen.Infrastructure/
COPY src/Services/Kitchen/Kitchen.API/Kitchen.API.csproj                             src/Services/Kitchen/Kitchen.API/
RUN dotnet restore src/Services/Kitchen/Kitchen.API/Kitchen.API.csproj --arch $TARGETARCH

# 1b. The code, then publish (Release, framework-dependent: the runtime comes from the final image).
#     SatelliteResourceLanguages=en drops the translated messages of the libraries (13 languages).
COPY src/ src/
RUN dotnet publish src/Services/Kitchen/Kitchen.API/Kitchen.API.csproj \
    --configuration Release \
    --arch $TARGETARCH \
    --no-restore \
    --output /app/publish \
    -p:UseAppHost=false \
    -p:SatelliteResourceLanguages=en

# ---------- Stage 2: run with the ASP.NET runtime only ----------
# Decision D8: Ubuntu "chiseled" image: no shell, no package manager, non-root by default.
# The "-extra" variant adds ICU (needed by SqlClient) and tzdata.
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION}-noble-chiseled-extra AS final
WORKDIR /app
COPY --from=build /app/publish .

# Explicit, although chiseled images already default to it: never run as root.
USER $APP_UID

# ASP.NET Core in these images listens on 8080 (ASPNETCORE_HTTP_PORTS). No secrets here: the connection string
# and every other setting come from environment variables at run time.
EXPOSE 8080
ENTRYPOINT ["dotnet", "Kitchen.API.dll"]
