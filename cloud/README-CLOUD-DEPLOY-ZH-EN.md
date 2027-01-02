# PortTrip Cloud ERP (r7) — Run & Deployment Guide

> **ZH 默认 / EN Toggle · Cloudflare Workers Static Assets + D1 Free (Same-Origin HTTPS)**

## 1. Architecture
- **Frontend Portal (`cloud/public/`)**: Bright maritime ERP dashboard (`中文` default / `EN`), embedded Unity WebGL 3D game on top, live Cloud SQL Ledger, Leaderboard, Shared Market Stats, Original `.obj` + `.mtl` port crane hub model, and one-click Windows `.exe` full-package download button.
- **API Worker (`cloud/worker/src/`)**: Authoritative r7 USD Monthly P&L recalculation (including exact .NET `System.Random` seed parity, 3-axis negotiation ceiling check, C/O 0% vs 12% MFN tariff, T/T 3% discount, L/C 1.2% + $2,200 fee, Net-30 60d late risk, emergency overdraft 3.5% + $2,000 fee, SLA penalty, quality claim <85%), anti-cheat rejection (HTTP 422), idempotency key deduplication, parameterized D1 SQLite writes, ephemeral IP-hash rate limiting, and streaming Win64 ZIP chunk assembly.
- **Database (`cloud/schema.sql`)**: Cloudflare D1 SQLite (free tier: 5M reads/day, 100K writes/day, 5 GB storage). Clean sample database provided at `cloud/sample/porttrip-cloud-sample.sqlite`.
- **Unity r7 Cloud Clients**:
  - `PortTripR7CloudModels.cs`: Decision trace, safe nickname validator, durable queue codec.
  - `PortTripR7CloudService.cs`: Bidirectional `UnityWebRequest`, atomic local offline queue (`PortTripR7CloudQueue.json` on Win64, `PlayerPrefs` on WebGL), exponential retry backoff, idempotency keys.
  - `PortTripCloudWeb.jslib`: Same-origin detection, URL nickname/lang sync, `postMessage` refresh hook to parent portal.
  - Original 3D model: `Assets/_Project/Models/PortTrip/porttrip_reefer_crane_hub.obj` (+ `.mtl`), 1,322 vertices / 630 triangles, displayed at Seaport A.

## 2. Static Asset 25 MiB Limit Handling
- Cloudflare Workers Static Assets caps each static file at **25 MiB** (free & paid).
- **WebGL `.wasm`**: Uncompressed r7 `.wasm` is ~30 MiB (over limit). Optimized Cloud WebGL uses **Brotli** compression (`*.wasm.br` ~6.8 MiB) served with `Content-Type: application/wasm` and `Content-Encoding: br` via `cloud/public/_headers`.
- **Win64 Full ZIP**: ~31.5–33 MiB (over limit). Split into 16 MiB chunks via `Tools/Cloud/split_win64_zip.py` (`cloud/public/downloads/parts/win64.zip.part00..`) and streamed back as **one single ZIP download** at `GET /api/download/win64` with exact `Content-Length` and `X-Content-SHA256`.

## 3. Local Development & Verification
```powershell
# 1. Generate clean sample SQLite
python Tools/Cloud/generate_sample_sqlite.py

# 2. Typecheck Worker
cd cloud/worker
npm install
npm run typecheck

# 3. Init local D1 and run local dev server
npm run d1:init:local
npm run dev

# 4. Run full API & anti-cheat test suite
python Tools/Cloud/test_api.py http://127.0.0.1:8787
```

## 4. Production Deployment (Cloudflare Free Tier Only)
```powershell
npx --yes wrangler login
npx --yes wrangler d1 create porttrip-cloud-erp-db
# Update database_id in cloud/worker/wrangler.jsonc
cd cloud/worker
npx --yes wrangler d1 execute porttrip-cloud-erp-db --remote --file=../schema.sql --yes
npx --yes wrangler deploy
```

## 5. Privacy & Security Notes
- Zero personal data stored; only safe player nickname (1–24 chars) and anonymous session codes.
- Zero billing / no credit card / free tier only.
- Parameterized SQL `.bind(...)` everywhere; no raw client IPs stored (salted SHA-256 ephemeral bucket hashes only).
- Win64 optional override: place `PortTripCloudConfig.json` next to `MuaVang.exe`:
  ```json
  { "apiBaseUrl": "https://porttrip-cloud-erp.<subdomain>.workers.dev" }
  ```
