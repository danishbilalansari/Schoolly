#!/usr/bin/env bash
set -euo pipefail

# Phase 00 database backup helper (PostgreSQL 16).
# Usage: POSTGRES_HOST=127.0.0.1 POSTGRES_DB=schoolly POSTGRES_USER=postgres ./scripts/backup-db.sh

OUT_DIR="${OUT_DIR:-./backups}"
TIMESTAMP="$(date -u +%Y%m%dT%H%M%SZ)"
mkdir -p "$OUT_DIR"

pg_dump \
  --format=custom \
  --no-owner \
  --host="${POSTGRES_HOST:-127.0.0.1}" \
  --port="${POSTGRES_PORT:-5432}" \
  --username="${POSTGRES_USER:-postgres}" \
  --dbname="${POSTGRES_DB:-schoolly}" \
  --file="${OUT_DIR}/schoolly_${TIMESTAMP}.dump"

echo "Backup written to ${OUT_DIR}/schoolly_${TIMESTAMP}.dump"
