#!/usr/bin/env bash
set -euo pipefail

APP_DATA="${XDG_DATA_HOME:-$HOME/.local/share}/triangulum-speech"
VENV="$APP_DATA/.venv"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
if [[ -f "$SCRIPT_DIR/backend/requirements.txt" ]]; then
    BACKEND_DIR="$SCRIPT_DIR/backend"
else
    BACKEND_DIR="$SCRIPT_DIR/../../backend"
fi
mkdir -p "$APP_DATA"
python3 -m venv "$VENV"
"$VENV/bin/python" -m pip install --upgrade pip
"$VENV/bin/python" -m pip install -r "$BACKEND_DIR/requirements.txt"
"$VENV/bin/python" -m pip install -r "$BACKEND_DIR/requirements-edge.txt"
echo "Triangulum Speech Python backend installed in $VENV"
