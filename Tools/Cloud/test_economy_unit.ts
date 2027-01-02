// Run directly with Node v26+: node Tools/Cloud/test_economy_unit.ts
import assert from "node:assert/strict";
import {
  calculateAuthoritativeErp,
  createMarket,
  getBuyerCeilingUsd,
  validateContractLegality,
  type R7DecisionInput,
} from "../../cloud/worker/src/economy.ts";
import { sanitizeNickname, validateIdempotencyKey } from "../../cloud/worker/src/validation.ts";

// 1. FTA Zero-Tariff, full loan covering all expenses (0 overdraft)
{
  const m = createMarket("FtaZeroTariff", 20261301);
  const d: R7DecisionInput = {
    preset: "FtaZeroTariff", seed: 20261301, buyerCode: "A", usedBroker: false,
    grade: "Standard", priceUsd: 420000, incoterm: "DDP", payTerm: "LC30",
    usedCoFta: true, usedMrlLab: false, usedDeepFreeze: true, usedFxHedge: true,
    loanPrincipalUsd: 141000, customsChoice: 1, routeChoice: 0, elapsedSeconds: 62.5,
  };
  assert.equal(validateContractLegality(d, m), null);
  const e = calculateAuthoritativeErp(d, m);
  assert.equal(e.overdraftPrincipalUsd, 0);
  assert.equal(e.mfnTariffCost, 0);
  assert.equal(e.loanInterest, 1692);
  assert.equal(e.lcFee, 2200);
  assert.equal(e.netProfit, 83108);
  assert.equal(e.rankGrade, "S");
  console.log("PASS 1: FTA Zero-Tariff full loan (net=$83,108, S)");
}

// 2. FTA Zero-Tariff, minimum procurement-only loan (triggers Pack+C/O+RedChannel overdraft)
{
  const m = createMarket("FtaZeroTariff", 20261301);
  const d: R7DecisionInput = {
    preset: "FtaZeroTariff", seed: 20261301, buyerCode: "A", usedBroker: false,
    grade: "Standard", priceUsd: 420000, incoterm: "DDP", payTerm: "LC30",
    usedCoFta: true, usedMrlLab: false, usedDeepFreeze: true, usedFxHedge: true,
    loanPrincipalUsd: 111500, customsChoice: 1, routeChoice: 0, elapsedSeconds: 62.5,
  };
  const e = calculateAuthoritativeErp(d, m);
  assert.equal(e.overdraftPrincipalUsd, 29500);
  assert.equal(e.overdraftInterest, 1033);
  assert.equal(e.overdraftFee, 2000);
  assert.equal(e.netProfit, 80429);
  console.log("PASS 2: FTA min loan overdraft replay (OD=$29,500, net=$80,429, S)");
}

// 3. MFN 12% + FxFreightSurge unhedged + ReeferTempSpike ignored (80% quality claim) + Late SLA
{
  const m = createMarket("MfnRedChannelStorm", 20261402);
  const d: R7DecisionInput = {
    preset: "MfnRedChannelStorm", seed: 20261402, buyerCode: "B", usedBroker: false,
    grade: "Standard", priceUsd: 425000, incoterm: "DDP", payTerm: "Net30",
    usedCoFta: false, usedMrlLab: false, usedDeepFreeze: false, usedFxHedge: false,
    loanPrincipalUsd: 0, customsChoice: 0, routeChoice: 0, elapsedSeconds: 151,
  };
  assert.equal(validateContractLegality(d, m), null);
  const e = calculateAuthoritativeErp(d, m);
  assert.equal(e.freightCost, 21000);
  assert.equal(e.mfnTariffCost, 51000);
  assert.equal(e.qualityPct, 80);
  assert.equal(e.qualityClaimDeduction, 14875);
  assert.equal(e.slaPenalty, 9000);
  assert.equal(e.overdraftPrincipalUsd, 120000);
  assert.equal(e.overdraftInterest, 4200);
  assert.equal(e.netProfit, 22925);
  assert.equal(e.rankGrade, "B");
  console.log("PASS 3: MFN+Storm+Claim+Late+OD (net=$22,925, B)");
}

// 4. Net30 Late Day-60 Cash Crunch + MRL fine (no lab test) + ExtraColdCert express + PortCongestion fast-track
{
  const m = createMarket("Net30LateCashCrunch", 20261503);
  const d: R7DecisionInput = {
    preset: "Net30LateCashCrunch", seed: 20261503, buyerCode: "A", usedBroker: false,
    grade: "Premium", priceUsd: 455000, incoterm: "DDP", payTerm: "Net30",
    usedCoFta: true, usedMrlLab: false, usedDeepFreeze: true, usedFxHedge: false,
    loanPrincipalUsd: 160000, customsChoice: 1, routeChoice: 1, elapsedSeconds: 78,
  };
  const e = calculateAuthoritativeErp(d, m);
  assert.equal(e.paymentDays, 60);
  assert.equal(e.incidentFees, 9000 + 4000 + 6000);
  assert.equal(e.loanInterest, Math.round(160000 * 0.018 * 2));
  assert.equal(e.overdraftPrincipalUsd, 21000);
  assert.equal(e.overdraftInterest, Math.round(21000 * 0.035 * 2));
  console.log(`PASS 4: Net30 60d cash crunch (payDays=60, inc=${e.incidentFees}, net=$${e.netProfit}, ${e.rankGrade})`);
}

// 5. Emergency Broker fallback validation
{
  const m = createMarket("RandomMarket", 424242);
  const d: R7DecisionInput = {
    preset: "RandomMarket", seed: 424242, buyerCode: "BROKER", usedBroker: true,
    grade: "Standard", priceUsd: 355000, incoterm: "FOB", payTerm: "TTSight",
    usedCoFta: false, usedMrlLab: false, usedDeepFreeze: false, usedFxHedge: false,
    loanPrincipalUsd: 120000, customsChoice: 0, routeChoice: 0, elapsedSeconds: 70,
  };
  assert.equal(validateContractLegality(d, m), null);
  const e = calculateAuthoritativeErp(d, m);
  assert.equal(e.earlyPaymentDiscount, 10650);
  assert.equal(e.paymentDays, 10);
  // Broker with wrong price MUST fail!
  assert.equal(validateContractLegality({ ...d, priceUsd: 400000 }, m), "BROKER_PRICE_INVALID");
  console.log(`PASS 5: Emergency Broker valid & tampered price rejected (net=$${e.netProfit})`);
}

// 6. Nickname & Idempotency validation
assert.equal(sanitizeNickname("  测试_Port 01  ").ok, true);
assert.equal(sanitizeNickname("Nguyễn").ok, false); // pure ZH/EN/ASCII allowed by r7 regex
assert.equal(sanitizeNickname("<script>").ok, false);
assert.equal(sanitizeNickname("A".repeat(25)).ok, false);
assert.equal(validateIdempotencyKey("r7:R7-20261228-ABCD:12345:deadbeef") !== null, true);
assert.equal(validateIdempotencyKey("bad key!") === null, true);
console.log("PASS 6: Nickname & idempotency validator checks");

// 7. RandomMarket seed determinism & ceiling check
const rm1 = createMarket("RandomMarket", 20261228);
const rm2 = createMarket("RandomMarket", 20261228);
assert.deepEqual(rm1, rm2);
const ceilA = getBuyerCeilingUsd(rm1, "A", "Premium", "DDP", "Net30");
assert.ok(ceilA >= 380000 && ceilA <= 477000);
console.log(`PASS 7: RandomMarket deterministic seed (macro=${rm1.macroEvent}, ceilA=$${ceilA})`);
// A 1ms overrun is the smallest distinguishable delay on the wire.
{
  const m = createMarket("FtaZeroTariff", 20261301);
  const input: R7DecisionInput = {
    preset: m.preset, seed: m.seed, buyerCode: "A", usedBroker: false,
    grade: "Standard", priceUsd: 420000, incoterm: "DDP", payTerm: "LC30",
    usedCoFta: true, usedMrlLab: false, usedDeepFreeze: true, usedFxHedge: true,
    loanPrincipalUsd: 141000, customsChoice: 1, routeChoice: 0, elapsedSeconds: 0,
  };
  for (const [macroEvent, limit] of [["None", 150], ["HolidayRush", 120]] as const) {
    for (const usedAutoDrive of [false, true]) {
      for (const elapsedSeconds of [108, 113.3, limit, limit + 0.001]) {
        const e = calculateAuthoritativeErp({ ...input, usedAutoDrive, elapsedSeconds }, { ...m, macroEvent });
        assert.equal(e.deadlineSeconds, limit);
        assert.equal(e.drivingLate, elapsedSeconds > limit);
        assert.equal(e.slaPenalty, elapsedSeconds > limit ? 9000 : 0);
      }
    }
  }
  console.log("PASS 8: normal and holiday deadlines, both controls, exact and 1ms late");
}
console.log("=== ALL UNIT ECONOMY & VALIDATION TESTS PASSED ===");
