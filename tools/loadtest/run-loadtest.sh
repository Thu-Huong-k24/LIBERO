#!/usr/bin/env bash
# Đo tải API trên một PostgreSQL TẠM (container libero-loadtest, cổng 5599). Không đụng DB dev của docker compose.
# Cần: Docker, .NET 10 SDK, k6. Chạy từ thư mục gốc repo: bash tools/loadtest/run-loadtest.sh
set -euo pipefail
cd "$(dirname "$0")/../.."

NAME=libero-loadtest
PGPORT_HOST=5599
API_PORT=5080
OUT=${OUT:-TestResults/loadtest}
mkdir -p "$OUT"

if docker ps -a --format '{{.Names}}' | grep -qx "$NAME"; then
  echo "Container $NAME đã tồn tại, dừng lại để không ghi đè." >&2; exit 1
fi

API_PID=""
cleanup() {
  [ -n "$API_PID" ] && kill "$API_PID" 2>/dev/null || true
  docker rm -f -v "$NAME" >/dev/null 2>&1 || true
}
trap cleanup EXIT

docker run -d --name "$NAME" -e POSTGRES_DB=libero -e POSTGRES_USER=libero -e POSTGRES_PASSWORD=libero_dev \
  -e TZ=UTC -p 127.0.0.1:$PGPORT_HOST:5432 postgres:16-alpine >/dev/null
until docker exec "$NAME" pg_isready -h 127.0.0.1 -U libero -d libero >/dev/null 2>&1; do sleep 1; done

for f in database/scripts/0001_init_schema.sql database/seed/0002_seed_reference_data.sql \
         database/dev-seed/0001_dev_seed.sql database/dev-seed/0002_extra_books.sql \
         database/dev-seed/0003_demo_reviews.sql tools/loadtest/seed_loadtest.sql; do
  echo "Nạp $f"
  docker exec -i -e PGOPTIONS="-c libero.allow_dev_seed=on" "$NAME" \
    psql -q -v ON_ERROR_STOP=1 -U libero -d libero < "$f" >/dev/null
done

docker exec "$NAME" psql -U libero -d libero -At -c \
  "SELECT 'users='||(SELECT count(*) FROM users)||' books='||(SELECT count(*) FROM books)||' copies='||(SELECT count(*) FROM book_copies)||' loans='||(SELECT count(*) FROM loans)" \
  | tee "$OUT/dataset.txt"

dotnet build src/LIBERO.Api -c Release -v q --nologo >/dev/null

ConnectionStrings__Default="Host=127.0.0.1;Port=$PGPORT_HOST;Database=libero;Username=libero;Password=libero_dev" \
Jwt__Key="$(openssl rand -base64 48)" \
RateLimiting__PublicAuth__PermitLimit=100000 \
ASPNETCORE_ENVIRONMENT=Production \
ASPNETCORE_URLS="http://127.0.0.1:$API_PORT" \
Logging__LogLevel__Default=Warning \
  dotnet src/LIBERO.Api/bin/Release/net10.0/LIBERO.Api.dll > "$OUT/api.log" 2>&1 &
API_PID=$!

for _ in $(seq 60); do
  curl -s -o /dev/null "http://127.0.0.1:$API_PORT/api/public/opening-hours" && break
  sleep 1
done

for vus in 50 100; do
  echo "== $vus client đồng thời =="
  k6 run -q -e VUS=$vus -e BASE_URL="http://127.0.0.1:$API_PORT" \
    --summary-export "$OUT/summary-$vus.json" tools/loadtest/libero-load.js 2>&1 | tee "$OUT/k6-$vus.txt" || echo "k6 thoát mã khác 0 (vượt ngưỡng)"
done
