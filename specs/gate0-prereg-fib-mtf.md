# Pre-registration: Gate 0, Fibonacci family (Variant 14) and multi-timeframe confluence family (Variant 15)

**Rev 1.5, 2026-12-15 (ET). Status: NEW PRE-REGISTRATION, proposed in PR #214 (branch `analyst/spec-g0-fib-mtf`).** It is registered when Ettienne merges PR #214, before PR-F2. Base: `origin/main` @ `19a9970`.
**Matches:** G0-F spec `specs/g0-fib-mtf-spec.md` **rev 1.5.4** (§1–§5, §8, §10.1, §12).
**Revision history:**
- Rev 1.2 applied Coder's review of 96d7aa6.
- Rev 1.3 applied Coder's re-review of e595627.
- Rev 1.4 applies Ettienne's §12 card answers (2026-12-15 8:55 PM ET): four Gate-0 timeframes incl. 15m (P-2), RTH-anchored 60m (P-3), Keller doubling ranges (P-11), tolerance 0.30 × 5m ATR (P-5). It also applies his 8:57 PM ET note that the strictness settings are fixed in Gate 0.
- Rev 1.5 applies Ettienne's P-28 and P-31 answers (2026-12-15 9:03 PM ET, recommended options taken): FibRanges 3 (20/40/80) and the report-only split by doubling range. P-27, P-29 and P-30 concern strategies only and do not change Gate-0 constants. It also records Coder's rev 1.4 re-review (8834517); its blockers B-R4-1 and B-R4-2 are strategy-side.
**Sources:** the spec above; Ettienne's request of 2026-11-08 and his 2026-12-15 instruction to start now (t932u); Keller B5 lattice doubling (educator notes keller-b5-p1-2 L72, keller-b5-p6-appx L53); M-DVP `specs/m-dvp-spec.md` DV-5.1 (hosting, doubling ladder), DV-5.2 (anchor), DV-6.2/DV-6.5 (clustering, weightless score); the engines-manual rule that Gate-0 constants are pre-registered.
**This document contains no results.**

## 0. Open items
- All P-1 … P-31 are decided or taken as recommended (§12.1 of the spec).
- **P-32** (decided by Ettienne 2026-12-15 9:07 PM ET: `FibUseData1` dropped, strategy Data1 1 minute or finer) is strategy-side and does not change any Gate-0 constant.
## 1. What is added, and what must not change
- `EGate0Family` **appends** `Fib = 14` and `MtfConfluence = 15`; level-study Variant validation becomes 0..15.
- **Unchanged and byte-identical (T-F20):** Variants 0..13 (incl. BackAdjusted runs), their 36 types, keys, controls, `Holm m = 36`, the shared `PreRegistration()` line, the existing buckets and `m_atr5`, and every G0-b canary. Variant 0 keeps families 1..13 only (P-8).
- `_TestGate0` gets no new inputs. Every constant below, **including the strictness settings** (minimum score 2, mode Any, no near filter), is a fixed pre-registered `Gate0Engine` constant, not an input (Ettienne, 2026-12-15 8:57 PM ET).
- **Separate journal line:** `G0F PRE-REGISTERED (spec g0-fib-mtf rev 1.5, prereg gate0-prereg-fib-mtf rev 1.5): …` is written in `Configure()` **only when the variant is 14 or 15** (study mode, not the shadow), after the unchanged shared line. It lists every constant in §2 and states that Holm m = 10 over the G0-F types replaces the shared line's m for this run.

## 2. Registered constants
| Item | Registered value | Spec |
|---|---|---|
| Gate-0 Fib timeframes τ | **15m** (existing RTH 15m buckets `m_b15`), **30m** (existing RTH 30m buckets), **60m** (new RTH-anchored `FibRthBucket`), **daily** (RTH session bar `rthO/H/L/C`) | §3.1, P-2 |
| 60m alignment | RTH-anchored from 09:30: 09:30–10:30, …, 14:30–15:30, last 15:30–16:00 (30 min, `short=1`); half-day: the open bucket closes at the early close (short unless on a boundary); differs from clock-aligned `Gate0Bucket(60)` by 30 minutes | §3.1, P-3 |
| Daily bar time | the Eastern close time of the session's last RTH bar; never the trading-day date | §3.1 |
| Pivots | hosted `_PriceActionEngine` per (τ, range j), fed by `Add()`: Fractal, `layers = 1`, `minBreakoutLayer = 0`, `atrLength = volumeLength = 14`, `candles = false`, `history = 50`; tie rule `LeftInclusive` on futures; no pivots before `IsWarm` | §2.1, P-23 |
| Doubling ranges | Keller ladder s_j = 20·2^(j−1) on **each** τ: **20, 40, 80** (FibRanges 3; P-28, decided by Ettienne 2026-12-15 9:03 PM ET) | §2.1, P-11 |
| Anchor | DV-5.2 with endBar = the latest closed τ-bar, per (τ, j); lookback 8 × s_j, inclusive, no fallback | §2.2 |
| ATR_τ for legs | the hosted engine's `Atr` (SMA14 of TR) | §2.4, P-24 |
| Minimum leg | 1.5 × ATR_τ; percentile term off | §2.2, §2.4, P-6 |
| Ratio set | StandardExt: retracements 0.236, 0.382, 0.5, 0.618, 0.786; extensions 1.272, 1.618 | §1.1, P-12 |
| Levels | L(f) = B − f·(B − A); E(f) = A + f·(B − A) (beyond B) | §1.2, P-1 |
| Rounding | `Math.Round(x / tick) * tick` (midpoint to even) | §1.2 |
| As-of | used from the first RTH open strictly after the confirming τ-bar closed; a daily range confirmed at the close of session D is first registered at the open of D+1 | §2.3 |
| Strictness | minimum score 2; mode Any; no near filter (fixed, not inputs) | §5.5, §10.1, P-15–P-17 |
| Confluence tolerance | **0.30 × `m_atr5`** (Gate 0's Wilder ATR14 on RTH 5m buckets), read at the RTH open; no tick floor; inclusive | §5.2, P-5 |
| Rolls | A2-39 Reset | §2.5 |
| G0-c | shadow never allocates or feeds the Fib core; BackAdjusted with Variant 14/15 refused | §2.5, P-7, P-26 |
| Development window | nothing registered on or after DevEnd (2025-01-01) | §0.3 |

## 3. What each variant registers
| Variant | Mode | Registered (main study, Holm G0-F) | Report-only (aux study, no Holm) |
|---|---|---|---|
| 14 | EventStudy | `FIB_236`, `FIB_382`, `FIB_500`, `FIB_618`, `FIB_786`, `FIB_X1272`, `FIB_X1618` (pooled across the 4 timeframes and all ranges) | split by τ (`FIB_<ratio>@15m/@30m/@60m/@D`); split by range (`FIB_<ratio>@S20/@S40/@S80` at FibPivot 20, labels `@S<s_j>` from the actual strengths; P-31, decided by Ettienne 2026-12-15 9:03 PM ET) |
| 15 | EventStudy | `CONF_MTF`, `CONF_FIBFAM`, `CONF_MTF_FAM` (Fib levels computed internally, **not** registered) | `CONF_NOFIB` |
| 14 / 15 | ControlFL / ControlRT | the same types through the unchanged `registerLevels` (prefix `FL:` / `RT:`) | none |
| 14 / 15 | Strategy / Canary | not runnable / not a valid canary Variant (unchanged) | — |

### 3.1 Variant 14 details
- Age = sessions from B's confirming session to the registering session (prior session or overnight → 1), kept 1..`MaxAge` (15).
- Quality = |D| / ATR_τ.
- Exact duplicates (same tick price and type, different τ or range) register once, keeping the higher τ, then the larger strength.
- Keys stay `type@price#no`; τ, range j and rangeId live in a parallel list used only for the report-only splits.

### 3.2 Variant 15 details
- **Witness list (never registered):** built at the RTH open from the family 1..13 sources **as if they were enabled, regardless of variant**:
  - VolumeProfile: POC, VAH, VAL, NPOC, WPOC, WVAH, WVAL, CVAH, CVAL, HVN, LVN.
  - Vwap: VWAP, VWAP±1, AV_PH, AV_PL, AV_WK, AV_MO, AV_PC.
  - PriorDay: IBH, IBL, ONH, ONL, and the prior RTH high, low and close.
  - Not included: HCV arms, SP*, DV*, GMM*, SIG*. No DVP group.
- **Fib groups:** one per τ (FibTf1..4 = 15m, 30m, 60m, daily), covering all doubling ranges of that τ; two ranges of the same τ count once.
- **Tolerance:** 0.30 × `m_atr5`, frozen at the RTH open, inclusive.
- **Clustering:** DV-6.2 greedy, weightless; reference price = the RTH open bar's open.
- **Score:** tfCount (0..4) + famCount (0..3). Mode Any; minimum score 2; at least one Fib member.
- **Types (disjoint):**
  - `CONF_MTF`: tfCount ≥ 2, famCount = 0.
  - `CONF_FIBFAM`: tfCount = 1, famCount ≥ 1.
  - `CONF_MTF_FAM`: tfCount ≥ 2, famCount ≥ 1.
  - Age 1, quality = score.
- **`CONF_NOFIB`:** a second clustering pass over the witness list alone; famCount ≥ 2.

## 4. Multiplicity and result lines
- **Holm G0-F, m = 10, fixed:** 7 FIB + 3 CONF types. Adding 15m and the doubling ranges adds no registered type. In `Finish()` the Holm call uses m = 10 when the variant is 14 or 15 and m = 36 otherwise (P-10).
- **Verdicts** use the existing Gate-0 `Verdict(n, t, a2)` order with the G0-F Holm p.
- **Report-only rows** are registered only in `fibAux` (EventStudy only), scored by the same paired-edge path with no Holm call by `Gate0Engine`; the `pHolm` and `verdict` that `_LevelStudy.Analyse` sets itself are cleared afterwards. They are written only as `G0F REPORT` journal lines with no pHolm and no verdict.

## 5. Consequence for earlier results
None. Any Variant 0..13 or canary run after PR-F2 must reproduce the pre-F2 journal and result hashes (T-F20).

## 6. Verification (no results)
`tests/Gate0Tests`:
- T-F01–F02 (doubling ladder, warm-up), T-F03 (anchor per range), T-F05 (rounding);
- T-F07–F09b (RTH-anchored 60m incl. last partial bucket and half-days, daily bar time, as-of registration incl. the daily D → D+1 case, roll reset, G0-c exclusion);
- T-F11 (0.30 × ATR5 tolerance), T-F12–F14 (clustering, CONF types with 4 Fib groups, witness list), T-F17 (DevEnd);
- T-F18–F20 (per-variant table and splits, Holm m = 10, byte-identity).

Native checks N-F2–N-F4 on EttienneMiniPC (spec §9.2): dev window only, reported by count and sign only.
