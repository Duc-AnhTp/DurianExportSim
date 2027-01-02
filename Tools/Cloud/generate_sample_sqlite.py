#!/usr/bin/env python3
"""
Generate a clean sample SQLite database strictly matching cloud/schema.sql.
Contains 0 PII, strictly labeled synthetic reference records for local grading/inspection.
"""
import os
import sqlite3
from datetime import datetime, timezone

def main():
    root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    schema_path = os.path.join(root, "cloud", "schema.sql")
    out_dir = os.path.join(root, "cloud", "sample")
    os.makedirs(out_dir, exist_ok=True)
    db_path = os.path.join(out_dir, "porttrip-cloud-sample.sqlite")
    if os.path.exists(db_path):
        os.remove(db_path)

    with open(schema_path, "r", encoding="utf-8") as sf:
        schema_sql = sf.read()

    conn = sqlite3.connect(db_path)
    conn.executescript(schema_sql)

    now = datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
    # Clean schema-only + 1 verified reference showcase row (FTA Zero-Tariff Preset)
    conn.execute(
        """
        INSERT INTO sessions (
          idempotency_key, session_code, nickname, client_platform, preset, seed,
          buyer_code, used_broker, grade, price_usd, incoterm, pay_term, payment_days,
          used_co_fta, used_mrl_lab, used_deep_freeze, used_fx_hedge,
          macro_event, customs_event, customs_choice, route_event, route_choice,
          loan_principal_usd, overdraft_principal_usd, overdraft_count, quality_pct,
          elapsed_seconds, deadline_seconds, driving_late,
          gross_sales_revenue, early_payment_discount, procurement_cost, packing_cost,
          cold_chain_cost, freight_cost, mrl_and_hedge_cost, co_filing_fee, mfn_tariff_cost,
          incident_fees, sla_penalty, quality_claim_deduction, loan_interest, lc_fee,
          overdraft_interest, overdraft_fee, net_profit, net_margin_pct, roe_pct,
          rank_grade, lang, created_at_iso
        ) VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)
        """,
        (
            "sample:R7-SAMPLE-FTA1", "R7-SAMPLE-FTA1", "SampleTrader", "api", "FtaZeroTariff", 20261301,
            "A", 0, "Standard", 420000, "DDP", "LC30", 30,
            1, 0, 1, 1,
            "CoScrutinyMfn12", "RedChannelInspect", 1, "None", 0,
            141000, 0, 0, 100,
            62.5, 150.0, 0,
            420000, 0, 280000, 20000,
            8000, 12000, 3500, 4000, 0,
            5500, 0, 0, 1692, 2200,
            0, 0, 83108, 19.79, 46.17,
            "S", "ZH", now
        ),
    )
    conn.commit()
    cnt = conn.execute("SELECT COUNT(*) FROM sessions").fetchone()[0]
    conn.close()
    print(f"WROTE {db_path}: rows={cnt} bytes={os.path.getsize(db_path)}")

if __name__ == "__main__":
    main()
