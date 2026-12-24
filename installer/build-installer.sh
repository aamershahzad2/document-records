#!/usr/bin/env bash
# Publishes the app and builds DocumentRecords-Setup-<version>.exe with NSIS (makensis).
# The version comes from DocumentRecords.App.csproj unless one is given.
set -euo pipefail
cd "$(dirname "$0")"
APP=../src/DocumentRecords.App
VERSION="${1:-$(sed -n 's|.*<Version>\(.*\)</Version>.*|\1|p' "$APP/DocumentRecords.App.csproj")}"
rm -rf payload
dotnet publish "$APP" -c Release -r win-x64 --self-contained \
  -p:Version="$VERSION" -p:DebugType=none -o payload

# Licences of the open-source parts that are shipped with the app.
cp THIRD-PARTY-NOTICES.txt payload/
PACKAGES="$(dotnet nuget locals global-packages --list | sed 's/^global-packages: //')"
RUNTIME="$(sed -n 's|.*"Microsoft.NETCore.App", *"version": *"\([^"]*\)".*|\1|p' <(tr -d '\r\n' < payload/DocumentRecords.runtimeconfig.json | tr '}' '\n') | head -1)"
cp "$PACKAGES/microsoft.netcore.app.runtime.win-x64/$RUNTIME/THIRD-PARTY-NOTICES.TXT" payload/DOTNET-THIRD-PARTY-NOTICES.txt

makensis -DVERSION="$VERSION" DocumentRecords.nsi
