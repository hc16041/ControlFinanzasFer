#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

# Dev-only defaults. Override with environment variables for real credentials.
export ConnectionStrings__Default="${ConnectionStrings__Default:-Data Source=$ROOT/data/control-finanzas.db}"
export Auth__Email="${Auth__Email:-owner@example.test}"
export Auth__PasswordHash="${Auth__PasswordHash:-\$2a\$04\$wYQKPYduKoX9T5a2c8w7Y.G5nORCbIcCIrt6LaOEykd6NlqdpknPa}"

mkdir -p "$ROOT/data"

pkill -f "ControlFinanzas.Api" 2>/dev/null || true
pkill -f "node_modules/.bin/vite" 2>/dev/null || true
sleep 1

if [ ! -d "$ROOT/frontend/node_modules" ]; then
  (cd "$ROOT/frontend" && npm install --no-audit --no-fund)
fi

dotnet build backend/ControlFinanzas.sln --nologo --verbosity quiet

nohup dotnet run --project backend/ControlFinanzas.Api --no-build --no-launch-profile --urls http://0.0.0.0:5032 > /tmp/control-finanzas-api.log 2>&1 &
(
  cd "$ROOT/frontend"
  nohup npm run dev > /tmp/control-finanzas-vite.log 2>&1 &
)

sleep 3
echo "API:   http://localhost:5032/health"
echo "UI:    http://localhost:5174/"
echo "Login: ${Auth__Email} / test1234 (solo dev; cambiar hash para uso real)"
echo "Logs:  /tmp/control-finanzas-api.log  /tmp/control-finanzas-vite.log"
