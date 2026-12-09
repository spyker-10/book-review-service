#!/usr/bin/env sh
# Starts the whole stack and opens the Swagger page in the browser.
set -e

url="http://localhost:8080"

docker compose up -d --build --wait

echo "Waiting for the API..."
attempt=0
until curl -fs "$url/health" >/dev/null 2>&1; do
  attempt=$((attempt + 1))
  if [ "$attempt" -ge 60 ]; then
    echo "The API did not become ready. Check 'docker compose logs api'." >&2
    exit 1
  fi
  sleep 1
done

if command -v xdg-open >/dev/null 2>&1; then
  xdg-open "$url/swagger" >/dev/null 2>&1 || true
elif command -v open >/dev/null 2>&1; then
  open "$url/swagger" || true
fi

echo "Ready: $url/swagger (stop with 'docker compose down')"
