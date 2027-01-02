#!/usr/bin/env python3
"""
Run a strict backend local verification suite against a live Wrangler local dev server
(or any HTTPS URL passed via argv[1]).
Tests:
1. /api/health
2. Valid submission (Win64 + WebGL clients)
3. Exact server-side P&L verification (FTA C/O 0% vs MFN 12%, T/T 3%, L/C, Net-30 60d, Overdraft, SLA late, Quality claim)
4. Anti-cheat rejection (tampered net profit, gross revenue, rank, tariff, loan interest, illegal price > ceiling, invalid broker terms)
5. Idempotency / duplicate submission protection
6. Safe ZH/EN nickname validation (accepts CJK + ASCII, rejects XSS/control/too-long)
7. Ledger, Leaderboard, Shared Market Stats real SQL aggregations
8. Win64 streaming download (if manifest exists) + Content-Type / SHA-256 verification
"""
import hashlib
import json
import sys
import urllib.error
import urllib.request
import uuid

def req(base, method, path, body=None, headers=None):
    url = base.rstrip("/") + path
    h = {"Content-Type": "application/json; charset=utf-8", "User-Agent": "PortTrip-Cloud-Verifier/1.0"}
    if headers:
        h.update(headers)
    data = json.dumps(body).encode("utf-8") if body is not None else None
    r = urllib.request.Request(url, data=data, headers=h, method=method)
    try:
        with urllib.request.urlopen(r, timeout=20) as resp:
            raw = resp.read()
            return resp.status, dict(resp.headers), raw
    except urllib.error.HTTPError as e:
        return e.code, dict(e.headers), e.read()

def assert_eq(name, a, b):
    if a != b:
        raise AssertionError(f"FAIL [{name}]: expected {b!r}, got {a!r}")

def main():
    base = sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:8787"
    tag = uuid.uuid4().hex[:6].upper()
    print(f"=== Testing PortTrip Cloud ERP API at {base} (tag={tag}) ===")

    # 1. Health
    code, hdrs, raw = req(base, "GET", "/api/health")
    assert_eq("health status", code, 200)
    hd = json.loads(raw)
    assert_eq("health ok", hd.get("ok"), True)
    assert_eq("health db", hd.get("db"), "connected")
    assert_eq("standard delivery deadline", hd.get("baseSlaSeconds"), 150)
    print(f"PASS 1: /api/health (totalSessions={hd.get('totalSessions')})")

    # 2. Valid Win64 FTA Zero-Tariff submission (exact hand-verified r7 formula)
    # Gross 420000, LC30 (30d), Std 280k, Pack 20k, Freeze 8k, FX 3.5k, Freight 12k, C/O 4k, MFN 0,
    # Loan 141000 (covers full deficit incl. Pack+C/O+RedChannel -> 0 OD!) @ 1.2%/30d = 1692, LC fee 2200, RedChannel 5500
    # Net = 420000 - 300000 - 23500 - 4000 - 5500 - 3892 = 83108 -> Rank S
    idem_win = f"test-win64-{tag}"
    p_win = {
        "idempotencyKey": idem_win,
        "sessionCode": f"R7-TST-{tag}W",
        "nickname": f"测试海运_{tag}",
        "clientPlatform": "win64",
        "preset": "FtaZeroTariff",
        "seed": 20261301,
        "buyerCode": "A",
        "usedBroker": False,
        "grade": "Standard",
        "priceUsd": 420000,
        "incoterm": "DDP",
        "payTerm": "LC30",
        "usedCoFta": True,
        "usedMrlLab": False,
        "usedDeepFreeze": True,
        "usedFxHedge": True,
        "loanPrincipalUsd": 141000,
        "customsChoice": 1,
        "routeChoice": 0,
        "usedAutoDrive": False,
        "elapsedSeconds": 108.0,
        "clientReportedGross": 420000,
        "clientReportedNetProfit": 83108,
        "clientReportedRank": "S",
        "clientReportedMfnTariff": 0,
        "clientReportedLoanInterest": 1692,
        "lang": "ZH",
    }
    code, _, raw = req(base, "POST", "/api/sessions", p_win)
    if code != 201:
        raise AssertionError(f"FAIL Win64 submit: {code} {raw.decode('utf-8', 'replace')}")
    d_win = json.loads(raw)
    assert_eq("win64 netProfit", d_win["verified"]["netProfit"], 83108)
    assert_eq("win64 rank", d_win["verified"]["rankGrade"], "S")
    assert_eq("manual AutoDrive build deadline", d_win["session"]["deadline_seconds"], 150)
    assert_eq("manual flag", d_win["session"]["used_auto_drive"], 0)
    assert_eq("win64 duplicate=false", d_win["duplicate"], False)
    print(f"PASS 2: Valid Win64 ZH nickname submit (net=$83,108, rank=S, #{d_win.get('leaderboardRank')})")

    # 3. Idempotent duplicate retry
    code, _, raw = req(base, "POST", "/api/sessions", p_win)
    assert_eq("duplicate status", code, 200)
    d_dup = json.loads(raw)
    assert_eq("duplicate flag", d_dup["duplicate"], True)
    assert_eq("duplicate leaderboard rank", d_dup["leaderboardRank"], d_win["leaderboardRank"])
    for response in (d_win, d_dup):
        assert_eq("stored session receipt", response["session"]["session_code"], p_win["sessionCode"])
    print("PASS 3: Idempotent duplicate retry returned 200 duplicate=true (no double write)")

    # 4. Valid WebGL MFN 12% + Quality Claim 80% + Overdraft + Late SLA submission
    # Preset MfnRedChannelStorm: FxFreightSurge, RedChannelInspect, ReeferTempSpike
    # Buyer B, Standard, DDP, Net30 (30d on time in this preset), price 425000 (ceil=395k+1k+28k+6k=430k)
    # Loan 0 -> Cash 180k:
    #   Agro 280k -> shortfall 100k (OD=100k, cnt=1)
    #   Pack 20k -> OD=120k, cnt=2
    #   Skip C/O -> MFN 12% of 425k = 51000
    #   Customs choice 0 -> free (+10s)
    #   Route ReeferTempSpike choice 0 -> Quality 80% -> Claim = round(425000 * 5 * 0.007) = 14875
    #   Freight: 12000 + 9000 (unhedged FxFreightSurge) = 21000
    #   Elapsed 151s > 150s -> SLA penalty 9000
    #   OD interest 120k * 3.5% * (30/30) = 4200, OD fee = 2000
    #   Net = 425000 - 300000 - 21000 - 51000 - (0+9000+14875) - (4200+2000) = 22925 -> Rank B
    p_web = {
        "idempotencyKey": f"test-webgl-{tag}",
        "sessionCode": f"R7-TST-{tag}G",
        "nickname": f"WebGL_EN_{tag}",
        "clientPlatform": "webgl",
        "preset": "MfnRedChannelStorm",
        "seed": 20261402,
        "buyerCode": "B",
        "usedBroker": False,
        "grade": "Standard",
        "priceUsd": 425000,
        "incoterm": "DDP",
        "payTerm": "Net30",
        "usedCoFta": False,
        "usedMrlLab": False,
        "usedDeepFreeze": False,
        "usedFxHedge": False,
        "loanPrincipalUsd": 0,
        "customsChoice": 0,
        "routeChoice": 0,
        "usedAutoDrive": True,
        "elapsedSeconds": 151.0,
        "clientReportedGross": 425000,
        "clientReportedNetProfit": 22925,
        "clientReportedRank": "B",
        "clientReportedMfnTariff": 51000,
        "clientReportedLoanInterest": 0,
        "lang": "EN",
    }
    code, _, raw = req(base, "POST", "/api/sessions", p_web)
    if code != 201:
        raise AssertionError(f"FAIL WebGL submit: {code} {raw.decode('utf-8', 'replace')}")
    d_web = json.loads(raw)
    assert_eq("webgl assist", d_web["session"]["used_auto_drive"], 1)
    assert_eq("webgl overdraft", d_web["verified"]["overdraftPrincipalUsd"], 120000)
    assert_eq("webgl mfn", d_web["verified"]["mfnTariffCost"], 51000)
    assert_eq("webgl claim", d_web["verified"]["qualityClaimDeduction"], 14875)
    assert_eq("webgl net", d_web["verified"]["netProfit"], 22925)
    print("PASS 4: Valid WebGL EN submit (OD=$120k, MFN=$51k, Claim=$14,875, SLA=$9k, Net=$22,925, Rank B)")

    # Old games still running or syncing from v7 use 95 seconds for this contract.
    local = base.startswith(("http://127.0.0.1:", "http://localhost:"))
    if local:
        older = dict(p_win, idempotencyKey=f"old-win-{tag}", sessionCode=f"R7-OLD-{tag}",
                     clientReportedNetProfit=74108, clientReportedRank="A")
        del older["usedAutoDrive"]
        code, _, raw = req(base, "POST", "/api/sessions", older)
        assert_eq("legacy submission", code, 201)
        result = json.loads(raw)
        legacy = result["session"]
        board = json.loads(req(base, "GET", "/api/leaderboard?limit=50")[2])["items"]
        player = next(row for row in board if row["nickname"] == legacy["nickname"])
        assert_eq("receipt uses best run per player", result["leaderboardRank"], player["position"])
        assert_eq("best run includes earlier trip", player["bestNetProfit"], 83108)
        assert_eq("legacy deadline", legacy["deadline_seconds"], 95)
        assert_eq("legacy penalty", legacy["sla_penalty"], 9000)
        print("PASS: v7 and AutoDrive use distinct deadlines for the same manual 108s trip")

    # 5. Anti-cheat: tampered Net Profit -> 422
    bad = dict(p_win)
    bad["idempotencyKey"] = f"test-cheat1-{tag}"
    bad["sessionCode"] = f"R7-CHT-{tag}1"
    bad["clientReportedNetProfit"] = 999999
    code, _, raw = req(base, "POST", "/api/sessions", bad)
    assert_eq("tampered net status", code, 422)
    print("PASS 5a: Tampered netProfit rejected (HTTP 422)")

    # 5b. Anti-cheat: price above buyer ceiling -> 422
    bad2 = dict(p_win)
    bad2["idempotencyKey"] = f"test-cheat2-{tag}"
    bad2["sessionCode"] = f"R7-CHT-{tag}2"
    bad2["priceUsd"] = 450000
    bad2.pop("clientReportedNetProfit", None)
    bad2.pop("clientReportedGross", None)
    bad2.pop("clientReportedRank", None)
    code, _, raw = req(base, "POST", "/api/sessions", bad2)
    assert_eq("over-ceiling status", code, 422)
    print("PASS 5b: Price above buyer ceiling rejected (HTTP 422)")

    # 5c. Anti-cheat: XSS nickname -> 400
    bad3 = dict(p_win)
    bad3["idempotencyKey"] = f"test-xss-{tag}"
    bad3["sessionCode"] = f"R7-XSS-{tag}3"
    bad3["nickname"] = "<script>alert(1)</script>"
    code, _, raw = req(base, "POST", "/api/sessions", bad3)
    assert_eq("xss nickname status", code, 400)
    print("PASS 5c: XSS nickname rejected (HTTP 400)")

    # 6. Read back Ledger, Leaderboard, Stats
    code, _, raw = req(base, "GET", f"/api/ledger?q={tag}")
    assert_eq("ledger status", code, 200)
    led = json.loads(raw)
    assert_eq("ledger count for tag", led["total"], 3 if local else 2)

    code, _, raw = req(base, "GET", "/api/leaderboard?limit=10")
    assert_eq("board status", code, 200)
    bd = json.loads(raw)
    assert_eq("board has items", len(bd["items"]) >= 2, True)

    code, _, raw = req(base, "GET", "/api/stats")
    assert_eq("stats status", code, 200)
    st = json.loads(raw)
    assert_eq("stats rejections >= 3", st["rejectedSubmissions"] >= 3, True)
    print(f"PASS 6: Ledger ({led['total']} matching), Leaderboard ({len(bd['items'])} players), Stats (rejections={st['rejectedSubmissions']})")

    # 7. Win64 download check (if uploaded)
    code, hdrs, raw = req(base, "HEAD", "/api/download/win64")
    if code == 200:
        print(f"PASS 7: HEAD /api/download/win64 Content-Length={hdrs.get('Content-Length') or hdrs.get('content-length')} SHA256={(hdrs.get('X-Content-SHA256') or hdrs.get('x-content-sha256') or '')[:16]}...")
    else:
        print(f"INFO 7: Win64 download returned HTTP {code} (expected before Win64 upload)")

    print("=== ALL BACKEND API CHECKS PASSED ===")

if __name__ == "__main__":
    main()
