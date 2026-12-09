# syntax=docker/dockerfile:1
# Build context: the repository root (see /.dockerignore). Base images are pinned by tag and digest; Renovate bumps both.
# Keep the SDK version equal to src/BUTR.Site.NexusMods.Server/Dockerfile; this image uses its -aot variant.

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0.100-resolute-aot@sha256:3ef61181bedfffc5bbf47d015df0c754b58192d4e893fdda311172f596236d14 AS build
ARG BUILDARCH
ARG TARGETARCH
WORKDIR /build

# Native AOT links against the target's C runtime and zlib; a cross build installs them, and clang, for the target.
# With -security: the target's libc6 must match the version installed for the build architecture.
RUN if [ "$TARGETARCH" != "$BUILDARCH" ]; then \
        if [ "$TARGETARCH" = "arm64" ]; then MIRROR=http://ports.ubuntu.com/ubuntu-ports/; GNU=aarch64-linux-gnu; \
        else MIRROR=http://archive.ubuntu.com/ubuntu/; GNU=x86-64-linux-gnu; fi; \
        printf 'Types: deb\nURIs: %s\nSuites: resolute resolute-updates resolute-security\nComponents: main restricted\nSigned-By: /usr/share/keyrings/ubuntu-archive-keyring.gpg\nArchitectures: %s\n' "$MIRROR" "$TARGETARCH" > "/etc/apt/sources.list.d/$TARGETARCH.sources" \
        && sed -i "/Signed-By/ a Architectures: $BUILDARCH" /etc/apt/sources.list.d/ubuntu.sources \
        && dpkg --add-architecture "$TARGETARCH" \
        && apt-get update \
        && apt-get install -y --no-install-recommends clang llvm "gcc-$GNU" "zlib1g-dev:$TARGETARCH" \
        && rm -rf /var/lib/apt/lists/*; \
    fi

# Restore inputs only, so the package layer is reused until a project file or package version changes.
COPY ["build/", "build/"]
COPY ["src/Directory.Build.props", "src/Directory.Build.targets", "src/Directory.Packages.props", "src/nuget.config", "src/"]
COPY ["src/BUTR.Site.NexusMods.Domain.Primitives/BUTR.Site.NexusMods.Domain.Primitives.csproj", "src/BUTR.Site.NexusMods.Domain.Primitives/"]
COPY ["src/BUTR.Site.NexusMods.Parsing/BUTR.Site.NexusMods.Parsing.csproj", "src/BUTR.Site.NexusMods.Parsing/"]
COPY ["src/BUTR.Site.NexusMods.Parsing.Service/BUTR.Site.NexusMods.Parsing.Service.csproj", "src/BUTR.Site.NexusMods.Parsing.Service/"]
COPY ["src/BUTR.Site.NexusMods.Server.CrashReport.v13/BUTR.Site.NexusMods.Server.CrashReport.v13.csproj", "src/BUTR.Site.NexusMods.Server.CrashReport.v13/"]
COPY ["src/BUTR.Site.NexusMods.Server.CrashReport.v14/BUTR.Site.NexusMods.Server.CrashReport.v14.csproj", "src/BUTR.Site.NexusMods.Server.CrashReport.v14/"]
# Native AOT only in the image (dev builds and tests stay JIT); restore needs it too, to fetch the ILCompiler packs.
RUN dotnet restore "src/BUTR.Site.NexusMods.Parsing.Service/BUTR.Site.NexusMods.Parsing.Service.csproj" -r "linux-$TARGETARCH" -p:PublishAot=true

# Only the worker's project closure, so server-only changes do not invalidate this image's build.
COPY ["src/BUTR.Site.NexusMods.Domain.Primitives/", "src/BUTR.Site.NexusMods.Domain.Primitives/"]
COPY ["src/BUTR.Site.NexusMods.Parsing/", "src/BUTR.Site.NexusMods.Parsing/"]
COPY ["src/BUTR.Site.NexusMods.Parsing.Service/", "src/BUTR.Site.NexusMods.Parsing.Service/"]
# The crash report parsers: each project merges its own BUTR.CrashReport version (ILRepack runs during this build).
COPY ["src/BUTR.Site.NexusMods.Server.CrashReport.v13/", "src/BUTR.Site.NexusMods.Server.CrashReport.v13/"]
COPY ["src/BUTR.Site.NexusMods.Server.CrashReport.v14/", "src/BUTR.Site.NexusMods.Server.CrashReport.v14/"]

# No .git in the context: GitVersion.MsBuild is off and the version comes from the workflow's GitVersion step.
# chmod: files from a Windows checkout arrive world-writable and executable.
ARG VERSION=0.0.0-local
ARG REVISION=
RUN dotnet publish "src/BUTR.Site.NexusMods.Parsing.Service/BUTR.Site.NexusMods.Parsing.Service.csproj" \
        --no-restore -c Release -r "linux-$TARGETARCH" -o /app \
        -p:PublishAot=true \
        -p:DisableGitVersionTask=true \
        -p:Version="$VERSION" \
        -p:SourceRevisionId="$REVISION" \
    && rm -f /app/*.dbg /app/*.pdb \
    && find /app -type d -exec chmod 0755 {} + \
    && find /app -type f -exec chmod 0644 {} + \
    && chmod 0755 /app/BUTR.Site.NexusMods.Parsing.Service


# Ubuntu chiseled runtime-deps, the same release as the build (a native binary needs the glibc it was linked against or
# newer): no shell, package manager or .NET runtime, non-root user 'app' (UID 1654), invariant globalization, port 8080.
FROM mcr.microsoft.com/dotnet/runtime-deps:10.0.15-resolute-chiseled@sha256:c69144033bbe95335d13951f68672bf8f5bd40e89953e236311a3db4d4cccf57 AS final
ARG VERSION=0.0.0-local
ARG REVISION=
LABEL org.opencontainers.image.title="BUTR.Site.NexusMods.Parsing.Service" \
      org.opencontainers.image.description="Downloads and parses untrusted mod files and crash reports for the BUTR Nexus Mods site backend" \
      org.opencontainers.image.source="https://github.com/BUTR/BUTR.Site.NexusMods" \
      org.opencontainers.image.url="https://github.com/BUTR/BUTR.Site.NexusMods" \
      org.opencontainers.image.licenses="MIT" \
      org.opencontainers.image.vendor="BUTR" \
      org.opencontainers.image.version="$VERSION" \
      org.opencontainers.image.revision="$REVISION" \
      org.opencontainers.image.base.name="mcr.microsoft.com/dotnet/runtime-deps:10.0.15-resolute-chiseled"

WORKDIR /app
# Owned by root, so the app user cannot modify its own binaries even without --read-only.
COPY --from=build /app .

USER $APP_UID
EXPOSE 8080/tcp
ENTRYPOINT ["/app/BUTR.Site.NexusMods.Parsing.Service"]
