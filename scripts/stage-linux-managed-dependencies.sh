#!/usr/bin/env bash
# Stage the two managed assemblies which otherwise collide with the old RAGE host.
# Requires a private, already extracted, authorized and compatible Linux runtime;
# never run against a live server. Build NeptuneEvo first.
set -Eeuo pipefail
if [[ $# -ne 2 ]]; then echo "Usage: $0 RUNTIME_ROOT BUILT_NETCOREAPP3_1_DIR" >&2; exit 2; fi
runtime="$(realpath -e "$1")"
build="$(realpath -e "$2")"
[[ -f "$runtime/ragemp-server" && -d "$runtime/dotnet/runtime" && -f "$build/NeptuneEvo.dll" ]]
for dll in Newtonsoft.Json.dll System.Diagnostics.DiagnosticSource.dll; do
  [[ -s "$build/$dll" && -f "$runtime/dotnet/runtime/$dll" ]]
  if ! cmp -s "$build/$dll" "$runtime/dotnet/runtime/$dll"; then
    backup="$runtime/dotnet/runtime/$dll.regal-original"
    [[ -e "$backup" ]] || cp -p "$runtime/dotnet/runtime/$dll" "$backup"
    install -m 0644 "$build/$dll" "$runtime/dotnet/runtime/$dll"
  fi
  cmp "$build/$dll" "$runtime/dotnet/runtime/$dll"
done
