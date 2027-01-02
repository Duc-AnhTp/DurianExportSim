/**
 * Exact 1:1 port of .NET System.Random (CompatPrng / Knuth subtractive generator)
 * so Cloudflare Worker reproduces the exact same R7MarketSnapshot for any seed
 * used by Unity Mono / IL2CPP (2022.3).
 */
export class DotNetRandom {
  private static readonly MBIG = 2147483647;
  private static readonly MSEED = 161803398;
  private inext = 0;
  private inextp = 21;
  private seedArray = new Int32Array(56);

  constructor(seed: number) {
    const s = seed | 0;
    const subtraction = s === -2147483648 ? 2147483647 : Math.abs(s);
    let mj = (DotNetRandom.MSEED - subtraction) | 0;
    this.seedArray[55] = mj;
    let mk = 1;
    for (let i = 1; i < 55; i++) {
      const ii = (21 * i) % 55;
      this.seedArray[ii] = mk;
      mk = (mj - mk) | 0;
      if (mk < 0) mk = (mk + DotNetRandom.MBIG) | 0;
      mj = this.seedArray[ii];
    }
    for (let k = 1; k < 5; k++) {
      for (let i = 1; i < 56; i++) {
        let val = (this.seedArray[i] - this.seedArray[1 + ((i + 30) % 55)]) | 0;
        if (val === DotNetRandom.MBIG) val = (val - 1) | 0;
        if (val < 0) val = (val + DotNetRandom.MBIG) | 0;
        this.seedArray[i] = val;
      }
    }
    this.inext = 0;
    this.inextp = 21;
  }

  private internalSample(): number {
    let locINext = this.inext + 1;
    let locINextp = this.inextp + 1;
    if (locINext >= 56) locINext = 1;
    if (locINextp >= 56) locINextp = 1;

    let retVal = (this.seedArray[locINext] - this.seedArray[locINextp]) | 0;
    if (retVal === DotNetRandom.MBIG) retVal = (retVal - 1) | 0;
    if (retVal < 0) retVal = (retVal + DotNetRandom.MBIG) | 0;

    this.seedArray[locINext] = retVal;
    this.inext = locINext;
    this.inextp = locINextp;
    return retVal;
  }

  sample(): number {
    return this.internalSample() * (1.0 / DotNetRandom.MBIG);
  }

  nextRange(minValue: number, maxValue: number): number {
    const range = maxValue - minValue;
    return ((this.sample() * range) | 0) + minValue;
  }
}

/**
 * C# Math.Round(value, MidpointRounding.AwayFromZero)
 */
export function roundAwayFromZero(val: number): number {
  return val >= 0 ? Math.floor(val + 0.5) : Math.ceil(val - 0.5);
}
