#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck disable=SC1091
source "${SCRIPT_DIR}/_load_env.sh"

MOD_ID="RelicPoolReset"

if [[ -z "${STS2_INSTALL_DIR:-}" ]]; then
  echo "STS2_INSTALL_DIR is not set. Copy .env.example to .env first." >&2
  exit 1
fi

"${SCRIPT_DIR}/build_and_stage.sh" "${1:-Release}"

TARGET="${STS2_INSTALL_DIR}/mods/${MOD_ID}"
mkdir -p "${TARGET}"
cp -f "${PROJECT_ROOT}/dist/${MOD_ID}/${MOD_ID}.dll" "${TARGET}/"
cp -f "${PROJECT_ROOT}/dist/${MOD_ID}/${MOD_ID}.json" "${TARGET}/"

if [[ -f "${PROJECT_ROOT}/dist/${MOD_ID}/mod_image.png" ]]; then
  cp -f "${PROJECT_ROOT}/dist/${MOD_ID}/mod_image.png" "${TARGET}/"
fi

echo "Installed to ${TARGET}"
