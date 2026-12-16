# Pre-registration: Gate 0, Fibonacci family (Variant 14) and multi-timeframe confluence family (Variant 15)

**Rev 1.3, 2026-12-15 (ET). Status: NEW PRE-REGISTRATION, proposed in PR #214 (branch `analyst/spec-g0-fib-mtf`).** It is registered when Ettienne merges PR #214, before PR-F2. Base: `origin/main` @ `19a9970`.
**Matches:** G0-F spec `specs/g0-fib-mtf-spec.md` **rev 1.3** (§1–§5, §8, §10.1, §12). Rev 1.1 of this note matched spec rev 1.0/1.1. Rev 1.3 applies Coder's re-review of e595627: the daily bar time (N1) and clearing aux pHolm and verdicts (N3); N2 concerns strategies only. Rev 1.2 applies Coder's review of 96d7aa6: per-variant registration, the Variant 15 witness list, Holm and report-only handling, the separate pre-registration line, the G0-c exclusion, hosted `_PriceActionEngine` pivots and ATR, to-even rounding, and clock-aligned 60m.
**Sources:** the spec above; Ettienne's request of 2026-11-08 and his 2026-12-15 instruction to start now (t932u); M-DVP `specs/m-dvp-spec.md` DV-5.1 (hosting), DV-5.2 (anchor), DV-6.2/DV-6.5 (clustering, weightless score); the engines-manual rule that Gate-0 constants are pre-registered.
**This document contains no results.**

## 0. Open items
Spec §12 lists P-1 … P-13 and P-15 … P-26 as **Proposed — for Ettienne's confirmation**, each with a recommendation. The constants below are those recommendations. If Ettienne changes any of them, this note gets a new rev **before** any Variant 14/15 run is read, and runs made after that amendment are a new trial. P-14 (build timing) is **settled**: build now (Ettienne, 2026-12-15, t932u).

## 1. What is added, and what must not change
- `EGate0Family` **appends** `Fib = 14` and `MtfConfluence = 15`; level-study Variant validation becomes 0..15.
- **Unchanged and byte-identical (T-F20):** Variants 0..13 (incl. BackAdjusted runs), their 36 types, keys, controls, `Holm m = 36`, the shared `PreRegistration()` line, and every G0-b canary. Variant 0 keeps families 1..13 only (P-8).
- `_TestGate0` gets no new inputs. Every constant below is a `Gate0Engine` constant.
- **Separate journal line:** `G0F PRE-REGISTERED (spec g0-fib-mtf rev 1.3, prereg gate0-prereg-fib-mtf rev 1.3): …` is written in `Configure()` **only when the variant is 14 or 15** (study mode, not the shadow), after the unchanged shared line. It lists every constant in §2 and states that Holm m = 10 over the G0-F types replaces the shared line's m for this run.

## 2. Registered constants
| Item | Registered value | Spec |
|---|---|---|
| Gate-0 Fib timeframes τ | 30m (existing RTH 30m buckets), 60m, daily (RTH session bar `rthO/H/L/C`), fed when `closeRth` closes the session, with bar time = the Eastern close time of the session's last RTH bar (16:00, or the early close on a half-day); never the trading-day date | §3.1, P-2 |
| 60m alignment | clock-aligned `Gate0Bucket(60)` fed with RTH bars; first bucket 09:30–10:00 is 30 min (`short=1`); half-days end with the open bucket | §3.1, P-3 |
| Pivots | one hosted `_PriceActionEngine` per τ, fed by `Add()`: Fractal, `layers = 1`, `minBreakoutLayer = 0`, strength s = 5 / 4 / 3 on 30m / 60m / daily, `atrLength = volumeLength = 14`, `candles = false`, `history = 50`; tie rule `LeftInclusive` on futures; no pivots before `IsWarm`; confirmation lag = s τ-bars | §2.1, P-11, P-23 |
| Anchor | DV-5.2 with endBar = the latest closed τ-bar; lookback 8 × s, inclusive, no fallback | §2.2 |
| ATR_τ | the hosted engine's `Atr` (SMA14 of TR); Gate 0's `m_atr5/m_atr30/m_atrD` untouched | §2.4, P-24 |
| Minimum leg | 1.5 × ATR_τ; percentile term off | §2.2, §2.4, P-6 |
| Ratio set | StandardExt: retracements 0.236, 0.382, 0.5, 0.618, 0.786; extensions 1.272, 1.618 | §1.1, P-12 |
| Levels | L(f) = B − f·(B − A); E(f) = A + f·(B − A) (beyond B) | §1.2, P-1 |
| Rounding | `Math.Round(x / tick) * tick` (midpoint to even, the Gate-0 convention) | §1.2 |
| As-of | a swing is used from the first RTH open strictly after its confirming τ-bar closed (real close time); a daily swing confirmed at the close of session D is first registered at the open of D+1, never at the open of D | §2.3, §3.1, §4.2 |
| Near filter | none in Gate 0 (as for families 1..13) | §4.2, P-16 |
| Rolls | A2-39 Reset: `OnRoll` on every hosted engine, swings cleared; roll session ±1 dropped by the existing filter | §2.5 |
| G0-c | the shadow `m_ba` never allocates or feeds the Fib core; `RollArm = BackAdjusted` with Variant 14/15 is refused in `Configure()`; no `~BA` FIB/CONF rows | §2.5, P-7, P-26 |
| Development window | nothing registered on or after DevEnd (2025-01-01), main and report-only studies | §0.3 |

## 3. What each variant registers
| Variant | Mode | Registered (main study, Holm G0-F) | Report-only (aux study, no Holm) |
|---|---|---|---|
| 14 | EventStudy | `FIB_236`, `FIB_382`, `FIB_500`, `FIB_618`, `FIB_786`, `FIB_X1272`, `FIB_X1618` (pooled across τ) | the same 7 types split by τ (`FIB_<ratio>@30m/@60m/@D`) |
| 15 | EventStudy | `CONF_MTF`, `CONF_FIBFAM`, `CONF_MTF_FAM` (Fib levels computed internally, **not** registered) | `CONF_NOFIB` |
| 14 / 15 | ControlFL / ControlRT | the same types through the unchanged `registerLevels` (prefix `FL:` / `RT:`) | none |
| 14 / 15 | Strategy / Canary | not runnable / not a valid canary Variant (unchanged) | — |

### 3.1 Variant 14 details
- Age = sessions from B's confirming session to the registering session (prior session or overnight → 1), kept 1..`MaxAge` (15).
- Quality = |D| / ATR_τ.
- Exact duplicates (same tick price and type, different τ) register once, keeping the higher τ.
- Keys stay `type@price#no`; τ and swingId live in a parallel list used only for the report-only split.

### 3.2 Variant 15 details
- **Witness list (never registered):** built at the RTH open from the family 1..13 sources **as if they were enabled, regardless of variant**:
  - VolumeProfile: POC, VAH, VAL, NPOC, WPOC, WVAH, WVAL, CVAH, CVAL, HVN, LVN.
  - Vwap: VWAP, VWAP±1, AV_PH, AV_PL, AV_WK, AV_MO, AV_PC.
  - PriorDay: IBH, IBL, ONH, ONL, and the prior RTH high, low and close.
  - Not included: HCV arms, SP*, DV*, GMM*, SIG*. No DVP group.
- **Fib groups:** one per τ.
- **Tolerance:** max(2 ticks, 0.15 × ATR_τ of the 30m slot, frozen at the RTH open), inclusive.
- **Clustering:** DV-6.2 greedy, weightless; reference price = the RTH open bar's open.
- **Score:** tfCount + famCount. Mode Any; minimum score 2; at least one Fib member.
- **Types (disjoint):**
  - `CONF_MTF`: tfCount ≥ 2, famCount = 0.
  - `CONF_FIBFAM`: tfCount = 1, famCount ≥ 1.
  - `CONF_MTF_FAM`: tfCount ≥ 2, famCount ≥ 1.
  - Age 1, quality = score.
- **`CONF_NOFIB`:** a second clustering pass over the witness list alone; famCount ≥ 2.

## 4. Multiplicity and result lines
- **Holm G0-F, m = 10, fixed,** over `FIB_236 … FIB_X1618, CONF_MTF, CONF_FIBFAM, CONF_MTF_FAM`. In `Finish()` the Holm call uses m = 10 when the variant is 14 or 15 and m = 36 otherwise (P-10).
- **Verdicts** use the existing Gate-0 `Verdict(n, t, a2)` order (n < 30 PARK; 30 ≤ n < 150 inconclusive; then the A2-33 "trade top" / |t| < 2 / "keep" order) with the G0-F Holm p.
- **Report-only rows** are registered only in a separate `_LevelStudy` (`fibAux`, same config, session reference and 5m bars; EventStudy only). They are scored by the same paired-edge path with no Holm call by `Gate0Engine`; the `pHolm` and `verdict` that `_LevelStudy.Analyse` sets itself are cleared (NaN / empty) afterwards. They are written only as `G0F REPORT` journal lines with no pHolm and no verdict, never as normal result or Summary lines.

## 5. Consequence for earlier results
None. Families 14/15 add new types and a new journal line on new variants only. Any Variant 0..13 or canary run after PR-F2 must reproduce the pre-F2 journal and result hashes (T-F20).

## 6. Verification (no results)
`tests/Gate0Tests`:
- T-F02 (warm-up), T-F05 (rounding), T-F07–F09b (60m buckets, daily bar time, as-of registration incl. the daily D → D+1 case, roll reset, G0-c exclusion);
- T-F11–F14 (tolerance, clustering determinism, CONF types, witness list), T-F17 (DevEnd);
- T-F18–F20 (per-variant table, Holm m and report-only lines, byte-identity incl. the G0F line only on 14/15).

Native checks N-F2–N-F4 on EttienneMiniPC (spec §9.2): dev window only, reported by count and sign only.
