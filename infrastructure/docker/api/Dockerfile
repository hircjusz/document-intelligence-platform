# Public REST API (Stage 1 task 11). Build from the repository root:
#   docker build -f infrastructure/docker/api/Dockerfile -t docintel-api:local .
#
# The runtime image is the chiseled ASP.NET image (no shell, no package manager,
# non-root user 1654 by default) in its "extra" flavour, which adds ICU and tzdata:
# Microsoft.Data.SqlClient refuses globalization-invariant mode. Kestrel listens on
# port 8080 (ASPNETCORE_HTTP_PORTS from the base image).
# Base images are pinned by digest; bump tag and digest together
# (docker pull <image>:<tag>, then docker inspect --format '{{index .RepoDigests 0}}').
ARG DOTNET_SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0-noble@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e
ARG DOTNET_RUNTIME_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra@sha256:d423e62cc92855b5bfcd0ddde7d03d11731d5e689ec82f7e93a1756302a400a8

FROM ${DOTNET_SDK_IMAGE} AS build
WORKDIR /repo
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/ src/
RUN dotnet restore src/DocumentIntelligence.Api/DocumentIntelligence.Api.csproj
RUN dotnet publish src/DocumentIntelligence.Api/DocumentIntelligence.Api.csproj \
      --configuration Release --no-restore --output /app

FROM ${DOTNET_RUNTIME_IMAGE}
WORKDIR /app
COPY --from=build /app ./
# The base image already runs as the non-root app user; state it so a base image
# change cannot silently switch to root.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "DocumentIntelligence.Api.dll"]
