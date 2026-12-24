#!/usr/bin/env bash
# Publishes the app and builds DocumentRecords-Setup-<version>.exe with NSIS (makensis).
# On Windows: install NSIS, then run the same two commands from a Developer prompt.
set -euo pipefail
cd "$(dirname "$0")"
VERSION="${1:-1.0.0}"
rm -rf payload
dotnet publish ../src/DocumentRecords.App -c Release -r win-x64 --self-contained \
  -p:Version="$VERSION" -p:DebugType=none -o payload
makensis -DVERSION="$VERSION" DocumentRecords.nsi
