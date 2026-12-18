# EF Core migrations bundle (Stage 1 task 11): a one-off container that applies the
# migrations in src/DocumentIntelligence.Infrastructure/Persistence/Migrations and exits.
# Build from the repository root:
#   docker build -f infrastructure/docker/migrations/Dockerfile -t docintel-migrations:local .
# Run with the target database in ConnectionStrings__DocumentIntelligence (read by
# DesignTimeDbContextFactory) or pass --connection "<connection string>".
# The compose profile "app" runs it before the API and the worker start.
#
# Base images are pinned by digest; bump tag and digest together
# (docker pull <image>:<tag>, then docker inspect --format '{{index .RepoDigests 0}}').
# The runtime is the chiseled "extra" image (ICU for Microsoft.Data.SqlClient), non-root.
ARG DOTNET_SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0-noble@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e
ARG DOTNET_RUNTIME_IMAGE=mcr.microsoft.com/dotnet/runtime:10.0-noble-chiseled-extra@sha256:9f6e8a4538c9480e1b8c5708ca42ab7396bfee0f7cbe4b823573b6280998a817

FROM ${DOTNET_SDK_IMAGE} AS build
WORKDIR /repo
# dotnet-ef at the version pinned in dotnet-tools.json.
COPY dotnet-tools.json global.json Directory.Build.props Directory.Packages.props .editorconfig ./
RUN dotnet tool restore
COPY src/ src/
RUN dotnet restore src/DocumentIntelligence.Infrastructure/DocumentIntelligence.Infrastructure.csproj
RUN dotnet ef migrations bundle --project src/DocumentIntelligence.Infrastructure \
      --configuration Release --output /out/efbundle

FROM ${DOTNET_RUNTIME_IMAGE}
WORKDIR /app
COPY --from=build /out/efbundle ./
USER $APP_UID
ENTRYPOINT ["/app/efbundle"]
