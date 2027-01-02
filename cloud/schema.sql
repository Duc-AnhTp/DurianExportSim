-- PortTrip Cloud ERP (r7) — Cloudflare D1 / SQLite Schema
-- Pure parameterized SQL, zero PII, idempotent atomic writes.
-- Compatible with both Cloudflare D1 and local SQLite 3.40+.

PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS sessions (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    idempotency_key TEXT NOT NULL UNIQUE CHECK(length(idempotency_key) BETWEEN 8 AND 96),
    session_code TEXT NOT NULL UNIQUE CHECK(length(session_code) BETWEEN 6 AND 40),
    nickname TEXT NOT NULL CHECK(length(nickname) BETWEEN 1 AND 24),
    client_platform TEXT NOT NULL CHECK(client_platform IN ('win64', 'webgl', 'api')),
    preset TEXT NOT NULL CHECK(preset IN ('RandomMarket', 'FtaZeroTariff', 'MfnRedChannelStorm', 'Net30LateCashCrunch')),
    seed INTEGER NOT NULL,
    buyer_code TEXT NOT NULL CHECK(buyer_code IN ('A', 'B', 'BROKER')),
    used_broker INTEGER NOT NULL CHECK(used_broker IN (0, 1)),
    grade TEXT NOT NULL CHECK(grade IN ('Standard', 'Premium')),
    price_usd INTEGER NOT NULL CHECK(price_usd BETWEEN 300000 AND 550000),
    incoterm TEXT NOT NULL CHECK(incoterm IN ('FOB', 'CIF', 'DDP')),
    pay_term TEXT NOT NULL CHECK(pay_term IN ('TTSight', 'LC30', 'Net30')),
    payment_days INTEGER NOT NULL CHECK(payment_days IN (10, 30, 60)),
    used_co_fta INTEGER NOT NULL CHECK(used_co_fta IN (0, 1)),
    used_mrl_lab INTEGER NOT NULL CHECK(used_mrl_lab IN (0, 1)),
    used_deep_freeze INTEGER NOT NULL CHECK(used_deep_freeze IN (0, 1)),
    used_fx_hedge INTEGER NOT NULL CHECK(used_fx_hedge IN (0, 1)),
    used_auto_drive INTEGER NOT NULL DEFAULT 0 CHECK(used_auto_drive IN (0, 1)),
    macro_event TEXT NOT NULL,
    customs_event TEXT NOT NULL,
    customs_choice INTEGER NOT NULL CHECK(customs_choice IN (0, 1)),
    route_event TEXT NOT NULL,
    route_choice INTEGER NOT NULL CHECK(route_choice IN (0, 1)),
    loan_principal_usd INTEGER NOT NULL CHECK(loan_principal_usd BETWEEN 0 AND 600000),
    overdraft_principal_usd INTEGER NOT NULL CHECK(overdraft_principal_usd >= 0),
    overdraft_count INTEGER NOT NULL CHECK(overdraft_count >= 0),
    quality_pct INTEGER NOT NULL CHECK(quality_pct BETWEEN 40 AND 100),
    elapsed_seconds REAL NOT NULL CHECK(elapsed_seconds >= 0 AND elapsed_seconds <= 3600),
    deadline_seconds REAL NOT NULL CHECK(deadline_seconds > 0 AND deadline_seconds <= 600),
    driving_late INTEGER NOT NULL CHECK(driving_late IN (0, 1)),

    -- Authoritative server-calculated USD Monthly P&L lines
    gross_sales_revenue INTEGER NOT NULL,
    early_payment_discount INTEGER NOT NULL,
    procurement_cost INTEGER NOT NULL,
    packing_cost INTEGER NOT NULL,
    cold_chain_cost INTEGER NOT NULL,
    freight_cost INTEGER NOT NULL,
    mrl_and_hedge_cost INTEGER NOT NULL,
    co_filing_fee INTEGER NOT NULL,
    mfn_tariff_cost INTEGER NOT NULL,
    incident_fees INTEGER NOT NULL,
    sla_penalty INTEGER NOT NULL,
    quality_claim_deduction INTEGER NOT NULL,
    loan_interest INTEGER NOT NULL,
    lc_fee INTEGER NOT NULL,
    overdraft_interest INTEGER NOT NULL,
    overdraft_fee INTEGER NOT NULL,
    net_profit INTEGER NOT NULL,
    net_margin_pct REAL NOT NULL,
    roe_pct REAL NOT NULL,
    rank_grade TEXT NOT NULL CHECK(rank_grade IN ('S', 'A', 'B', 'C', 'D', 'F')),
    lang TEXT NOT NULL CHECK(lang IN ('ZH', 'EN')),
    created_at_iso TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_sessions_net_profit ON sessions(net_profit DESC);
CREATE INDEX IF NOT EXISTS idx_sessions_created ON sessions(created_at_iso DESC);
CREATE INDEX IF NOT EXISTS idx_sessions_rank ON sessions(rank_grade);
CREATE INDEX IF NOT EXISTS idx_sessions_platform ON sessions(client_platform);
CREATE INDEX IF NOT EXISTS idx_sessions_nickname ON sessions(nickname);

-- Ephemeral IP-hash rate limiting buckets (no raw IPs stored)
CREATE TABLE IF NOT EXISTS rate_limits (
    ip_hash TEXT NOT NULL,
    window_bucket INTEGER NOT NULL,
    req_count INTEGER NOT NULL DEFAULT 1,
    PRIMARY KEY (ip_hash, window_bucket)
);

-- Aggregate validation / anti-cheat rejection log (no PII, no raw bodies)
CREATE TABLE IF NOT EXISTS audit_rejections (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    reason_code TEXT NOT NULL,
    client_platform TEXT NOT NULL,
    created_at_iso TEXT NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_audit_created ON audit_rejections(created_at_iso DESC);
