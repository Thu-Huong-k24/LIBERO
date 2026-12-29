#!/usr/bin/env bash
# Đo độ phủ mã của test API (cần Docker) và LogicHarness, gộp thành báo cáo HTML.
# Chạy từ thư mục gốc repo: bash tools/coverage/run-coverage.sh
set -euo pipefail
cd "$(dirname "$0")/../.."

OUT=TestResults/coverage
rm -rf "$OUT"; mkdir -p "$OUT"
dotnet tool restore >/dev/null

dotnet test tests/LIBERO.Api.Tests --settings tools/coverage/coverage.runsettings \
  --collect:"XPlat Code Coverage" --results-directory "$OUT/api"

dotnet build tests/LogicHarness -v q --nologo >/dev/null
dotnet dotnet-coverage collect --output-format cobertura --output "$OUT/harness.cobertura.xml" \
  "dotnet tests/LogicHarness/bin/Debug/net8.0/LogicHarness.dll" > "$OUT/harness.log"
tail -1 "$OUT/harness.log"

dotnet reportgenerator \
  "-reports:$OUT/api/**/coverage.cobertura.xml;$OUT/harness.cobertura.xml" \
  "-targetdir:$OUT/report" \
  "-reporttypes:Html;TextSummary;MarkdownSummaryGithub" \
  "-assemblyfilters:+LIBERO.Api;+LIBERO.Contracts;+LogicHarness" \
  "-filefilters:-*Migrations*;-*LIBERO.LogicTests*;-*LogicHarness*;-*.g.cs" >/dev/null
cat "$OUT/report/Summary.txt" | head -20
echo "Báo cáo HTML: $OUT/report/index.html"
