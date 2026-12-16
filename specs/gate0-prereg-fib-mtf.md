# Pre-registration: Gate 0, Fibonacci family (Variant 14) and multi-timeframe confluence family (Variant 15)

**Status: NEW PRE-REGISTRATION, proposed in PR #214 (branch `analyst/spec-g0-fib-mtf`), 2026-12-15 (ET).** It is registered when Ettienne merges the note (with PR #214, or no later than the PR-F2 merge). Base: `origin/main` @ `19a9970`.
**Sources:** the G0-F spec `specs/g0-fib-mtf-spec.md` rev 1.0 (PR #214) §1–§5, §10.1 and §12; Ettienne's request of 2026-11-08 (G0 Fibonacci family and MTF confluence mode) and his 2026-12-15 instruction to start the work now (t932u); M-DVP `specs/m-dvp-spec.md` DV-5.2 (anchor) and DV-6.2/DV-6.5 (clustering and weightless score); the engines-manual rule that Gate-0 constants are pre-registered.
**This document contains no results.**

## 0. Open items
Spec §12 lists P-1 … P-13 as **Proposed — for Ettienne's confirmation**. The constants below are the spec's proposed defaults. If Ettienne changes any of P-1 … P-13, this note is amended (a new rev) **before** any Variant 14/15 run is read, and runs made after that amendment are a new trial. P-14 (build timing) is **settled**: build now (Ettienne, 2026-12-15, t932u).

## 1. What is added
- `EGate0Family` **appends** `Fib = 14` and `MtfConfluence = 15`. Level-study Variant validation becomes 0..15.
- Families 1..13, their 36 types, controls, `Holm m = 36`, Variant 0 and the G0-b canaries are unchanged and must stay byte-identical (spec test T-F20).
- **Variant 0 (All) keeps families 1..13 only** (P-8). Families 14 and 15 run only with Variant 14 or 15.
- `_TestGate0` gets no new inputs. Every constant below is a `Gate0Engine` constant, journaled in the pre-registration line and in `FIB CONFIG`.

## 2. Registered constants (proposed defaults, see §0)
| Item | Registered value | Spec |
|---|---|---|
| Gate-0 Fib timeframes τ | 30m (existing RTH 30m buckets), 60m, daily (RTH session bar `rthO/H/L/C`) | §3.1, P-2 |
| 60m alignment | RTH-anchored from 09:30 ET; last bucket 15:30–16:00 is 30 min (`short=1`); half-days end with the open bucket | §3.1, P-3 |
| Pivots | fractal, strength s = 5 / 4 / 3 on 30m / 60m / daily; tie rule `LeftInclusive` on futures; confirmation lag = s τ-bars | §2.1, P-11 |
| Anchor | MostRecentPivot, DV-5.2 verbatim; lookback `FibLookMult` = 8 × s, inclusive, no fallback | §2.2, P-11 |
| Minimum leg | 1.5 × ATR_τ; percentile term off (`FibMinLegPctl` = 0) | §2.2, §2.4, P-6 |
| ATR_τ | Wilder: 30m → `m_atr30` (14), 60m → new `Gate0Atr(14)`, daily → `m_atrD` (20); roll reset of the previous close per `gate0-prereg-atr-roll.md` | §2.4 |
| Ratio set | StandardExt: retracements 0.236, 0.382, 0.5, 0.618, 0.786; extensions 1.272, 1.618 | §1.1, P-12 |
| Retracement level | L(f) = B − f·(B − A) | §1.2 |
| Extension level | E(f) = A + f·(B − A), beyond B | §1.2, P-1 |
| Tick rounding | half away from zero, to the profile tick | §1.2 |
| As-of | levels usable from the first RTH open after B's confirmation | §2.3 |
| Rolls | A2-39 Reset: trackers, swings and leg history restart at the roll; roll session ±1 dropped by the existing filter; families 14/15 not in the G0-c ~BA cohort | §2.5, P-7 |
| Development window | nothing registered on or after DevEnd (2025-01-01), as for families 1..13 | §0.3 |

### 2.1 Variant 14 — family `Fib`
- Types: `FIB_236`, `FIB_382`, `FIB_500`, `FIB_618`, `FIB_786`, `FIB_X1272`, `FIB_X1618`, pooled across τ.
- Age = sessions from B's confirming session to the registering session (prior session or overnight → 1); kept 1..`MaxAge` (15).
- Quality = |D| / ATR_τ.
- Exact duplicates (same tick price and type, different τ) register once, keeping the higher τ.
- Report-only: `G0F TF` rows split by τ, outside every Holm family.

### 2.2 Variant 15 — family `MtfConfluence`
- Witness groups in Gate 0 (fixed): Fib per τ (FibTf1..3), VolumeProfile (POC, VAH, VAL, NPOC, WPOC, WVAH, WVAL, CVAH, CVAL, HVN, LVN), Vwap (VWAP, VWAP±1, AV_PH, AV_PL, AV_WK, AV_MO, AV_PC), PriorDay (prior RTH high, low, close — witnesses only, not new types — plus IBH/IBL, ONH/ONL). No DVP group in Gate 0 (P-13).
- Tolerance: max(2 ticks, 0.15 × ATR14 of the RTH 30m buckets, frozen at the RTH open), inclusive (P-5).
- Clustering: DV-6.2 greedy, weightless; reference price = the RTH open bar's open.
- Score = tfCount + famCount (weightless). Mode fixed at Any; `FibConfMinScore` = 2; the cluster must hold at least one Fib level.
- Registered types (disjoint): `CONF_MTF` (tfCount ≥ 2, famCount = 0), `CONF_FIBFAM` (tfCount = 1, famCount ≥ 1), `CONF_MTF_FAM` (tfCount ≥ 2, famCount ≥ 1). Age 1, quality = score.
- Report-only control: `CONF_NOFIB` (no Fib member, famCount ≥ 2), outside every Holm family (P-9).

## 3. Multiplicity
- The 10 new types (7 FIB + 3 CONF) form their own Holm family, **G0-F, m = 10**, fixed (P-10).
- The existing 36-type family and its m are not changed.
- The verdict rule is the existing Gate-0 `Verdict(n, t, a2)` (n < 30 PARK; 30 ≤ n < 150 inconclusive; then the A2-33 "trade top" / |t| < 2 / "keep" order), with Holm p from the G0-F family.

## 4. Consequence for earlier results
None. Families 14/15 are new types, and nothing already run changes. Any Variant 0..13 or canary run after PR-F2 must reproduce the pre-F2 journal and verdict hashes (T-F20).

## 5. Verification (no results)
`tests/Gate0Tests`: T-F07–F09 (60m buckets, as-of registration, roll reset), T-F11–F13 (tolerance, clustering determinism, CONF types), T-F14 (G0-F m = 10, 36-type family unchanged), T-F17 (DevEnd), T-F20 (byte-identity). Native checks N-F2–N-F4 on EttienneMiniPC (spec §9.2), dev window only, reported by count and sign only.
