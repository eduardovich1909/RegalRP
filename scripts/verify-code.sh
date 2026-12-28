#!/usr/bin/env bash
set -Eeuo pipefail
cd "$(dirname "$0")/.."
python3 tests/check_audit_regressions.py
node tests/client-regressions.mjs
dotnet run --project tests/Regal.Security.Tests/Regal.Security.Tests.csproj
dotnet build dotnet/resources/NeptuneEvo/NeptuneEvo.csproj
(cd src_client && npm ci --ignore-scripts && npm run build)
(cd src_cef && npm ci --ignore-scripts --legacy-peer-deps && npm run build)
