#!/usr/bin/env bash
set -euo pipefail

# Phase 11: Single-school restore drill helper.
# Restores a pg_dump custom archive into an isolated scratch database so one school's
# rows can be verified and exported by school_id without touching production.
# Usage: DUMP_FILE=./backups/schoolly.dump SCHOOL_ID=<uuid> ./scripts/restore-school.sh

DUMP_FILE="${DUMP_FILE:?Set DUMP_FILE path}"
SCHOOL_ID="${SCHOOL_ID:?Set SCHOOL_ID uuid}"
SCRATCH_DB="${SCRATCH_DB:-schoolly_restore_scratch}"
HOST="${POSTGRES_HOST:-127.0.0.1}"
PORT="${POSTGRES_PORT:-5432}"
USER="${POSTGRES_USER:-postgres}"

echo "Creating scratch database ${SCRATCH_DB}..."
dropdb --if-exists -h "$HOST" -p "$PORT" -U "$USER" "$SCRATCH_DB"
createdb -h "$HOST" -p "$PORT" -U "$USER" "$SCRATCH_DB"

echo "Restoring dump into ${SCRATCH_DB}..."
pg_restore --no-owner -h "$HOST" -p "$PORT" -U "$USER" -d "$SCRATCH_DB" "$DUMP_FILE"

echo "Verifying school ${SCHOOL_ID} exists in scratch restore:"
psql -h "$HOST" -p "$PORT" -U "$USER" -d "$SCRATCH_DB" -v school_id="$SCHOOL_ID" \
  -c "SELECT id, name, subdomain, status FROM platform.schools WHERE id = :'school_id';"

echo "Scratch restore complete. Export rows filtered by school_id = ${SCHOOL_ID} before merging."
