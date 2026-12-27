#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
exec /bin/bash Install.command --rollback
