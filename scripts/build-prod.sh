#!/usr/bin/env bash
set -euo pipefail

# Build local de producción: compila el frontend, lo copia a wwwroot del API
# y publica el servidor en dist-server/.
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

(cd frontend && npm ci && npm run build)

rm -rf backend/ControlFinanzas.Api/wwwroot
mkdir -p backend/ControlFinanzas.Api/wwwroot
cp -r frontend/dist/. backend/ControlFinanzas.Api/wwwroot/

rm -rf dist-server
dotnet publish backend/ControlFinanzas.Api/ControlFinanzas.Api.csproj -c Release -o dist-server /p:UseAppHost=false

echo "Publicado en $ROOT/dist-server"
echo "Ejecutar con: cd $ROOT/dist-server && Auth__Email=... Auth__PasswordHash=... dotnet ControlFinanzas.Api.dll"
