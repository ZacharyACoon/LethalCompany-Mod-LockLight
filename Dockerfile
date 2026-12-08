
# Build with the export target:
#   docker build --target bepinex-mod --output type=local,dest=build\bepinex .
# No game files are needed: game, Unity and BepInEx assemblies come from NuGet.

FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:65f3c7c6a25a239ab3e6719f2896147e7b68242ff2d8818dd70498bde6ef8bea AS build
WORKDIR /app
# The whole folder, .git included, so the version can come from git tags.
COPY . ./
RUN command -v git >/dev/null || (apt-get update && apt-get install -y --no-install-recommends git)
# true/false from the docker-build scripts (git status on the host); empty = check git status here.
ARG GIT_DIRTY=
# BepInEx mod -> out/mod_zacharyacoon_lock-light_v*.dll
RUN dotnet publish LockLight.csproj -o out -p:GitDirty=$GIT_DIRTY

# Export stage: only the built files, so `docker build --output` writes just those.
FROM scratch AS bepinex-mod
COPY --from=build /app/out/mod_zacharyacoon_lock-light_*.dll /
