ARG DOTNET_SDK_VERSION=arg_not_given

#####################################
# Node.js image for frontend build tooling
FROM node:26-bookworm-slim AS node
    
#####################################
# Build image
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_SDK_VERSION} AS publish
ARG RESOURCE_REAPER_SESSION_ID="00000000-0000-0000-0000-000000000000"
LABEL "org.testcontainers.resource-reaper-session"=$RESOURCE_REAPER_SESSION_ID

# Install current Node.js/npm from the official Node image into the build image
COPY --from=node /usr/local /usr/local
RUN node --version && npm --version

# Copy all project files first for restoring packages
WORKDIR /src
COPY "global.json" "global.json"
COPY "Directory.Build.props" "Directory.Build.props"
COPY "src/RolandK.TimeTrack.Service/RolandK.TimeTrack.Service.csproj" "RolandK.TimeTrack.Service/RolandK.TimeTrack.Service.csproj"
COPY "src/RolandK.TimeTrack.Application/RolandK.TimeTrack.Application.csproj" "RolandK.TimeTrack.Application/RolandK.TimeTrack.Application.csproj"
COPY "src/RolandK.TimeTrack.ExportAdapter/RolandK.TimeTrack.ExportAdapter.csproj" "RolandK.TimeTrack.ExportAdapter/RolandK.TimeTrack.ExportAdapter.csproj"
COPY "src/RolandK.TimeTrack.FileBasedTimeTrackingRepositoryAdapter/RolandK.TimeTrack.FileBasedTimeTrackingRepositoryAdapter.csproj" "RolandK.TimeTrack.FileBasedTimeTrackingRepositoryAdapter/RolandK.TimeTrack.FileBasedTimeTrackingRepositoryAdapter.csproj"
COPY "src/RolandK.TimeTrack.StaticTopicRepositoryAdapter/RolandK.TimeTrack.StaticTopicRepositoryAdapter.csproj" "RolandK.TimeTrack.StaticTopicRepositoryAdapter/RolandK.TimeTrack.StaticTopicRepositoryAdapter.csproj"
COPY "src/RolandK.TimeTrack.Service/ClientApp/package.json" "RolandK.TimeTrack.Service/ClientApp/package.json"
COPY "src/RolandK.TimeTrack.Service/ClientApp/package-lock.json" "RolandK.TimeTrack.Service/ClientApp/package-lock.json"

# Restore all projects (backend and frontend)
RUN dotnet restore "RolandK.TimeTrack.Service/RolandK.TimeTrack.Service.csproj"
RUN npm ci --prefix "RolandK.TimeTrack.Service/ClientApp"

# Generate an SBOM for the runtime npm dependencies of the frontend (we need the source for that part)
RUN mkdir -p /app/sbom
RUN npm sbom --prefix "RolandK.TimeTrack.Service/ClientApp" --omit dev --sbom-format spdx --sbom-type application > /app/sbom/clientapp.spdx.json

# Copy all code and publish the application to /app/publish
COPY src .
RUN dotnet publish "RolandK.TimeTrack.Service/RolandK.TimeTrack.Service.csproj" -c Release -o /app/publish /p:UseAppHost=false  --no-restore

# Remove files, which we don't need in the runtime image
RUN rm /app/publish/appsettings.Development.json

#####################################
# Runtime image
## Configure OS
FROM mcr.microsoft.com/dotnet/aspnet:10.0.13-noble-chiseled-extra AS final
EXPOSE 80

## Copy application and define entrypoint
WORKDIR /app
USER app
COPY --from=publish /app/publish .
COPY --from=publish /app/sbom ./sbom
ENTRYPOINT ["dotnet", "RolandK.TimeTrack.Service.dll"]