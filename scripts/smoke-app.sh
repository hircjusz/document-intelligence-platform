#!/usr/bin/env bash
# End-to-end smoke test of the platform's container images (Stage 1 task 11).
# Uploads a one-page PDF with a text layer to the API container, waits until the
# OCR worker container has processed it, then reads its text and finds it through
# the full-text search.
# Usage, from the repository root:
#   docker compose --profile app up -d --build
#   ./scripts/smoke-app.sh
set -euo pipefail

cd "$(dirname "$0")/.."
if [[ -f .env ]]; then
  set -a; source .env; set +a
fi
API="http://localhost:${API_PORT:-8080}"
TIMEOUT_SECONDS="${SMOKE_TIMEOUT_SECONDS:-180}"
# A word no other document is likely to hold, so the search finds this upload.
MARKER="kwarcytowy"
TEXT="Faktura testowa ${MARKER} dla platformy przetwarzania dokumentow"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

# Writes a minimal one-page PDF (Helvetica, ASCII text) with a correct xref table.
write_pdf() {
  local stream="BT /F1 18 Tf 72 720 Td (${TEXT}) Tj ET"
  local objects=(
    "<< /Type /Catalog /Pages 2 0 R >>"
    "<< /Type /Pages /Kids [3 0 R] /Count 1 >>"
    "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>"
    "<< /Length ${#stream} >>
stream
${stream}
endstream"
    "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"
  )
  local pdf=$'%PDF-1.4\n' offsets=() i
  for i in "${!objects[@]}"; do
    offsets+=("${#pdf}")
    pdf+="$((i + 1)) 0 obj"$'\n'"${objects[$i]}"$'\n'"endobj"$'\n'
  done
  local xref="${#pdf}"
  pdf+="xref"$'\n'"0 $(( ${#objects[@]} + 1 ))"$'\n'"0000000000 65535 f "$'\n'
  for i in "${offsets[@]}"; do
    pdf+="$(printf '%010d' "$i") 00000 n "$'\n'
  done
  pdf+="trailer"$'\n'"<< /Size $(( ${#objects[@]} + 1 )) /Root 1 0 R >>"$'\n'"startxref"$'\n'"${xref}"$'\n'"%%EOF"$'\n'
  printf '%s' "$pdf" > "$1"
}

json_field() { # json_field <name> : first string value of "name" in stdin
  grep -o "\"$1\":\"[^\"]*\"" | head -n1 | cut -d'"' -f4
}

deadline=$((SECONDS + TIMEOUT_SECONDS))
until curl -fsS -o /dev/null "$API/api/categories"; do
  if (( SECONDS >= deadline )); then
    echo "FAIL  API: no answer on $API after ${TIMEOUT_SECONDS}s" >&2
    exit 1
  fi
  sleep 3
done
echo "OK    API: answers on $API"

write_pdf "$work/smoke.pdf"
upload="$(curl -fsS -F title="Smoke test" -F language=pl -F "file=@$work/smoke.pdf;type=application/pdf" "$API/api/documents")"
id="$(json_field documentId <<<"$upload")"
if [[ -z "$id" ]]; then
  echo "FAIL  upload: unexpected response: $upload" >&2
  exit 1
fi
echo "OK    upload: document $id queued"

status=""
until [[ "$status" == "Completed" ]]; do
  status="$(curl -fsS "$API/api/documents/$id/status" | json_field status)"
  if [[ "$status" == "Failed" ]]; then
    echo "FAIL  worker: document $id failed: $(curl -fsS "$API/api/documents/$id/status")" >&2
    exit 1
  fi
  if (( SECONDS >= deadline )); then
    echo "FAIL  worker: document $id is '$status' after ${TIMEOUT_SECONDS}s" >&2
    exit 1
  fi
  sleep 2
done
echo "OK    worker: document $id processed"

if ! curl -fsS "$API/api/documents/$id/text" | grep -q "$MARKER"; then
  echo "FAIL  text: '$MARKER' missing from the extracted text of $id" >&2
  exit 1
fi
echo "OK    text: extracted text holds '$MARKER'"

# The full-text index is populated in the background, a moment after the pages are stored.
until curl -fsS "$API/api/search?q=$MARKER&pageSize=100" | grep -q "\"documentId\":\"$id\""; do
  if (( SECONDS >= deadline )); then
    echo "FAIL  search: '$MARKER' does not find document $id after ${TIMEOUT_SECONDS}s" >&2
    exit 1
  fi
  sleep 2
done
echo "OK    search: '$MARKER' finds document $id"
