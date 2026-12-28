#!/usr/bin/env bash
set -Eeuo pipefail
cd "$(dirname "$0")/.."
python3 tests/check_audit_regressions.py
node tests/client-regressions.mjs
node --test tests/regal-navigation.mjs
dotnet run --project tests/Regal.Security.Tests/Regal.Security.Tests.csproj
dotnet build dotnet/resources/NeptuneEvo/NeptuneEvo.csproj
node scripts/build-client.cjs
node tests/project-assets.mjs
