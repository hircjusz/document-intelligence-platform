# OCR worker (Stage 1 tasks 5 and 11; ADR 0008, ADR 0013). Build from the repository root:
#   docker build -f infrastructure/docker/worker-ocr/Dockerfile -t docintel-worker-ocr:local .
#
# The runtime image is the full (not chiseled) ASP.NET image: apt adds the command-line
# tools the text extractor calls (Tesseract with Polish and English data, and Poppler:
# pdfinfo, pdftotext, pdftoppm), and ASP.NET Core lets the worker serve its health
# endpoints for Container Apps probes. It runs as the non-root app user.
# Base images are pinned by digest; bump tag and digest together
# (docker pull <image>:<tag>, then docker inspect --format '{{index .RepoDigests 0}}').
# Ubuntu packages are pinned to their upstream versions (security updates of the
# same version still apply): 24.04 ships Tesseract 5.3, tessdata 4.1, Poppler 24.02.
ARG DOTNET_SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0-noble@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e
ARG DOTNET_RUNTIME_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0-noble@sha256:48d998547a4ababd526e52f9d11420393ca8671648025978813ec7f46feae8b4

FROM ${DOTNET_SDK_IMAGE} AS build
WORKDIR /repo
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/ src/
RUN dotnet restore src/DocumentIntelligence.Worker.Ocr/DocumentIntelligence.Worker.Ocr.csproj
RUN dotnet publish src/DocumentIntelligence.Worker.Ocr/DocumentIntelligence.Worker.Ocr.csproj \
      --configuration Release --no-restore --output /app

FROM ${DOTNET_RUNTIME_IMAGE}
RUN set -eux; \
    apt-get update; \
    apt-get install -y --no-install-recommends \
      "tesseract-ocr=5.3.*" \
      "tesseract-ocr-pol=1:4.1.*" \
      "tesseract-ocr-eng=1:4.1.*" \
      "poppler-utils=24.02.*"; \
    apt-get clean; \
    rm -rf /var/lib/apt/lists/*; \
    tesseract --list-langs | grep -qx pol; \
    tesseract --list-langs | grep -qx eng

# One OpenMP thread per Tesseract process: the container's CPU share is small and the
# worker handles one document at a time (Messaging:Consumer:MaxConcurrentCalls).
ENV OMP_THREAD_LIMIT=1
WORKDIR /app
COPY --from=build /app ./
# Non-root user provided by the .NET images.
USER $APP_UID
# Health probes only (/health/live, /health/ready; ADR 0014): ASPNETCORE_HTTP_PORTS from the
# base image. The worker app has no ingress.
EXPOSE 8080
ENTRYPOINT ["dotnet", "DocumentIntelligence.Worker.Ocr.dll"]
