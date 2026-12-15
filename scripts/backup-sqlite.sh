#!/usr/bin/env bash
set -euo pipefail

# Respaldo en caliente de la base SQLite usando la API de backup de SQLite.
# Requiere el cliente `sqlite3` instalado en el host.
#
# Variables:
#   BACKUP_DB_PATH        ruta de la base (default: <repo>/data/control-finanzas.db)
#   BACKUP_DIR            carpeta destino (default: <repo>/backups)
#   BACKUP_RETENTION_DAYS días a retener (default: 30)

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DB_PATH="${BACKUP_DB_PATH:-$ROOT/data/control-finanzas.db}"
BACKUP_DIR="${BACKUP_DIR:-$ROOT/backups}"
RETENTION_DAYS="${BACKUP_RETENTION_DAYS:-30}"

if ! command -v sqlite3 >/dev/null 2>&1; then
  echo "Falta el cliente 'sqlite3'. Instalalo (por ejemplo: sudo apt-get install -y sqlite3) o hacé el respaldo desde el contenedor." >&2
  exit 2
fi

if [ ! -f "$DB_PATH" ]; then
  echo "No existe la base: $DB_PATH" >&2
  exit 2
fi

mkdir -p "$BACKUP_DIR"
timestamp="$(date -u +%Y%m%dT%H%M%SZ)"
file="$BACKUP_DIR/control-finanzas-$timestamp.db"

sqlite3 "$DB_PATH" ".backup '$file'"

if [ ! -s "$file" ]; then
  rm -f "$file"
  echo "Backup falló: archivo vacío." >&2
  exit 3
fi

find "$BACKUP_DIR" -type f -name 'control-finanzas-*.db' -mtime +"$RETENTION_DAYS" -delete

echo "Backup OK: $file ($(du -h "$file" | cut -f1))"
