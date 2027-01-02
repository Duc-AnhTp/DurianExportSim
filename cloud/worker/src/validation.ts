export const ALLOWED_PRESETS = [
  "RandomMarket",
  "FtaZeroTariff",
  "MfnRedChannelStorm",
  "Net30LateCashCrunch",
] as const;

export const ALLOWED_BUYERS = ["A", "B", "BROKER"] as const;
export const ALLOWED_GRADES = ["Standard", "Premium"] as const;
export const ALLOWED_INCOTERMS = ["FOB", "CIF", "DDP"] as const;
export const ALLOWED_PAY_TERMS = ["TTSight", "LC30", "Net30"] as const;
export const ALLOWED_PLATFORMS = ["win64", "webgl", "api"] as const;
export const ALLOWED_LANGS = ["ZH", "EN"] as const;
export const ALLOWED_RANKS = ["S", "A", "B", "C", "D", "F"] as const;

// Allowed nickname characters: Latin/digits, CJK Unified Ideographs, space, _, -, dot/middle-dot
const NICK_REGEX = /^[\p{Script=Han}a-zA-Z0-9 _\-·.]{1,24}$/u;
const IDEM_REGEX = /^[a-zA-Z0-9_\-:.]{8,96}$/;
const SESSION_CODE_REGEX = /^[a-zA-Z0-9_\-]{6,40}$/;

export function sanitizeNickname(raw: unknown): { ok: true; value: string } | { ok: false; error: string } {
  if (typeof raw !== "string") {
    return { ok: false, error: "NICKNAME_REQUIRED" };
  }
  const normalized = raw.normalize("NFKC").replace(/\s+/g, " ").trim();
  if (normalized.length < 1 || normalized.length > 24) {
    return { ok: false, error: "NICKNAME_LENGTH" };
  }
  if (!NICK_REGEX.test(normalized)) {
    return { ok: false, error: "NICKNAME_CHARS" };
  }
  return { ok: true, value: normalized };
}

export function validateIdempotencyKey(raw: unknown): string | null {
  if (typeof raw !== "string") return null;
  const s = raw.trim();
  return IDEM_REGEX.test(s) ? s : null;
}

export function validateSessionCode(raw: unknown): string | null {
  if (typeof raw !== "string") return null;
  const s = raw.trim();
  return SESSION_CODE_REGEX.test(s) ? s : null;
}

export async function sha256Hex(input: string): Promise<string> {
  const data = new TextEncoder().encode(input);
  const digest = await crypto.subtle.digest("SHA-256", data);
  const arr = new Uint8Array(digest);
  let hex = "";
  for (let i = 0; i < arr.length; i++) {
    hex += arr[i].toString(16).padStart(2, "0");
  }
  return hex;
}

export function isOneOf<T extends readonly string[]>(arr: T, val: unknown): val is T[number] {
  return typeof val === "string" && (arr as readonly string[]).includes(val);
}

export function isFiniteIntInRange(val: unknown, min: number, max: number): val is number {
  return typeof val === "number" && Number.isInteger(val) && val >= min && val <= max;
}

export function isFiniteNumInRange(val: unknown, min: number, max: number): val is number {
  return typeof val === "number" && Number.isFinite(val) && val >= min && val <= max;
}
