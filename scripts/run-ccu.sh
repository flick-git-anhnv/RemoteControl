#!/usr/bin/env bash
# Khoi chay IPGS Remote Control CCU tren Linux (linux-x64).
# Tu cap quyen thuc thi phong khi copy qua USB/ZIP lam mat quyen +x.
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
chmod +x "$DIR/IPGS.RemoteControl.CcuUI" 2>/dev/null || true
exec "$DIR/IPGS.RemoteControl.CcuUI" "$@"
