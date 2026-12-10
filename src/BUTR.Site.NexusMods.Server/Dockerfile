# syntax=docker/dockerfile:1
# Build context: the repository root (see /.dockerignore). Base images are pinned by tag and digest; Renovate bumps both.

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0.100-resolute@sha256:df45bb838cf806ad4436aac1bf2246187824dd6b87c7c6d08b35238a33a57112 AS build
ARG TARGETARCH
WORKDIR /build

# Restore inputs only, so the package layer is reused until a project file or package version changes.
COPY ["build/", "build/"]
COPY ["src/Directory.Build.props", "src/Directory.Build.targets", "src/Directory.Packages.props", "src/nuget.config", "src/"]
COPY ["src/BUTR.Site.NexusMods.Application/BUTR.Site.NexusMods.Application.csproj", "src/BUTR.Site.NexusMods.Application/"]
COPY ["src/BUTR.Site.NexusMods.Authentication/BUTR.Site.NexusMods.Authentication.csproj", "src/BUTR.Site.NexusMods.Authentication/"]
COPY ["src/BUTR.Site.NexusMods.DependencyInjection/BUTR.Site.NexusMods.DependencyInjection.csproj", "src/BUTR.Site.NexusMods.DependencyInjection/"]
COPY ["src/BUTR.Site.NexusMods.DependencyInjection.Analyzer/BUTR.Site.NexusMods.DependencyInjection.Analyzer.csproj", "src/BUTR.Site.NexusMods.DependencyInjection.Analyzer/"]
COPY ["src/BUTR.Site.NexusMods.Domain/BUTR.Site.NexusMods.Domain.csproj", "src/BUTR.Site.NexusMods.Domain/"]
COPY ["src/BUTR.Site.NexusMods.Domain.Primitives/BUTR.Site.NexusMods.Domain.Primitives.csproj", "src/BUTR.Site.NexusMods.Domain.Primitives/"]
COPY ["src/BUTR.Site.NexusMods.Domain.SourceGenerator/BUTR.Site.NexusMods.Domain.SourceGenerator.csproj", "src/BUTR.Site.NexusMods.Domain.SourceGenerator/"]
COPY ["src/BUTR.Site.NexusMods.Parsing/BUTR.Site.NexusMods.Parsing.csproj", "src/BUTR.Site.NexusMods.Parsing/"]
COPY ["src/BUTR.Site.NexusMods.Querying/BUTR.Site.NexusMods.Querying.csproj", "src/BUTR.Site.NexusMods.Querying/"]
COPY ["src/BUTR.Site.NexusMods.Server/BUTR.Site.NexusMods.Server.csproj", "src/BUTR.Site.NexusMods.Server/"]
COPY ["src/BUTR.Site.NexusMods.Server.CrashReport.v13/BUTR.Site.NexusMods.Server.CrashReport.v13.csproj", "src/BUTR.Site.NexusMods.Server.CrashReport.v13/"]
COPY ["src/BUTR.Site.NexusMods.Server.CrashReport.v14/BUTR.Site.NexusMods.Server.CrashReport.v14.csproj", "src/BUTR.Site.NexusMods.Server.CrashReport.v14/"]
COPY ["src/BUTR.Site.NexusMods.Server.Persistence/BUTR.Site.NexusMods.Server.Persistence.csproj", "src/BUTR.Site.NexusMods.Server.Persistence/"]
COPY ["src/BUTR.Site.NexusMods.Server.Persistence.SourceGenerator/BUTR.Site.NexusMods.Server.Persistence.SourceGenerator.csproj", "src/BUTR.Site.NexusMods.Server.Persistence.SourceGenerator/"]
COPY ["src/BUTR.Site.NexusMods.Server.SourceGenerator/BUTR.Site.NexusMods.Server.SourceGenerator.csproj", "src/BUTR.Site.NexusMods.Server.SourceGenerator/"]
# ReadyToRun only in the image (dev builds and tests stay JIT); restore needs it too, to fetch the Crossgen2 pack.
RUN dotnet restore "src/BUTR.Site.NexusMods.Server/BUTR.Site.NexusMods.Server.csproj" -a "$TARGETARCH" -p:PublishReadyToRun=true

COPY ["src/", "src/"]

# No .git in the context: GitVersion.MsBuild is off and the version comes from the workflow's GitVersion step.
# chmod: files from a Windows checkout arrive world-writable and executable.
ARG VERSION=0.0.0-local
ARG REVISION=
RUN dotnet publish "src/BUTR.Site.NexusMods.Server/BUTR.Site.NexusMods.Server.csproj" \
        --no-restore -c Release -a "$TARGETARCH" --self-contained false -o /app \
        -p:PublishReadyToRun=true \
        -p:DisableGitVersionTask=true \
        -p:Version="$VERSION" \
        -p:SourceRevisionId="$REVISION" \
        -p:OpenApiGenerateDocumentsOnBuild=false \
        -p:UseAppHost=false \
    && find /app -type d -exec chmod 0755 {} + \
    && find /app -type f -exec chmod 0644 {} + \
    && mkdir -p /state


# Ubuntu chiseled: no shell or package manager, non-root user 'app' (UID 1654), invariant globalization, port 8080.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.15-noble-chiseled@sha256:9ff147edbb811d8943cef69d05ede5b54f1420e90e3485e2a09150b7ebc0a832 AS final
ARG VERSION=0.0.0-local
ARG REVISION=
LABEL org.opencontainers.image.title="BUTR.Site.NexusMods.Server" \
      org.opencontainers.image.description="Backend API of the BUTR Nexus Mods site" \
      org.opencontainers.image.source="https://github.com/BUTR/BUTR.Site.NexusMods" \
      org.opencontainers.image.url="https://github.com/BUTR/BUTR.Site.NexusMods" \
      org.opencontainers.image.licenses="MIT" \
      org.opencontainers.image.vendor="BUTR" \
      org.opencontainers.image.version="$VERSION" \
      org.opencontainers.image.revision="$REVISION" \
      org.opencontainers.image.base.name="mcr.microsoft.com/dotnet/aspnet:10.0.15-noble-chiseled"

WORKDIR /app
# Owned by root, so the app user cannot modify its own binaries even without --read-only.
COPY --from=build /app .
# Mount point for optional state (Steam refresh token); a new named volume inherits the app user's ownership.
COPY --from=build --chown=$APP_UID:$APP_UID /state /var/lib/butr

USER $APP_UID
EXPOSE 8080/tcp
ENTRYPOINT ["dotnet", "BUTR.Site.NexusMods.Server.dll"]
