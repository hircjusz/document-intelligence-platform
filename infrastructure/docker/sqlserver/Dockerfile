# SQL Server 2025 for local development, with Full-Text Search (ADR 0003).
# The stock image has no Full-Text Search, so this adds mssql-server-fts.
# This follows Microsoft's sample (github.com/microsoft/mssql-docker,
# linux/preview/examples/mssql-polybase-fts-tools). mssql-server-fts depends on
# the mssql-server package, so apt installs both: both are pinned to the
# engine build of the base image, otherwise apt would pull the newest engine
# and FTS could run against a different build than the image ships.
# When bumping the base image tag, read its build from SELECT @@VERSION
# (for example 17.0.5065.9) and set MSSQL_PACKAGE_VERSION to the package of
# that build, listed at
# https://packages.microsoft.com/ubuntu/24.04/mssql-server-2025/pool/main/m/mssql-server-fts/
ARG MSSQL_IMAGE=mcr.microsoft.com/mssql/server:2025-CU11-ubuntu-24.04
FROM ${MSSQL_IMAGE}

ARG MSSQL_PACKAGE_VERSION=17.0.5065.9-3

USER root
# The base image already trusts the Microsoft package signing key
# (/usr/share/keyrings/microsoft-prod.gpg); only the SQL Server 2025 feed is added.
RUN set -eux; \
    echo "deb [arch=amd64 signed-by=/usr/share/keyrings/microsoft-prod.gpg] https://packages.microsoft.com/ubuntu/24.04/mssql-server-2025 noble main" \
      > /etc/apt/sources.list.d/mssql-server-2025.list; \
    apt-get update; \
    apt-get install -y --no-install-recommends \
      "mssql-server=${MSSQL_PACKAGE_VERSION}" \
      "mssql-server-fts=${MSSQL_PACKAGE_VERSION}"; \
    apt-get clean; \
    rm -rf /var/lib/apt/lists/*

USER mssql
