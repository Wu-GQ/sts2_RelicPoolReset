#!/usr/bin/env bash
# Builds the mod, runs the unit tests, and stages an installable folder in dist/RelicPoolReset.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck disable=SC1091
source "${SCRIPT_DIR}/_load_env.sh"

MOD_ID="RelicPoolReset"
CONFIG="${1:-Release}"
TFM="net9.0"

if [[ -z "${STS2_INSTALL_DIR:-}" ]]; then
  echo "STS2_INSTALL_DIR is not set. Copy .env.example to .env and point it at the game folder." >&2
  exit 1
fi

if ! command -v dotnet >/dev/null 2>&1; then
  echo "dotnet was not found on PATH." >&2
  exit 1
fi

echo "== Testing =="
dotnet test "${PROJECT_ROOT}/tests/${MOD_ID}.Tests/${MOD_ID}.Tests.csproj" \
  -p:Sts2InstallDir="${STS2_INSTALL_DIR}" \
  --nologo -v quiet

echo "== Building (${CONFIG}) =="
dotnet build "${PROJECT_ROOT}/${MOD_ID}.csproj" \
  -c "${CONFIG}" \
  -p:Sts2InstallDir="${STS2_INSTALL_DIR}" \
  --nologo -v quiet

DIST_DIR="${PROJECT_ROOT}/dist/${MOD_ID}"
BUILD_OUT="${PROJECT_ROOT}/bin/${CONFIG}/${TFM}"

rm -rf "${DIST_DIR}"
mkdir -p "${DIST_DIR}"

cp -f "${BUILD_OUT}/${MOD_ID}.dll" "${DIST_DIR}/${MOD_ID}.dll"
# The game reads <id>.json as the manifest; a copy under the generic name costs nothing and helps tooling.
cp -f "${PROJECT_ROOT}/mod_manifest.json" "${DIST_DIR}/${MOD_ID}.json"

if [[ -f "${PROJECT_ROOT}/mod_image.png" ]]; then
  cp -f "${PROJECT_ROOT}/mod_image.png" "${DIST_DIR}/mod_image.png"
fi

echo "== Staged =="
ls -la "${DIST_DIR}"
