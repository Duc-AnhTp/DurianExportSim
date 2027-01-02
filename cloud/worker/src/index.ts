import {
  R7_CONST,
  calculateAuthoritativeErp,
  createMarket,
  validateContractLegality,
  type R7Buyer,
  type R7DecisionInput,
  type R7Grade,
  type R7Incoterm,
  type R7PayTerm,
  type R7Preset,
} from "./economy";
import {
  ALLOWED_BUYERS,
  ALLOWED_GRADES,
  ALLOWED_INCOTERMS,
  ALLOWED_LANGS,
  ALLOWED_PAY_TERMS,
  ALLOWED_PLATFORMS,
  ALLOWED_PRESETS,
  ALLOWED_RANKS,
  isFiniteIntInRange,
  isFiniteNumInRange,
  isOneOf,
  sanitizeNickname,
  sha256Hex,
  validateIdempotencyKey,
  validateSessionCode,
} from "./validation";

export interface Env {
  DB: D1Database;
  ASSETS: Fetcher;
  APP_VERSION: string;
  WIN64_ZIP_NAME: string;
  RATE_LIMIT_PER_MIN: string;
}

interface Win64Manifest {
  fileName: string;
  totalBytes: number;
  sha256: string;
  parts: Array<{ path: string; bytes: number }>;
  builtAtIso?: string;
}

const MAX_BODY_BYTES = 8192;

function getCorsHeaders(request: Request): Headers {
  const h = new Headers();
  const origin = request.headers.get("Origin");
  const reqOrigin = new URL(request.url).origin;
  if (
    origin &&
    (origin === reqOrigin ||
      /^https?:\/\/(localhost|127\.0\.0\.1)(:\d+)?$/i.test(origin))
  ) {
    h.set("Access-Control-Allow-Origin", origin);
    h.set("Vary", "Origin");
  }
  h.set("Access-Control-Allow-Methods", "GET, POST, HEAD, OPTIONS");
  h.set("Access-Control-Allow-Headers", "Content-Type, X-Idempotency-Key");
  h.set("Access-Control-Max-Age", "600");
  return h;
}

function withSecurityHeaders(headers: Headers): Headers {
  headers.set("X-Content-Type-Options", "nosniff");
  headers.set("Referrer-Policy", "strict-origin-when-cross-origin");
  headers.set("X-Frame-Options", "SAMEORIGIN");
  return headers;
}

function jsonResponse(
  request: Request,
  body: unknown,
  status = 200,
  extra?: Record<string, string>
): Response {
  const h = withSecurityHeaders(getCorsHeaders(request));
  h.set("Content-Type", "application/json; charset=utf-8");
  h.set("Cache-Control", "no-store");
  if (extra) {
    for (const [k, v] of Object.entries(extra)) h.set(k, v);
  }
  return new Response(JSON.stringify(body), { status, headers: h });
}

async function logRejection(db: D1Database, reasonCode: string, platform: string): Promise<void> {
  try {
    await db
      .prepare("INSERT INTO audit_rejections (reason_code, client_platform, created_at_iso) VALUES (?, ?, ?)")
      .bind(reasonCode.slice(0, 48), platform.slice(0, 12), new Date().toISOString())
      .run();
  } catch {
    // Non-fatal telemetry failure
  }
}

async function checkRateLimit(db: D1Database, request: Request, maxPerMin: number): Promise<boolean> {
  try {
    const ip = request.headers.get("CF-Connecting-IP") || request.headers.get("X-Forwarded-For") || "local";
    const bucket = Math.floor(Date.now() / 60000);
    const ipHash = (await sha256Hex(`porttrip-rl:${ip}:${bucket}`)).slice(0, 24);

    const row = await db
      .prepare(
        `INSERT INTO rate_limits (ip_hash, window_bucket, req_count)
         VALUES (?, ?, 1)
         ON CONFLICT(ip_hash, window_bucket) DO UPDATE SET req_count = req_count + 1
         RETURNING req_count`
      )
      .bind(ipHash, bucket)
      .first<{ req_count: number }>();

    // Opportunistic cleanup of old buckets (keep DB tiny on free tier)
    if (Math.random() < 0.05) {
      await db.prepare("DELETE FROM rate_limits WHERE window_bucket < ?").bind(bucket - 5).run();
    }
    return (row?.req_count ?? 1) <= maxPerMin;
  } catch {
    return true; // Fail open only if transient D1 issue; main write still validates
  }
}

async function handleHealth(request: Request, env: Env): Promise<Response> {
  try {
    const row = await env.DB.prepare("SELECT COUNT(*) AS cnt FROM sessions").first<{ cnt: number }>();
    return jsonResponse(request, {
      ok: true,
      service: "porttrip-cloud-erp",
      version: env.APP_VERSION || "r7-cloud-1.0",
      db: "connected",
      baseSlaSeconds: R7_CONST.BASE_SLA_SECONDS,
      totalSessions: row?.cnt ?? 0,
      serverTimeIso: new Date().toISOString(),
    });
  } catch (err) {
    return jsonResponse(
      request,
      {
        ok: false,
        service: "porttrip-cloud-erp",
        version: env.APP_VERSION || "r7-cloud-1.0",
        db: "error",
        error: "DB_UNAVAILABLE",
        serverTimeIso: new Date().toISOString(),
      },
      503
    );
  }
}

// Both the receipt and the unfiltered ERP board rank the best trip per nickname.
const BOARD_ORDER = "best_net_profit DESC, last_run_iso ASC, nickname ASC";

async function leaderboardPosition(db: D1Database, nickname: string): Promise<number | null> {
  const row = await db.prepare(
    `WITH players AS (
       SELECT nickname, MAX(net_profit) AS best_net_profit, MAX(created_at_iso) AS last_run_iso
       FROM sessions GROUP BY nickname
     ), ranked AS (
       SELECT nickname, ROW_NUMBER() OVER (ORDER BY ${BOARD_ORDER}) AS position FROM players
     )
     SELECT position FROM ranked WHERE nickname = ?`
  ).bind(nickname).first<{ position: number }>();
  return row?.position ?? null;
}

async function handleSubmitSession(request: Request, env: Env): Promise<Response> {
  const limit = Math.max(10, parseInt(env.RATE_LIMIT_PER_MIN || "30", 10) || 30);
  const allowed = await checkRateLimit(env.DB, request, limit);
  if (!allowed) {
    return jsonResponse(request, { ok: false, error: "RATE_LIMITED" }, 429, { "Retry-After": "60" });
  }

  const contentLength = Number(request.headers.get("Content-Length") || "0");
  if (contentLength > MAX_BODY_BYTES) {
    return jsonResponse(request, { ok: false, error: "PAYLOAD_TOO_LARGE" }, 413);
  }

  let rawText = "";
  try {
    rawText = await request.text();
  } catch {
    return jsonResponse(request, { ok: false, error: "INVALID_BODY" }, 400);
  }
  if (rawText.length === 0 || rawText.length > MAX_BODY_BYTES) {
    return jsonResponse(request, { ok: false, error: "INVALID_BODY_SIZE" }, 400);
  }

  let body: Record<string, unknown>;
  try {
    const parsed = JSON.parse(rawText);
    if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) {
      return jsonResponse(request, { ok: false, error: "JSON_OBJECT_REQUIRED" }, 400);
    }
    body = parsed as Record<string, unknown>;
  } catch {
    return jsonResponse(request, { ok: false, error: "INVALID_JSON" }, 400);
  }

  const platform = isOneOf(ALLOWED_PLATFORMS, body.clientPlatform) ? body.clientPlatform : "api";
  const idemKey =
    validateIdempotencyKey(request.headers.get("X-Idempotency-Key")) ||
    validateIdempotencyKey(body.idempotencyKey);
  if (!idemKey) {
    await logRejection(env.DB, "INVALID_IDEMPOTENCY_KEY", platform);
    return jsonResponse(request, { ok: false, error: "INVALID_IDEMPOTENCY_KEY" }, 400);
  }

  // Fast idempotency check before heavy work
  const existing = await env.DB.prepare("SELECT * FROM sessions WHERE idempotency_key = ?")
    .bind(idemKey)
    .first<Record<string, unknown>>();
  if (existing) {
    const leaderboardRank = await leaderboardPosition(env.DB, String(existing.nickname));
    return jsonResponse(request, { ok: true, duplicate: true, session: existing, leaderboardRank }, 200);
  }

  const sessionCode = validateSessionCode(body.sessionCode);
  if (!sessionCode) {
    await logRejection(env.DB, "INVALID_SESSION_CODE", platform);
    return jsonResponse(request, { ok: false, error: "INVALID_SESSION_CODE" }, 400);
  }

  const nickRes = sanitizeNickname(body.nickname);
  if (!nickRes.ok) {
    await logRejection(env.DB, nickRes.error, platform);
    return jsonResponse(request, { ok: false, error: nickRes.error }, 400);
  }

  if (!isOneOf(ALLOWED_PRESETS, body.preset)) {
    await logRejection(env.DB, "INVALID_PRESET", platform);
    return jsonResponse(request, { ok: false, error: "INVALID_PRESET" }, 400);
  }
  if (!isFiniteIntInRange(body.seed, -2147483647, 2147483647)) {
    await logRejection(env.DB, "INVALID_SEED", platform);
    return jsonResponse(request, { ok: false, error: "INVALID_SEED" }, 400);
  }
  if (!isOneOf(ALLOWED_BUYERS, body.buyerCode)) {
    await logRejection(env.DB, "INVALID_BUYER", platform);
    return jsonResponse(request, { ok: false, error: "INVALID_BUYER" }, 400);
  }
  if (!isOneOf(ALLOWED_GRADES, body.grade)) {
    await logRejection(env.DB, "INVALID_GRADE", platform);
    return jsonResponse(request, { ok: false, error: "INVALID_GRADE" }, 400);
  }
  if (!isOneOf(ALLOWED_INCOTERMS, body.incoterm)) {
    await logRejection(env.DB, "INVALID_INCOTERM", platform);
    return jsonResponse(request, { ok: false, error: "INVALID_INCOTERM" }, 400);
  }
  if (!isOneOf(ALLOWED_PAY_TERMS, body.payTerm)) {
    await logRejection(env.DB, "INVALID_PAY_TERM", platform);
    return jsonResponse(request, { ok: false, error: "INVALID_PAY_TERM" }, 400);
  }
  if (!isFiniteIntInRange(body.priceUsd, 300000, 550000)) {
    await logRejection(env.DB, "INVALID_PRICE", platform);
    return jsonResponse(request, { ok: false, error: "INVALID_PRICE" }, 400);
  }
  if (!isFiniteIntInRange(body.loanPrincipalUsd, 0, 600000)) {
    await logRejection(env.DB, "INVALID_LOAN", platform);
    return jsonResponse(request, { ok: false, error: "INVALID_LOAN" }, 400);
  }
  if (!isFiniteNumInRange(body.elapsedSeconds, 0, 3600)) {
    await logRejection(env.DB, "INVALID_ELAPSED", platform);
    return jsonResponse(request, { ok: false, error: "INVALID_ELAPSED" }, 400);
  }
  const customsChoice = body.customsChoice === 1 || body.customsChoice === true ? 1 : body.customsChoice === 0 || body.customsChoice === false ? 0 : -1;
  const routeChoice = body.routeChoice === 1 || body.routeChoice === true ? 1 : body.routeChoice === 0 || body.routeChoice === false ? 0 : -1;
  if (customsChoice < 0 || routeChoice < 0) {
    await logRejection(env.DB, "INVALID_EVENT_CHOICE", platform);
    return jsonResponse(request, { ok: false, error: "INVALID_EVENT_CHOICE" }, 400);
  }

  const lang = isOneOf(ALLOWED_LANGS, body.lang) ? body.lang : "ZH";

  const decision: R7DecisionInput = {
    preset: body.preset as R7Preset,
    seed: body.seed,
    buyerCode: body.buyerCode as R7Buyer,
    usedBroker: Boolean(body.usedBroker),
    grade: body.grade as R7Grade,
    priceUsd: body.priceUsd,
    incoterm: body.incoterm as R7Incoterm,
    payTerm: body.payTerm as R7PayTerm,
    usedCoFta: Boolean(body.usedCoFta),
    usedMrlLab: Boolean(body.usedMrlLab),
    usedDeepFreeze: Boolean(body.usedDeepFreeze),
    usedFxHedge: Boolean(body.usedFxHedge),
    usedAutoDrive: Boolean(body.usedAutoDrive),
    loanPrincipalUsd: body.loanPrincipalUsd,
    customsChoice: customsChoice as 0 | 1,
    routeChoice: routeChoice as 0 | 1,
    elapsedSeconds: Math.round((body.elapsedSeconds as number) * 1000) / 1000,
  };

  // Reconstruct authoritative market from seed/preset
  const market = createMarket(decision.preset, decision.seed);

  // Check contract negotiation legality
  const legalErr = validateContractLegality(decision, market);
  if (legalErr) {
    await logRejection(env.DB, legalErr, platform);
    return jsonResponse(
      request,
      { ok: false, error: "INVALID_CONTRACT_TERMS", reason: legalErr },
      422
    );
  }

  // Recalculate entire monthly USD P&L on server
  // Official v7 never sent the assist flag. AutoDrive always sends it, even for manual trips.
  // The server chooses one of two fixed schedules, never a deadline supplied by a client.
  if (body.usedAutoDrive !== undefined && typeof body.usedAutoDrive !== "boolean") {
    return jsonResponse(request, { ok: false, error: "INVALID_ASSIST_FLAG" }, 400);
  }
  const erp = calculateAuthoritativeErp(decision, market, body.usedAutoDrive === undefined);

  // Anti-cheat: if client sent summary figures, reject ANY mismatch strictly
  if (body.clientReportedGross !== undefined && body.clientReportedGross !== erp.grossSalesRevenue) {
    await logRejection(env.DB, "TAMPERED_GROSS", platform);
    return jsonResponse(
      request,
      {
        ok: false,
        error: "TAMPERED_NUMBERS",
        field: "grossSalesRevenue",
        expected: erp.grossSalesRevenue,
        received: body.clientReportedGross,
      },
      422
    );
  }
  if (body.clientReportedNetProfit !== undefined && body.clientReportedNetProfit !== erp.netProfit) {
    await logRejection(env.DB, "TAMPERED_NET_PROFIT", platform);
    return jsonResponse(
      request,
      {
        ok: false,
        error: "TAMPERED_NUMBERS",
        field: "netProfit",
        expected: erp.netProfit,
        received: body.clientReportedNetProfit,
      },
      422
    );
  }
  if (body.clientReportedRank !== undefined && body.clientReportedRank !== erp.rankGrade) {
    await logRejection(env.DB, "TAMPERED_RANK", platform);
    return jsonResponse(
      request,
      {
        ok: false,
        error: "TAMPERED_NUMBERS",
        field: "rankGrade",
        expected: erp.rankGrade,
        received: body.clientReportedRank,
      },
      422
    );
  }
  if (body.clientReportedMfnTariff !== undefined && body.clientReportedMfnTariff !== erp.mfnTariffCost) {
    await logRejection(env.DB, "TAMPERED_TARIFF", platform);
    return jsonResponse(
      request,
      {
        ok: false,
        error: "TAMPERED_NUMBERS",
        field: "mfnTariffCost",
        expected: erp.mfnTariffCost,
        received: body.clientReportedMfnTariff,
      },
      422
    );
  }
  if (body.clientReportedLoanInterest !== undefined && body.clientReportedLoanInterest !== erp.loanInterest) {
    await logRejection(env.DB, "TAMPERED_LOAN_INTEREST", platform);
    return jsonResponse(
      request,
      {
        ok: false,
        error: "TAMPERED_NUMBERS",
        field: "loanInterest",
        expected: erp.loanInterest,
        received: body.clientReportedLoanInterest,
      },
      422
    );
  }

  const nowIso = new Date().toISOString();

  // Atomic idempotent write via INSERT OR IGNORE + SELECT
  await env.DB.prepare(
    `INSERT OR IGNORE INTO sessions (
      idempotency_key, session_code, nickname, client_platform, preset, seed,
      buyer_code, used_broker, grade, price_usd, incoterm, pay_term, payment_days,
      used_co_fta, used_mrl_lab, used_deep_freeze, used_fx_hedge, used_auto_drive,
      macro_event, customs_event, customs_choice, route_event, route_choice,
      loan_principal_usd, overdraft_principal_usd, overdraft_count, quality_pct,
      elapsed_seconds, deadline_seconds, driving_late,
      gross_sales_revenue, early_payment_discount, procurement_cost, packing_cost,
      cold_chain_cost, freight_cost, mrl_and_hedge_cost, co_filing_fee, mfn_tariff_cost,
      incident_fees, sla_penalty, quality_claim_deduction, loan_interest, lc_fee,
      overdraft_interest, overdraft_fee, net_profit, net_margin_pct, roe_pct,
      rank_grade, lang, created_at_iso
    ) VALUES (
      ?, ?, ?, ?, ?, ?,
      ?, ?, ?, ?, ?, ?, ?,
      ?, ?, ?, ?, ?,
      ?, ?, ?, ?, ?,
      ?, ?, ?, ?,
      ?, ?, ?,
      ?, ?, ?, ?,
      ?, ?, ?, ?, ?,
      ?, ?, ?, ?, ?,
      ?, ?, ?, ?, ?,
      ?, ?, ?
    )`
  )
    .bind(
      idemKey,
      sessionCode,
      nickRes.value,
      platform,
      decision.preset,
      decision.seed,
      decision.buyerCode,
      decision.usedBroker ? 1 : 0,
      decision.grade,
      decision.priceUsd,
      decision.incoterm,
      decision.payTerm,
      erp.paymentDays,
      decision.usedCoFta ? 1 : 0,
      decision.usedMrlLab ? 1 : 0,
      decision.usedDeepFreeze ? 1 : 0,
      decision.usedFxHedge ? 1 : 0,
      decision.usedAutoDrive ? 1 : 0,
      erp.market.macroEvent,
      erp.market.customsEvent,
      decision.customsChoice,
      erp.market.routeEvent,
      decision.routeChoice,
      decision.loanPrincipalUsd,
      erp.overdraftPrincipalUsd,
      erp.overdraftCount,
      erp.qualityPct,
      decision.elapsedSeconds,
      erp.deadlineSeconds,
      erp.drivingLate ? 1 : 0,
      erp.grossSalesRevenue,
      erp.earlyPaymentDiscount,
      erp.procurementCost,
      erp.packingCost,
      erp.coldChainCost,
      erp.freightCost,
      erp.mrlAndHedgeCost,
      erp.coFilingFee,
      erp.mfnTariffCost,
      erp.incidentFees,
      erp.slaPenalty,
      erp.qualityClaimDeduction,
      erp.loanInterest,
      erp.lcFee,
      erp.overdraftInterest,
      erp.overdraftFee,
      erp.netProfit,
      erp.netMarginPct,
      erp.roePct,
      erp.rankGrade,
      lang,
      nowIso
    )
    .run();

  const saved = await env.DB.prepare("SELECT * FROM sessions WHERE idempotency_key = ?")
    .bind(idemKey)
    .first<Record<string, unknown>>();
  if (!saved) {
    // Possible session_code collision with different idempotency key
    return jsonResponse(request, { ok: false, error: "SESSION_CODE_CONFLICT" }, 409);
  }

  const leaderboardRank = await leaderboardPosition(env.DB, String(saved.nickname));

  const isDuplicate = saved.created_at_iso !== nowIso;
  return jsonResponse(
    request,
    {
      ok: true,
      duplicate: isDuplicate,
      leaderboardRank,
      session: saved,
      verified: erp,
    },
    isDuplicate ? 200 : 201
  );
}

async function handleLedger(request: Request, env: Env): Promise<Response> {
  const url = new URL(request.url);
  const limit = Math.min(100, Math.max(1, parseInt(url.searchParams.get("limit") || "50", 10) || 50));
  const offset = Math.max(0, parseInt(url.searchParams.get("offset") || "0", 10) || 0);
  const rank = url.searchParams.get("rank") || "";
  const platform = url.searchParams.get("platform") || "";
  const q = (url.searchParams.get("q") || "").trim().slice(0, 32);

  const clauses: string[] = [];
  const binds: unknown[] = [];
  if (rank && isOneOf(ALLOWED_RANKS, rank)) {
    clauses.push("rank_grade = ?");
    binds.push(rank);
  }
  if (platform && isOneOf(ALLOWED_PLATFORMS, platform)) {
    clauses.push("client_platform = ?");
    binds.push(platform);
  }
  if (q) {
    clauses.push("(nickname LIKE ? OR session_code LIKE ?)");
    binds.push(`%${q}%`, `%${q}%`);
  }

  const whereSql = clauses.length > 0 ? `WHERE ${clauses.join(" AND ")}` : "";
  const countRow = await env.DB.prepare(`SELECT COUNT(*) AS total FROM sessions ${whereSql}`)
    .bind(...binds)
    .first<{ total: number }>();

  const rows = await env.DB.prepare(
    `SELECT id, session_code, nickname, client_platform, preset, buyer_code, used_broker,
            grade, price_usd, incoterm, pay_term, payment_days, used_co_fta, used_mrl_lab,
            used_deep_freeze, used_fx_hedge, used_auto_drive, driving_late, elapsed_seconds, deadline_seconds,
            gross_sales_revenue, early_payment_discount, procurement_cost, packing_cost,
            cold_chain_cost, freight_cost, mrl_and_hedge_cost, co_filing_fee, mfn_tariff_cost,
            incident_fees, sla_penalty, quality_claim_deduction, loan_interest, lc_fee,
            overdraft_interest, overdraft_fee, net_profit, net_margin_pct, roe_pct,
            rank_grade, lang, created_at_iso
     FROM sessions ${whereSql}
     ORDER BY created_at_iso DESC, id DESC
     LIMIT ? OFFSET ?`
  )
    .bind(...binds, limit, offset)
    .all();

  return jsonResponse(request, {
    ok: true,
    total: countRow?.total ?? 0,
    limit,
    offset,
    items: rows.results || [],
    updatedAtIso: new Date().toISOString(),
  });
}

async function handleLeaderboard(request: Request, env: Env): Promise<Response> {
  const url = new URL(request.url);
  const limit = Math.min(50, Math.max(1, parseInt(url.searchParams.get("limit") || "20", 10) || 20));
  const platform = url.searchParams.get("platform") || "";
  const hasPlat = Boolean(platform && isOneOf(ALLOWED_PLATFORMS, platform));

  const whereSql = hasPlat ? "WHERE client_platform = ?" : "";
  const binds: unknown[] = hasPlat ? [platform, limit] : [limit];

  const rows = await env.DB.prepare(
    `SELECT
        nickname,
        MAX(net_profit) AS best_net_profit,
        ROUND(AVG(net_profit), 0) AS avg_net_profit,
        ROUND(MAX(net_margin_pct), 2) AS best_margin_pct,
        ROUND(MAX(roe_pct), 2) AS best_roe_pct,
        COUNT(*) AS run_count,
        MIN(CASE rank_grade WHEN 'S' THEN 1 WHEN 'A' THEN 2 WHEN 'B' THEN 3 WHEN 'C' THEN 4 WHEN 'D' THEN 5 ELSE 6 END) AS rank_ord,
        MAX(created_at_iso) AS last_run_iso,
        MAX(CASE WHEN used_auto_drive = 1 THEN 1 ELSE 0 END) AS used_auto_drive_ever,
        GROUP_CONCAT(DISTINCT client_platform) AS platforms
     FROM sessions
     ${whereSql}
     GROUP BY nickname
     ORDER BY ${BOARD_ORDER}
     LIMIT ?`
  )
    .bind(...binds)
    .all<Record<string, unknown>>();

  const ordToRank = ["", "S", "A", "B", "C", "D", "F"];
  const items = (rows.results || []).map((r, i) => ({
    position: i + 1,
    nickname: r.nickname,
    bestNetProfit: r.best_net_profit,
    avgNetProfit: r.avg_net_profit,
    bestMarginPct: r.best_margin_pct,
    bestRoePct: r.best_roe_pct,
    runCount: r.run_count,
    bestRank: ordToRank[Number(r.rank_ord) || 6] || "F",
    lastRunIso: r.last_run_iso,
    usedAutoDrive: Boolean(r.used_auto_drive_ever),
    platforms: String(r.platforms || "").split(",").filter(Boolean),
  }));

  return jsonResponse(request, {
    ok: true,
    items,
    updatedAtIso: new Date().toISOString(),
  });
}

async function handleStats(request: Request, env: Env): Promise<Response> {
  const summary = await env.DB.prepare(
    `SELECT
        COUNT(*) AS total_sessions,
        COUNT(DISTINCT nickname) AS unique_players,
        ROUND(AVG(net_profit), 0) AS avg_net_profit,
        MAX(net_profit) AS max_net_profit,
        MIN(net_profit) AS min_net_profit,
        ROUND(AVG(net_margin_pct), 2) AS avg_margin_pct,
        ROUND(AVG(roe_pct), 2) AS avg_roe_pct,
        SUM(CASE WHEN used_co_fta = 1 THEN 1 ELSE 0 END) AS co_adopted_count,
        SUM(CASE WHEN mfn_tariff_cost > 0 THEN 1 ELSE 0 END) AS mfn_hit_count,
        SUM(CASE WHEN driving_late = 1 THEN 1 ELSE 0 END) AS late_count,
        SUM(gross_sales_revenue) AS total_gross_usd,
        SUM(net_profit) AS total_net_usd,
        SUM(mfn_tariff_cost) AS total_mfn_usd,
        SUM(loan_interest + lc_fee + overdraft_interest + overdraft_fee) AS total_fin_cost_usd
     FROM sessions`
  ).first<Record<string, unknown>>();

  const byRank = await env.DB.prepare(
    "SELECT rank_grade AS label, COUNT(*) AS cnt FROM sessions GROUP BY rank_grade"
  ).all();
  const byIncoterm = await env.DB.prepare(
    "SELECT incoterm AS label, COUNT(*) AS cnt, ROUND(AVG(net_profit), 0) AS avg_profit FROM sessions GROUP BY incoterm ORDER BY cnt DESC"
  ).all();
  const byPayTerm = await env.DB.prepare(
    "SELECT pay_term AS label, COUNT(*) AS cnt, ROUND(AVG(net_profit), 0) AS avg_profit FROM sessions GROUP BY pay_term ORDER BY cnt DESC"
  ).all();
  const byPlatform = await env.DB.prepare(
    "SELECT client_platform AS label, COUNT(*) AS cnt FROM sessions GROUP BY client_platform ORDER BY cnt DESC"
  ).all();
  const rejections = await env.DB.prepare(
    "SELECT COUNT(*) AS cnt FROM audit_rejections"
  ).first<{ cnt: number }>();

  return jsonResponse(request, {
    ok: true,
    summary: summary || {},
    byRank: byRank.results || [],
    byIncoterm: byIncoterm.results || [],
    byPayTerm: byPayTerm.results || [],
    byPlatform: byPlatform.results || [],
    rejectedSubmissions: rejections?.cnt ?? 0,
    updatedAtIso: new Date().toISOString(),
  });
}

async function handleDownloadInfo(request: Request, env: Env): Promise<Response> {
  const mRes = await env.ASSETS.fetch(new Request(new URL("/downloads/win64-manifest.json", request.url)));
  if (!mRes.ok) {
    return jsonResponse(request, { ok: false, error: "WIN64_PACKAGE_NOT_READY" }, 404);
  }
  const manifest = (await mRes.json()) as Win64Manifest;
  return jsonResponse(request, {
    ok: true,
    ...manifest,
    downloadUrl: "/api/download/win64",
  });
}

async function handleDownloadWin64(request: Request, env: Env): Promise<Response> {
  const mRes = await env.ASSETS.fetch(new Request(new URL("/downloads/win64-manifest.json", request.url)));
  if (!mRes.ok) {
    return jsonResponse(request, { ok: false, error: "WIN64_PACKAGE_NOT_READY" }, 404);
  }
  const manifest = (await mRes.json()) as Win64Manifest;
  const h = withSecurityHeaders(getCorsHeaders(request));
  const safeName = (manifest.fileName || env.WIN64_ZIP_NAME || "MuaVang-PortTrip-Cloud-Win64.zip").replace(/[^a-zA-Z0-9._\-]/g, "_");
  h.set("Content-Type", "application/zip");
  h.set("Content-Disposition", `attachment; filename="${safeName}"`);
  h.set("Content-Length", String(manifest.totalBytes));
  h.set("X-Content-SHA256", manifest.sha256);
  h.set("Cache-Control", "public, max-age=3600");

  if (request.method === "HEAD") {
    return new Response(null, { status: 200, headers: h });
  }

  const origin = new URL(request.url).origin;
  const { readable, writable } = new TransformStream<Uint8Array, Uint8Array>();

  // Stream each <25 MiB static chunk sequentially without buffering the full ZIP in RAM
  (async () => {
    try {
      for (const part of manifest.parts) {
        const res = await env.ASSETS.fetch(new Request(new URL(part.path, origin)));
        if (!res.ok || !res.body) {
          throw new Error(`Missing part ${part.path}`);
        }
        await res.body.pipeTo(writable, { preventClose: true });
      }
      await writable.close();
    } catch (err) {
      try {
        await writable.abort(err);
      } catch {
        // ignore
      }
    }
  })();

  return new Response(readable, { status: 200, headers: h });
}

async function handleModelInfo(request: Request, env: Env): Promise<Response> {
  const res = await env.ASSETS.fetch(new Request(new URL("/assets/models/model-manifest.json", request.url)));
  if (!res.ok) {
    return jsonResponse(request, { ok: false, error: "MODEL_NOT_READY" }, 404);
  }
  const data = await res.json();
  return jsonResponse(request, { ok: true, ...(data as Record<string, unknown>) });
}

async function handleStreamedWasm(request: Request, env: Env): Promise<Response> {
  const mRes = await env.ASSETS.fetch(new Request(new URL("/game/Build/wasm-manifest.json", request.url)));
  if (!mRes.ok) {
    return env.ASSETS.fetch(request);
  }
  const manifest = (await mRes.json()) as { totalBytes: number; parts: Array<{ path: string; bytes: number }> };
  const h = withSecurityHeaders(getCorsHeaders(request));
  h.set("Content-Type", "application/wasm");
  h.set("Cache-Control", "public, max-age=300, must-revalidate");
  h.set("X-PortTrip-Build", env.APP_VERSION || "r7-cloud-v5");
  if (request.method === "HEAD") {
    h.set("Content-Length", String(manifest.totalBytes));
    return new Response(null, { status: 200, headers: h });
  }
  const origin = new URL(request.url).origin;
  const { readable, writable } = new TransformStream<Uint8Array, Uint8Array>();
  (async () => {
    try {
      for (const part of manifest.parts) {
        const res = await env.ASSETS.fetch(new Request(new URL(part.path, origin)));
        if (!res.ok || !res.body) throw new Error(`Missing wasm part ${part.path}`);
        await res.body.pipeTo(writable, { preventClose: true });
      }
      await writable.close();
    } catch (err) {
      try { await writable.abort(err); } catch {}
    }
  })();
  return new Response(readable, { status: 200, headers: h });
}

async function handleNoCacheHtml(request: Request, env: Env, assetPath: string): Promise<Response> {
  const origin = new URL(request.url).origin;
  const res = await env.ASSETS.fetch(new Request(new URL(assetPath, origin), { method: "GET" }));
  const h = withSecurityHeaders(new Headers(res.headers));
  h.set("Content-Type", "text/html; charset=utf-8");
  h.set("Cache-Control", "no-store, no-cache, must-revalidate, max-age=0");
  h.set("CDN-Cache-Control", "no-store");
  h.set("Pragma", "no-cache");
  h.set("X-PortTrip-Build", env.APP_VERSION || "r7-cloud-v5");
  if (request.method === "HEAD") {
    return new Response(null, { status: res.status, headers: h });
  }
  return new Response(res.body, { status: res.status, headers: h });
}

export default {
  async fetch(request: Request, env: Env): Promise<Response> {
    const url = new URL(request.url);
    const p = url.pathname;

    if (request.method === "OPTIONS" && p.startsWith("/api/")) {
      return new Response(null, { status: 204, headers: withSecurityHeaders(getCorsHeaders(request)) });
    }

    // Serve HTML uncached across ALL query-string variants (?v=..., ?nick=..., ?lang=...)
    if ((p === "/" || p === "/index.html") && (request.method === "GET" || request.method === "HEAD")) {
      return handleNoCacheHtml(request, env, "/index.html");
    }
    if ((p === "/game" || p === "/game/" || p === "/game/index.html") && (request.method === "GET" || request.method === "HEAD")) {
      // Redirect bare /game -> /game/ keeping query string so relative Build/ URLs always resolve cleanly!
      if (p === "/game") {
        const dst = `${url.origin}/game/${url.search}`;
        return new Response(null, {
          status: 302,
          headers: withSecurityHeaders(new Headers({
            Location: dst,
            "Cache-Control": "no-store, no-cache, must-revalidate, max-age=0",
            "CDN-Cache-Control": "no-store",
          })),
        });
      }
      return handleNoCacheHtml(request, env, "/game/index.html");
    }

    if (p.startsWith("/game/Build/") && p.endsWith(".wasm") && (request.method === "GET" || request.method === "HEAD")) {
      return handleStreamedWasm(request, env);
    }

    if (p === "/api/health" && (request.method === "GET" || request.method === "HEAD")) {
      return handleHealth(request, env);
    }
    if (p === "/api/sessions" && request.method === "POST") {
      return handleSubmitSession(request, env);
    }
    if (p === "/api/ledger" && request.method === "GET") {
      return handleLedger(request, env);
    }
    if (p === "/api/leaderboard" && request.method === "GET") {
      return handleLeaderboard(request, env);
    }
    if (p === "/api/stats" && request.method === "GET") {
      return handleStats(request, env);
    }
    if (p === "/api/download/info" && request.method === "GET") {
      return handleDownloadInfo(request, env);
    }
    if (p === "/api/download/win64" && (request.method === "GET" || request.method === "HEAD")) {
      return handleDownloadWin64(request, env);
    }
    if (p === "/api/model/info" && request.method === "GET") {
      return handleModelInfo(request, env);
    }
    if (p.startsWith("/api/")) {
      return jsonResponse(request, { ok: false, error: "NOT_FOUND" }, 404);
    }

    // Fallback to static assets (note: run_worker_first only matches /api/* so normal assets bypass Worker CPU)
    const assetRes = await env.ASSETS.fetch(request);
    return assetRes;
  },
};
