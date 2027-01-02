import { DotNetRandom, roundAwayFromZero } from "./rng";

export const R7_CONST = {
  OWN_EQUITY_USD: 180000,
  STANDARD_AGRO_COST: 280000,
  PREMIUM_AGRO_COST: 310000,
  PACKING_COST: 20000,
  MRL_LAB_COST: 6000,
  DEEP_FREEZE_COST: 8000,
  FX_HEDGE_COST: 3500,
  CO_FILING_COST: 4000,
  OCEAN_FREIGHT_COST: 12000,
  FX_SURCHARGE_UNHEDGED: 9000,
  ORCHARD_STORM_ADD: 15000,
  HOLIDAY_RUSH_CEILING_BONUS: 22000,

  RED_CHANNEL_OVERTIME_COST: 5500,
  COLD_CERT_EXPRESS_COST: 4000,
  NITROGEN_EMERGENCY_COST: 7000,
  PORT_FAST_TRACK_COST: 6000,
  MRL_RETEST_FINE_COST: 9000,

  TT_DISCOUNT_RATE: 0.03,
  MFN_TARIFF_RATE: 0.12,
  STANDARD_LOAN_RATE_30D: 0.018,
  LC_LOAN_RATE_30D: 0.012,
  LC_FEE_USD: 2200,
  OVERDRAFT_RATE_30D: 0.035,
  OVERDRAFT_ARRANGEMENT_FEE: 2000,
  SLA_LATE_PENALTY_USD: 9000,

  BASE_SLA_SECONDS: 150.0,
  HOLIDAY_RUSH_SLA_MULTIPLIER: 0.8,

  MIN_OFFER_USD: 380000,
  MAX_OFFER_USD: 455000,

  BROKER_STANDARD_PRICE: 355000,
  BROKER_PREMIUM_PRICE: 380000,
} as const;

export type R7Preset = "RandomMarket" | "FtaZeroTariff" | "MfnRedChannelStorm" | "Net30LateCashCrunch";
export type R7Buyer = "A" | "B" | "BROKER";
export type R7Grade = "Standard" | "Premium";
export type R7Incoterm = "FOB" | "CIF" | "DDP";
export type R7PayTerm = "TTSight" | "LC30" | "Net30";
export type R7BuyerDemand = "StandardOnly" | "PremiumOnly" | "Both";
export type R7MacroEvent = "None" | "CoScrutinyMfn12" | "MrlResidueTight" | "FxFreightSurge" | "OrchardStorm" | "HolidayRush";
export type R7CustomsEvent = "None" | "RedChannelInspect" | "ExtraColdCert";
export type R7RouteEvent = "None" | "ReeferTempSpike" | "PortCongestion";

export interface R7MarketSnapshot {
  preset: R7Preset;
  seed: number;
  demandA: R7BuyerDemand;
  demandB: R7BuyerDemand;
  hiddenPayA: "OnTimeDay30" | "LateDay60";
  hiddenPayB: "OnTimeDay30" | "LateDay60";
  macroEvent: R7MacroEvent;
  customsEvent: R7CustomsEvent;
  routeEvent: R7RouteEvent;
}

export interface R7DecisionInput {
  preset: R7Preset;
  seed: number;
  buyerCode: R7Buyer;
  usedBroker: boolean;
  grade: R7Grade;
  priceUsd: number;
  incoterm: R7Incoterm;
  payTerm: R7PayTerm;
  usedCoFta: boolean;
  usedMrlLab: boolean;
  usedDeepFreeze: boolean;
  usedFxHedge: boolean;
  usedAutoDrive?: boolean; // Optional for backward compatibility with older clients (defaults false)
  loanPrincipalUsd: number;
  customsChoice: 0 | 1; // 0 = wait free, 1 = pay overtime/express
  routeChoice: 0 | 1;   // 0 = none/immune/wait/skip, 1 = pay nitrogen/fast-track
  elapsedSeconds: number;
}

export interface R7ServerErpResult {
  market: R7MarketSnapshot;
  paymentDays: number;
  deadlineSeconds: number;
  drivingLate: boolean;
  qualityPct: number;
  overdraftPrincipalUsd: number;
  overdraftCount: number;
  grossSalesRevenue: number;
  earlyPaymentDiscount: number;
  procurementCost: number;
  packingCost: number;
  coldChainCost: number;
  freightCost: number;
  mrlAndHedgeCost: number;
  coFilingFee: number;
  mfnTariffCost: number;
  incidentFees: number;
  slaPenalty: number;
  qualityClaimDeduction: number;
  loanInterest: number;
  lcFee: number;
  overdraftInterest: number;
  overdraftFee: number;
  netProfit: number;
  netMarginPct: number;
  roePct: number;
  rankGrade: "S" | "A" | "B" | "C" | "D" | "F";
}

const DEMAND_MAP: R7BuyerDemand[] = ["StandardOnly", "PremiumOnly", "Both"];
const MACRO_MAP: R7MacroEvent[] = [
  "None",
  "CoScrutinyMfn12",
  "MrlResidueTight",
  "FxFreightSurge",
  "OrchardStorm",
  "HolidayRush",
];

/**
 * Recreates the exact R7MarketSnapshot matching PortTripR7Economy.CreateMarket(preset, seed).
 */
export function createMarket(preset: R7Preset, seed: number): R7MarketSnapshot {
  const rng = new DotNetRandom(seed);
  if (preset === "FtaZeroTariff") {
    return {
      preset,
      seed,
      demandA: "Both",
      demandB: "Both",
      hiddenPayA: "OnTimeDay30",
      hiddenPayB: "OnTimeDay30",
      macroEvent: "CoScrutinyMfn12",
      customsEvent: "RedChannelInspect",
      routeEvent: "None",
    };
  }
  if (preset === "MfnRedChannelStorm") {
    return {
      preset,
      seed,
      demandA: "Both",
      demandB: "Both",
      hiddenPayA: "OnTimeDay30",
      hiddenPayB: "OnTimeDay30",
      macroEvent: "FxFreightSurge",
      customsEvent: "RedChannelInspect",
      routeEvent: "ReeferTempSpike",
    };
  }
  if (preset === "Net30LateCashCrunch") {
    return {
      preset,
      seed,
      demandA: "Both",
      demandB: "Both",
      hiddenPayA: "LateDay60",
      hiddenPayB: "LateDay60",
      macroEvent: "MrlResidueTight",
      customsEvent: "ExtraColdCert",
      routeEvent: "PortCongestion",
    };
  }
  const dA = DEMAND_MAP[rng.nextRange(0, 3)] ?? "Both";
  const dB = DEMAND_MAP[rng.nextRange(0, 3)] ?? "Both";
  const hA = rng.nextRange(0, 100) < 65 ? "OnTimeDay30" : "LateDay60";
  const hB = rng.nextRange(0, 100) < 65 ? "OnTimeDay30" : "LateDay60";
  const macro = MACRO_MAP[rng.nextRange(1, 6)] ?? "CoScrutinyMfn12";
  const customs: R7CustomsEvent = rng.nextRange(0, 2) === 0 ? "RedChannelInspect" : "ExtraColdCert";
  const route: R7RouteEvent = rng.nextRange(0, 3) === 0 ? "None" : (rng.nextRange(0, 2) === 0 ? "ReeferTempSpike" : "PortCongestion");
  return {
    preset: "RandomMarket",
    seed,
    demandA: dA,
    demandB: dB,
    hiddenPayA: hA,
    hiddenPayB: hB,
    macroEvent: macro,
    customsEvent: customs,
    routeEvent: route,
  };
}

export function buyerAcceptsGrade(market: R7MarketSnapshot, buyer: R7Buyer, grade: R7Grade): boolean {
  if (buyer === "BROKER") return true;
  const d = buyer === "A" ? market.demandA : market.demandB;
  if (d === "Both") return true;
  return (d === "StandardOnly" && grade === "Standard") || (d === "PremiumOnly" && grade === "Premium");
}

export function getBuyerCeilingUsd(
  market: R7MarketSnapshot,
  buyer: R7Buyer,
  grade: R7Grade,
  incoterm: R7Incoterm,
  payTerm: R7PayTerm
): number {
  let c = grade === "Premium" ? 422000 : 395000;
  c += buyer === "A" ? 3000 : 1000;

  if (incoterm === "CIF") c += 14000;
  else if (incoterm === "DDP") c += 28000;

  if (payTerm === "TTSight") c -= 6000;
  else if (payTerm === "Net30") c += 6000;

  const holidayBonus = market.macroEvent === "HolidayRush" ? R7_CONST.HOLIDAY_RUSH_CEILING_BONUS : 0;
  c += holidayBonus;

  const maxCap = R7_CONST.MAX_OFFER_USD + holidayBonus;
  if (c < R7_CONST.MIN_OFFER_USD) c = R7_CONST.MIN_OFFER_USD;
  if (c > maxCap) c = maxCap;
  return c;
}

export function getSlaDeadlineSeconds(market: R7MarketSnapshot, legacyV7 = false): number {
  const base = legacyV7 ? 95 : R7_CONST.BASE_SLA_SECONDS;
  return base * (market.macroEvent === "HolidayRush" ? R7_CONST.HOLIDAY_RUSH_SLA_MULTIPLIER : 1.0);
}

export function getProcurementCost(grade: R7Grade, market: R7MarketSnapshot): number {
  const base = grade === "Premium" ? R7_CONST.PREMIUM_AGRO_COST : R7_CONST.STANDARD_AGRO_COST;
  return base + (market.macroEvent === "OrchardStorm" ? R7_CONST.ORCHARD_STORM_ADD : 0);
}

export function calculateInterest(principal: number, ratePer30Days: number, days: number): number {
  if (principal <= 0 || days <= 0 || ratePer30Days <= 0) return 0;
  return roundAwayFromZero(principal * ratePer30Days * (days / 30.0));
}

export function validateContractLegality(input: R7DecisionInput, market: R7MarketSnapshot): string | null {
  if (input.usedBroker || input.buyerCode === "BROKER") {
    if (!input.usedBroker || input.buyerCode !== "BROKER") return "BROKER_FLAG_MISMATCH";
    if (input.grade !== "Standard" || input.incoterm !== "FOB" || input.payTerm !== "TTSight") {
      return "BROKER_TERMS_INVALID";
    }
    if (input.priceUsd !== R7_CONST.BROKER_STANDARD_PRICE) return "BROKER_PRICE_INVALID";
    return null;
  }

  if (!buyerAcceptsGrade(market, input.buyerCode, input.grade)) {
    return "BUYER_GRADE_REJECTED";
  }

  const holidayBonus = market.macroEvent === "HolidayRush" ? R7_CONST.HOLIDAY_RUSH_CEILING_BONUS : 0;
  if (input.priceUsd < R7_CONST.MIN_OFFER_USD || input.priceUsd > R7_CONST.MAX_OFFER_USD + holidayBonus) {
    return "PRICE_OUT_OF_BOUNDS";
  }

  const ceil = getBuyerCeilingUsd(market, input.buyerCode, input.grade, input.incoterm, input.payTerm);
  if (input.priceUsd > ceil) {
    return "PRICE_ABOVE_BUYER_CEILING";
  }
  return null;
}

/**
 * Replays exact cash flow & overdraft rules and computes the authoritative
 * monthly USD ERP P&L matching PortTripR7Economy.BuildErpBreakdown + PortTripR7App.
 */
export function calculateAuthoritativeErp(input: R7DecisionInput, market: R7MarketSnapshot, legacyV7 = false): R7ServerErpResult {
  let cash = R7_CONST.OWN_EQUITY_USD + input.loanPrincipalUsd;
  let overdraftPrincipal = 0;
  let overdraftCount = 0;
  let incidentFees = 0;
  let qualityPct = 100;

  const spend = (amt: number) => {
    if (amt <= 0) return;
    if (cash >= amt) {
      cash -= amt;
    } else {
      overdraftPrincipal += amt - cash;
      cash = 0;
      overdraftCount++;
    }
  };

  // Bank hub optional protections
  if (input.usedDeepFreeze) spend(R7_CONST.DEEP_FREEZE_COST);
  if (input.usedFxHedge) spend(R7_CONST.FX_HEDGE_COST);

  // Agro procurement
  const procCost = getProcurementCost(input.grade, market);
  spend(procCost);

  // Packing & QC
  if (input.usedMrlLab) spend(R7_CONST.MRL_LAB_COST);
  spend(R7_CONST.PACKING_COST);

  // Customs & C/O
  if (input.usedCoFta) spend(R7_CONST.CO_FILING_COST);
  if (market.macroEvent === "MrlResidueTight" && !input.usedMrlLab) {
    incidentFees += R7_CONST.MRL_RETEST_FINE_COST;
    spend(R7_CONST.MRL_RETEST_FINE_COST);
  }

  // Customs event choice
  if (market.customsEvent === "RedChannelInspect" && input.customsChoice === 1) {
    incidentFees += R7_CONST.RED_CHANNEL_OVERTIME_COST;
    spend(R7_CONST.RED_CHANNEL_OVERTIME_COST);
  } else if (market.customsEvent === "ExtraColdCert" && input.customsChoice === 1) {
    incidentFees += R7_CONST.COLD_CERT_EXPRESS_COST;
    spend(R7_CONST.COLD_CERT_EXPRESS_COST);
  }

  // En-route event choice
  if (market.routeEvent === "ReeferTempSpike" && !input.usedDeepFreeze) {
    if (input.routeChoice === 1) {
      incidentFees += R7_CONST.NITROGEN_EMERGENCY_COST;
      spend(R7_CONST.NITROGEN_EMERGENCY_COST);
    } else {
      qualityPct = 80;
    }
  } else if (market.routeEvent === "PortCongestion" && input.routeChoice === 1) {
    incidentFees += R7_CONST.PORT_FAST_TRACK_COST;
    spend(R7_CONST.PORT_FAST_TRACK_COST);
  }

  const deadlineSeconds = getSlaDeadlineSeconds(market, legacyV7);
  const drivingLate = input.elapsedSeconds > deadlineSeconds;

  const isLateNet30 = input.buyerCode === "B" ? market.hiddenPayB === "LateDay60" : market.hiddenPayA === "LateDay60";
  const paymentDays = input.usedBroker
    ? 10
    : input.payTerm === "TTSight"
      ? 10
      : input.payTerm === "LC30"
        ? 30
        : isLateNet30
          ? 60
          : 30;

  const gross = input.priceUsd;
  const earlyPaymentDiscount = input.payTerm === "TTSight" ? roundAwayFromZero(gross * R7_CONST.TT_DISCOUNT_RATE) : 0;
  const packingCost = R7_CONST.PACKING_COST;
  const coldChainCost = input.usedDeepFreeze ? R7_CONST.DEEP_FREEZE_COST : 0;

  let freightCost = 0;
  if (input.incoterm === "CIF" || input.incoterm === "DDP") {
    freightCost += R7_CONST.OCEAN_FREIGHT_COST;
    if (market.macroEvent === "FxFreightSurge" && !input.usedFxHedge) {
      freightCost += R7_CONST.FX_SURCHARGE_UNHEDGED;
    }
  }

  const mrlAndHedgeCost = (input.usedMrlLab ? R7_CONST.MRL_LAB_COST : 0) + (input.usedFxHedge ? R7_CONST.FX_HEDGE_COST : 0);
  const coFilingFee = input.usedCoFta ? R7_CONST.CO_FILING_COST : 0;
  const mfnTariffCost = input.incoterm === "DDP" && !input.usedCoFta ? roundAwayFromZero(gross * R7_CONST.MFN_TARIFF_RATE) : 0;
  const slaPenalty = drivingLate ? R7_CONST.SLA_LATE_PENALTY_USD : 0;

  const qClamped = Math.max(40, Math.min(100, qualityPct));
  const qualityClaimDeduction = qClamped < 85 ? roundAwayFromZero(gross * ((85 - qClamped) * 0.007)) : 0;

  const loanRate = input.payTerm === "LC30" ? R7_CONST.LC_LOAN_RATE_30D : R7_CONST.STANDARD_LOAN_RATE_30D;
  const loanInterest = calculateInterest(input.loanPrincipalUsd, loanRate, paymentDays);
  const lcFee = input.payTerm === "LC30" ? R7_CONST.LC_FEE_USD : 0;
  const overdraftInterest = calculateInterest(overdraftPrincipal, R7_CONST.OVERDRAFT_RATE_30D, paymentDays);
  const overdraftFee = overdraftPrincipal > 0 ? R7_CONST.OVERDRAFT_ARRANGEMENT_FEE : 0;

  const netProfit =
    gross -
    earlyPaymentDiscount -
    (procCost + packingCost) -
    (coldChainCost + freightCost + mrlAndHedgeCost) -
    (coFilingFee + mfnTariffCost) -
    (incidentFees + slaPenalty + qualityClaimDeduction) -
    (loanInterest + lcFee + overdraftInterest + overdraftFee);

  const netMarginPct = gross > 0 ? Math.round((netProfit * 10000) / gross) / 100 : 0;
  const roePct = Math.round((netProfit * 10000) / R7_CONST.OWN_EQUITY_USD) / 100;
  const rankGrade =
    netProfit >= 75000 ? "S" :
    netProfit >= 45000 ? "A" :
    netProfit >= 20000 ? "B" :
    netProfit >= 0 ? "C" :
    netProfit >= -30000 ? "D" : "F";

  return {
    market,
    paymentDays,
    deadlineSeconds,
    drivingLate,
    qualityPct: qClamped,
    overdraftPrincipalUsd: overdraftPrincipal,
    overdraftCount,
    grossSalesRevenue: gross,
    earlyPaymentDiscount,
    procurementCost: procCost,
    packingCost,
    coldChainCost,
    freightCost,
    mrlAndHedgeCost,
    coFilingFee,
    mfnTariffCost,
    incidentFees,
    slaPenalty,
    qualityClaimDeduction,
    loanInterest,
    lcFee,
    overdraftInterest,
    overdraftFee,
    netProfit,
    netMarginPct,
    roePct,
    rankGrade,
  };
}
