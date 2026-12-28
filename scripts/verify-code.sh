#!/usr/bin/env bash
set -Eeuo pipefail
cd "$(dirname "$0")/.."
python3 tests/check_audit_regressions.py
python3 tests/check_driving_exam_contract.py
python3 tests/check_progression_contract.py
node tests/client-regressions.mjs
node --test tests/regal-navigation.mjs tests/regal-progression.mjs
dotnet run --project tests/Regal.Security.Tests/Regal.Security.Tests.csproj
dotnet run --project tests/Regal.DrivingExam.Tests/Regal.DrivingExam.Tests.csproj
dotnet run --project tests/Regal.Progression.Tests/Regal.Progression.Tests.csproj
dotnet build dotnet/resources/NeptuneEvo/NeptuneEvo.csproj
node scripts/build-client.cjs
node tests/project-assets.mjs
