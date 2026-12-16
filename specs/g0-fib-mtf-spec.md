# G0-F spec: Fibonacci level family and multi-timeframe confluence for Gate 0

> **Percent inputs are fractions (0–1), per PR #200.** This spec has one percent-style input, `FibMinLegPctl` (0–1). Fibonacci ratios (0.382, 1.618, …) are ratios of a swing, not percentages, and are written as decimals throughout.

**Rev 1.1 (draft), Tuesday 2026-12-15 (ET).** Prepared by Analyst (Grok Bot) for Coder. Coder reviews this spec, then implements it. **Docs only:** this PR changes no code and does not touch `PLStudies.csproj`. Ettienne merges.

**Request.** Ettienne asked on 2026-11-08 for a G0 spec that adds a Fibonacci level family and a multi-timeframe (MTF) confluence mode, to be built after strategy exploration had produced workable signals. On 2026-12-15 (t932u) he asked for this item to be started and driven to completion with Coder.

**Base.** `origin/main` @ `19a9970` (the #213 merge). Every `file:line` below was read at that SHA.

**Status words.** **Decided** = fixed by an earlier Ettienne decision or a standing rule (cited). **Spec choice** = Analyst's default, open to Coder review. **Proposed (P-n)** = needs Ettienne's confirmation; listed in §12.

## Changelog
| Rev | Date | Change |
|---|---|---|
| 1.0 (draft) | 2026-12-15 | First draft. |
| 1.1 (draft) | 2026-12-15 | Pre-registration note `specs/gate0-prereg-fib-mtf.md` added; P-14 marked settled (Ettienne, 2026-12-15). |

---

## 0. Scope, what exists, and standing rules

### 0.1 What "G0" is today
G0 is **Gate 0**: the level-family measurement harness. `Gate0Engine` (`_Gate0.Function.CS`, pure C#, no MultiCharts types) is hosted only by `_TestGate0`. It re-aggregates closed Data1 bars (1-tick, N-second or 1-minute; guard `Gate0Data1.Check` L56) into RTH-only 1m/5m/15m/30m buckets, builds the level families of each RTH session at the RTH open, and feeds them to a hosted `_LevelStudy` (A2-33: 20 matched controls at 0.9–1.1× distance, paired edge, Holm, quality terciles, Kaplan–Meier). It also runs the G0-b canaries.

| Item | Where (origin/main @ 19a9970) |
|---|---|
| Families enum `EGate0Family` (0 = All, 1..13) | `_Gate0.Function.CS` L29 |
| Type list `AllTypes` (36 types; Holm m = 36, AV_OPEN retired by #44) | `_Gate0.Function.CS` L399–405 |
| Candidate builder `candidates()` (one block per family, `addQ(type, price, age, quality)`, ages 1..`MaxAge` = 15) | `_Gate0.Function.CS` L877–950 |
| Variant validation (level study 0..13) | `_Gate0.Function.CS` L543 |
| ATR state `m_atr5`, `m_atr30` (Wilder 14), `m_atrD` (Wilder 20), roll reset per `specs/gate0-prereg-atr-roll.md` | `_Gate0.Function.CS` L470, L602, L671 |
| Session record `Gate0Session` (`rthO/H/L/C`, `ibH/L`, `onH/L`, `poc/vah/val`, `vwap`) | `_Gate0.Function.CS` L289–310 |
| `ELevelKind` (append-only; last member `DvpConf`) and `LevelRef` | `_LevelRef.Function.CS` L15–17, L20ff |
| M-MTF closed-bar rule: `_MtfMath.BarZeroClosed` / `ClosedIndex`; host `HtfClosedIndex`, `HtfClosedBar`, `HtfStreams` | `_MtfMath.Function.CS` L29–45; `_CustomSignal.Strategy.CS` L3514–3541 |
| Fractal pivots (closed-bar commit, immutable, `confirmBar`/`confirmTime`) and the tie rule | `_PriceActionEngine.Function.CS` L139–157 (`_Pivot`), L414–418 (`beats`), L420–434 (`stepFractal`); `PriceActionConfig.tieRule` L54, Futures preset = `LeftInclusive` L84 |
| M-DVP Fib lattice (pre-registered 24-ratio set, MostRecentPivot anchor) and the weightless family-count confluence | `specs/m-dvp-spec.md` §5 (DV-5.1–5.5), §6 (DV-6.1–6.5); `_DvpEngine.Function.CS` L1857ff (`DvpLattice`) |
| Instrument profile and errors | `_InstrumentProfile.Function.CS` (`EAssetClass` L29, `InstrumentError.Fail` L110); `_TestGate0` uses `InstrumentProfileOf(1)` L235/L265 |

### 0.2 What this spec adds (and what it does not)
1. **Family 14, `Fib`:** Fibonacci retracement and extension levels from confirmed swings, computed **per timeframe**.
2. **Family 15, `MtfConfluence`:** clusters where Fib levels from **2+ timeframes**, or Fib levels and **other G0 families** (volume profile, VWAP, prior-day/structure levels), agree within a tolerance; scored by a weightless witness count.
3. **One MC-free core, `_FibLevels.Function.CS`,** used by both hosts: `Gate0Engine` (event study, `_TestGate0`) and `_CustomSignal` (strategies). No parallel engine: the anchor rule is M-DVP DV-5.2, the clusterer is M-DVP DV-6.2, the pivots are the `_PriceActionEngine` fractal rule, and the HTF feed is M-MTF `HtfClosedIndex`.

**Not changed:** the user's PriceAction library (standing rule), `_PriceActionEngine`, the M-DVP lattice and its pre-registered 24-ratio set (DV-5.3 must not be "corrected"), Gate-0 families 1..13, their types, controls, Holm m = 36, and the G0-b canaries. Families 1..13 must stay **byte-identical** (§9.1 T-F20).

### 0.3 Standing rules that bind this spec
| Rule | How it applies here |
|---|---|
| Percent inputs are fractions 0–1 (2026-12-09, #200) | `FibMinLegPctl` 0–1. Tolerances are ATR fractions or ticks. No /100 anywhere. |
| No enums or API members as strings | Ratios are a `[Flags]` enum with a typed value table; timeframe roles, modes and witness groups are enums. `ToString()` is used for journal output only, never parsed. MC status via typed `BarStatus` as in `htfBarZeroClosed`. |
| PriceAction library unchanged | Pivot rule is mirrored in the MC-free core and pinned by a parity test against `_PriceActionEngine` (§9.1 T-F02). |
| Engines run only when used | Created lazily: Gate0 only for Variant 14/15; `_CustomSignal` only when `FibConfig.enabled` (§7). |
| Self-calibrate from history while running | Minimum swing size and confluence tolerance are ATR fractions of ATRs computed live; optional leg-size percentile calibrates on the run's own confirmed legs (§2.4). No per-symbol lookup tables. |
| Instrument auto-detection via IInstrument / M-INSTR, config logged, clear exceptions | §6. |
| Logging per line with `File.AppendAllText` | Through the existing sinks (Gate0 `journal/warn/debug/error`; `_CustomSignal` trace writer). No `StreamWriter` (§8). |
| New .CS files need a `PLStudies.csproj` Compile Include | Coder adds the includes in the code PRs (§11). This spec PR does not touch the csproj. |
| Individual native inputs, not input classes (2026-11-08) | Strategies expose the individual `[Input]`s of §10. `FibConfig` is an internal engine config set from them in code (same as `DvpConfig`), never an `[Input]`. |
| HtfClosedIndex rule | An HTF bar is closed iff `Status == Close`, or `Status == None` and the Data2 time ≤ the Data1 time (§3.2). |
| No prices, equity, dollar P&L or 2025–2026 data in specs | None here. Gate-0 `DevEnd` (2025-01-01) still applies. |

### 0.4 Sources for the Fibonacci definitions
The educator notes cover Fibonacci only briefly: Kaufman *TSAM* ch. 14 (0.618 retracement, 0.382 as its complement, 1.618 extension; Kaufman says these "can only be substantiated by testing system performance"), Trader Dale (Fib tool on A/B swings for AB=CD, "not lower than 30m"; S/R plus volume-cluster confluence) and Keller B5 Part 7 (lattice from several swing ranges; count distinct **ranges**, not levels; confluence = number of independent families within 0.3 ATR; published weights withdrawn). None of them gives a complete ratio set or anchor rule, so this spec uses the **standard textbook ratios** (retracements 0.236 / 0.382 / 0.5 / 0.618 / 0.786, optional 0.886; extensions 1.272 / 1.618, optional 2.0 / 2.618) and takes the anchor and confluence mechanics from the already-approved M-DVP rules. The M-DVP 24-ratio lattice is a separate pre-registration and is not reused.

---

## 1. Ratios

### 1.1 Typed ratio set
```csharp
[Flags] public enum EFibRatio
{
    None = 0,
    R236 = 1 << 0, R382 = 1 << 1, R500 = 1 << 2, R618 = 1 << 3, R786 = 1 << 4, R886 = 1 << 5,   // retracements
    X1272 = 1 << 6, X1618 = 1 << 7, X2000 = 1 << 8, X2618 = 1 << 9                                   // extensions
}
public enum EFibRatioSet { Standard = 0, Core = 1, StandardExt = 2, Wide = 3, Custom = 4 }
public enum EFibRatioKind { Retracement = 0, Extension = 1 }
```
- `FibRatios.Value(EFibRatio r)` is a `switch` returning the double (0.236, 0.382, 0.5, 0.618, 0.786, 0.886, 1.272, 1.618, 2.0, 2.618). `FibRatios.Kind(r)` returns the kind. No string lookups.
- Presets (`FibRatios.Mask(EFibRatioSet)`): **Standard** = R236|R382|R500|R618|R786; **Core** = R382|R500|R618; **StandardExt** = Standard|X1272|X1618 (**spec default**); **Wide** = StandardExt|R886|X2000|X2618; **Custom** = the `FibRatioMask` input (an int of `EFibRatio` bits). `FibRatioMask` is read only when the set is Custom; Validate throws when Custom has mask 0 or bits outside the defined flags.
- 0 and 1 (the swing ends B and A) are **not** emitted: they are the pivots themselves, which are not a Fibonacci claim.

### 1.2 Level formula (per swing A → B)
B is the newer anchor, A the older one (§2.2). Let D = B − A (positive for an up-leg, negative for a down-leg).
- **Retracement** of ratio f: `L(f) = B − f·D`. This is the M-DVP DV-5.3 convention (f = 0 at B, f = 1 at A); for an up-leg the levels sit below B.
- **Extension** of ratio f: `E(f) = A + f·D`, i.e. beyond B in the leg's direction (projection target convention). **(P-1)** — the alternative is DV-5.3's "f > 1 extends past A" (failure-extension) convention.
- Every level price is rounded to the instrument tick (half away from zero, as Gate0 rounds HVN/LVN prices).

---

## 2. Swings and anchors (deterministic, no repaint)

### 2.1 Pivots
Per timeframe τ, a **fractal pivot** of strength s_τ, identical to `_PriceActionEngine.stepFractal` with `layers = 1`:
- the middle bar of the last 2s+1 **closed** τ-bars is a pivot high when its high beats the s highs on each side under the tie rule, and a pivot low likewise on lows;
- tie rule: typed `EPivotTieRule` (existing enum). **Futures default `LeftInclusive`** (= the `EPriceActionPreset.Futures` preset that `_VolumeProfileFuturesBase` applies), **other asset classes `Strict`** (= Library preset). **Spec choice**;
- a pivot is immutable once confirmed. `extremeBar/extremeTime` = the middle bar; `confirmBar/confirmTime` = the bar that completed the window.

The core holds its own MC-free tracker (`FibSwingTracker`, a ring of 2s+1 bars and the last few confirmed pivots per side), because `Gate0Engine` is MC-free and `_PriceActionEngine.Step` takes an `IInstrument`. A parity test pins the tracker to `_PriceActionEngine` (§9.1 T-F02); `_PriceActionEngine` is not edited.

### 2.2 Anchor (MostRecentPivot, DV-5.2 verbatim, per timeframe)
At the close of τ-bar t:
- **B** = the most recently confirmed pivot of either side with confirmBar ≤ t. Ties in confirmBar go to the later extremeBar, then to the high (DV-5.2).
- **A** = the confirmed pivot of the opposite side with the latest extremeBar **before** B's extremeBar.
- Both extremeBars must be within `FibLookMult · s_τ` τ-bars of t (inclusive). If not, the swing is **empty**. There is no fallback to an older pair (DV-5.2).
- **Minimum leg:** |D| ≥ max(`FibMinLegAtr` · ATR_τ, leg percentile threshold of §2.4). Otherwise the swing is empty. ATR_τ is the value as of bar t.
- Up-leg when B is a high (A low → B high); down-leg when B is a low.
- One swing per timeframe (one range per τ). Multiple strengths per timeframe are not in v1 (**spec choice**).

### 2.3 Confirmation lag and as-of time (stated)
- A pivot of strength s on τ is known at the **close of the s-th τ-bar after the extreme bar**: lag = s·|τ| after the extreme bar closes (examples: 30m with s = 5 → 2.5 h; 60m with s = 4 → 4 h of RTH bars; daily with s = 3 → 3 sessions).
- A swing, and every level derived from it, gets `createdTime` = B's confirmTime (or A's, if later — it cannot be, by construction). Levels are **usable strictly after** createdTime: by the first Data1 bar whose time is greater than the confirming τ-bar's close (strategies), or by the first RTH open after it (Gate 0).
- **No repaint:** levels change only when a new pivot confirms or a swing expires out of the lookback. An anchor change creates a new level set with a new `swingId`; the old set is retired, never edited. Rebuilding from history truncated at any time T gives exactly the live set at T (§9.1 T-F06).

### 2.4 Self-calibration
- ATR_τ: Wilder ATR on closed τ-bars, roll-reset of the previous close at a roll as in `gate0-prereg-atr-roll.md`. Gate 0 reuses existing state where it exists: τ = 30m → `m_atr30` (14); τ = daily → `m_atrD` (20); τ = 60m → a new `Gate0Atr(14)` allocated only for Variant 14/15. Strategies use a Wilder ATR14 per Fib stream inside the core.
- Optional leg percentile (`FibMinLegPctl`, fraction 0–1, default 0 = off): the threshold is the p-quantile (nearest-rank) of |D|/ATR of the last `FibLegCalibN` (= 50, **spec choice**, a constant) non-empty swings confirmed on that τ during the run; until 20 swings exist the percentile term is 0 and `FIB CALIB warming` is journaled once per τ. **(P-6)**
- Warm-up: a τ produces no swing until ATR_τ is ready and 2s+1 τ-bars exist since the start or the last roll. Logged once per τ (§8).

### 2.5 Rolls (A2-39 Reset)
At a futures roll (Gate0 `Gate0Bar.roll`; strategies `rollOn(ds)`), every Fib tracker, swing and leg-percentile history restarts (A2-39 Reset, like every other multi-session Gate-0 source). Events on the roll session ±1 are dropped by the existing Gate-0 filter. The G0-c BackAdjusted arm does **not** include families 14/15 in v1 **(P-7)**.

---

## 3. Timeframes and closed-bar feeds

### 3.1 Gate 0 (event study)
Gate 0 keeps its existing design of building its own RTH buckets from closed Data1 bars (it predates and is exempt from VPB-8; families 1..13 depend on it). A bucket is "closed" exactly when Gate 0 closes it today (stamped bucket end reached, or a bar of a later bucket arrives). This is the Gate-0 equivalent of the HtfClosedIndex rule: a Fib τ-bar is only ever the **closed** bucket.

Pre-registered Gate-0 timeframes (constants, journaled): **30m** (existing RTH 30m buckets), **60m** and **daily** (the RTH session bar `rthO/H/L/C`, added at `closeRth`). **(P-2)**
- **60m is RTH-anchored:** buckets start at 09:30 ET (09:30–10:30, …, 14:30–15:30) and the last bucket is 15:30–16:00 (a 30-minute bucket, flagged `short=1` in the journal). Clock-aligned 60m buckets would start with a 09:30–10:00 half bucket instead. Half-day sessions end with whatever bucket is open at the early close. The 60m bucket is allocated only for Variant 14/15. **(P-3)**
- 15m and 5m are not Fib timeframes in v1 (Trader Dale: not lower than 30m).

### 3.2 Strategies (`_CustomSignal` host)
Strategies use native MultiCharts series (M-MTF, VPB-8; no internal HTF bar building). Each Fib timeframe is a data stream listed in `HtfStreams` (so the existing check that it carries the Data1 instrument applies, `_CustomSignal` L3574–3580).
- On every Data1 closed bar, for each Fib stream ds: `i = HtfClosedIndex(ds)`; the bar at index i is closed under the M-MTF rule **an HTF bar is closed iff Status is Close, or Status is None and its time ≤ the Data1 time** (`_MtfMath.BarZeroClosed`). The host feeds that bar to the core **once**, keyed by the stream's bar number (`BarsOfData(ds).CurrentBar − i`); a bar number already fed is skipped, and a gap (more than one new closed bar since the last feed, e.g. after a data hole) feeds the missed closed bars oldest-first via `HtfClosedBar(ds, ago, …)`.
- A forming HTF bar (`HtfForming`) is never fed.
- Data1 itself may be a Fib timeframe only when `FibUseData1 = true` (default false); Data1 bars are fed at their close.
- Session template of the daily stream: for parity with Gate 0 the daily stream should use an RTH (day-session) template. With a full-Globex daily stream, `FIB CONFIG` logs `dailySession=Globex` and the strategy runs, but its daily swings differ from Gate 0's. **(P-4)**

---

## 4. Family 14: `Fib` (Gate 0)

- `EGate0Family` **appends** `Fib = 14, MtfConfluence = 15` (existing ordinals unchanged). Level-study Variant validation becomes 0..15.
- **Variant 0 (All) keeps families 1..13 only**, so the Variant-0 overview stays byte-identical. Families 14 and 15 run only with Variant 14 or 15. **(P-8)**
- At each RTH open, for each pre-registered τ with a non-empty swing whose createdTime is before the RTH open bar: for each ratio in the Gate-0 set (**StandardExt**, 7 ratios, constant), `addQ(type, price, age, quality)` with
  - **type** = `FIB_236`, `FIB_382`, `FIB_500`, `FIB_618`, `FIB_786`, `FIB_X1272`, `FIB_X1618` (pooled across timeframes);
  - **age** = the number of sessions from the session in which B confirmed to the registering session (a swing confirmed in the prior session, or overnight before this open, is age 1). The existing `addQ` filter keeps 1..`MaxAge` (15);
  - **quality** = |D| / ATR_τ (leg size in ATRs), for the existing quality terciles;
  - **key** carries τ and swingId, so the same ratio on two timeframes is two levels.
- Exact duplicates (same tick price, same type, different τ) register once, keeping the higher τ. **Spec choice.**
- Report-only sensitivity lines (outside every Holm family): the same seven types split by τ (`FIB_618@30m`, `FIB_618@60m`, `FIB_618@D`, …), journaled as `G0F TF` rows.
- Controls (matched, ControlRT, ControlFL) work unchanged: they consume the candidate list.

---

## 5. Family 15: `MtfConfluence`

### 5.1 Witnesses
Each candidate price carries a **witness group**:
```csharp
public enum EFibWitness { FibTf1 = 0, FibTf2 = 1, FibTf3 = 2, VolumeProfile = 3, Vwap = 4, PriorDay = 5, Dvp = 6 }
```
- **FibTf1..3:** the Fib levels of each timeframe (all ratios of the set), one group per τ.
- **VolumeProfile:** Gate 0 — POC, VAH, VAL, NPOC, WPOC, WVAH, WVAL, CVAH, CVAL, HVN, LVN of the candidate list. Strategies — the prior and developing profile POC/VAH/VAL and HVN/LVN from the base VP engine, when enabled.
- **Vwap:** Gate 0 — VWAP, VWAP±1, AV_PH, AV_PL, AV_WK, AV_MO, AV_PC. Strategies — `CurrentVwap1..3` and σ bands, and M-AVWAP anchors, when enabled.
- **PriorDay:** prior RTH session high, low and close (Gate 0: `p1.rthH/L/C`, used as witnesses only, **not** registered as new types), plus IBH/IBL and ONH/ONL. Strategies — the F-SESS prior-day and overnight levels.
- **Dvp:** strategies only, M-DVP rails, when DVP is enabled. Not used in Gate 0 (G0-d types stay separate).

Which groups count is fixed in Gate 0 (all of FibTf1..3, VolumeProfile, Vwap, PriorDay). In strategies, a group counts only if its engine is already enabled by the strategy **and** its `FibWitness*` input is true. The Fib engine never switches another engine on. The active groups are logged at start (`FIB CONFIG witnesses=…`).

### 5.2 Tolerance (self-calibrating)
`tol = max(FibConfTolTicks · tick, FibConfTolAtr · ATR_base)`, where ATR_base is the ATR of the **lowest** Fib timeframe (Gate 0: ATR14 of the RTH 30m buckets, `m_atr30`, frozen at the RTH open; strategies: ATR14 of the first Fib stream, as of the last closed bar). **(P-5)**

### 5.3 Clustering (M-DVP DV-6.2, deterministic and weightless)
Over all candidates (Fib levels plus the witness levels of §5.1, each at its price):
1. For every unclaimed candidate c: `F(c)` = number of distinct witness groups among unclaimed candidates within tol of c (inclusive), `K(c)` = their count.
2. Seed = max F, then max K, then min |P − ref| (Gate 0: ref = the RTH open bar's open; strategies: the last Data1 close), then the lowest price.
3. The cluster = every unclaimed candidate within tol of the seed. Claim them and repeat until none are left.
4. Cluster price = seed price; `lo/hi` = min/max member price (published as a zone `LevelRef`).
Output is independent of candidate order (§9.1 T-F12).

### 5.4 Scoring
- `tfCount` = distinct FibTf groups in the cluster (0..3).
- `famCount` = distinct non-Fib groups (0..4).
- `score` = `tfCount + famCount` (weightless, as DV-6.5; no weights, following Keller's withdrawal of the published weights).
- `nSwings` = distinct swingIds (diagnostic; equals tfCount in v1).

### 5.5 Qualifying clusters and types
```csharp
public enum EFibConfMode { MtfOnly = 0, FibPlusFamily = 1, Any = 2 }
```
A cluster must contain at least one Fib level and have `score ≥ FibConfMinScore` (default 2). Then:
| Mode | Qualifies when |
|---|---|
| MtfOnly | tfCount ≥ 2 |
| FibPlusFamily | tfCount ≥ 1 and famCount ≥ 1 |
| Any (**default**) | tfCount ≥ 2 or famCount ≥ 1 |

Gate 0 registers qualifying clusters under three **disjoint** types (mode is fixed at Any in Gate 0):
- `CONF_MTF` — tfCount ≥ 2, famCount = 0;
- `CONF_FIBFAM` — tfCount = 1, famCount ≥ 1;
- `CONF_MTF_FAM` — tfCount ≥ 2, famCount ≥ 1.
Quality = score. Age = 1 (the cluster is rebuilt each RTH open). **Report-only control** `CONF_NOFIB` (no Fib member, famCount ≥ 2), outside every Holm family, shows whether Fib adds anything over the other families' own agreement (Kaufman's "only testing substantiates it"). **(P-9)**

### 5.6 Holm
The 10 new types (7 FIB + 3 CONF) form their own Holm family, **G0-F, m = 10**, fixed. The existing 36-type family and its m are not changed, so earlier G0 verdicts are untouched. **(P-10)** A new pre-registration note, `specs/gate0-prereg-fib-mtf.md`, is written by Analyst and merged before (or with) PR-F2, with the constants of §4–§5 and this m. It contains no results.

---

## 6. Instrument auto-detection and per-instrument config
- The host reads `InstrumentProfileOf(1)` (M-INSTR, from `IInstrument`): asset class, root, tick, RTH source.
- **Future** (ES, NQ, MES, MNQ, …): futures defaults of §10, tie rule LeftInclusive, roll reset on.
- **Stock / SpotFx:** same defaults, tie rule Strict, no roll handling.
- **Index / Crypto / Unsupported, tick ≤ 0, or no profile:** `InstrumentError.Fail(error, subject, reason, detail, action)` writes one Error line, then throws an `InstrumentException` naming the engine (`FIB`), symbol, class and the action ("use a futures, stock or FX chart").
- **No per-symbol tables:** ES and NQ use the same defaults. Tolerances and leg thresholds scale through ATR and tick. The `FIB CONFIG` line records class, root, tick, tie rule, timeframes, strengths, ratio set (as enum names), mode, tolerance terms and witness groups.

---

## 7. Hosting and performance
- **Gate 0:** the Fib core and the 60m bucket are allocated in `Configure()` only when Variant is 14 or 15. For every other Variant nothing is allocated and no code path changes (byte-identity, §9.1 T-F20).
- **Strategies:** `_CustomSignal` gets `protected FibConfig FibConfig` (no `[Input]`), created lazily like `DvpConfig`/`PriceActionConfig`. The engine starts in `StartCalc` only when `FibConfig.enabled`, and steps only on closed bars.
- **Cost:** pivot update O(s) per closed τ-bar; levels rebuilt only when a swing changes; clustering O(n²) over n ≤ ~80 candidates, run only at the RTH open (Gate 0) or when a swing or witness level changed (strategies), not every bar. No per-bar allocation: ring buffers and a pooled `LevelRef` list (same pattern as `DvpLattice` "reusing pool entries").
- **Budget:** §9.2 N-F8 measures the run-time ratio with and without the engine; report it, no hard gate in v1.

---

## 8. Logging
All lines go through the existing per-line sinks (Gate0 `journal / warn / debug / error` delegates; `_CustomSignal` trace writer, which appends one line per call with `File.AppendAllText`). No `StreamWriter`, no held-open files.

| Line | Level | When |
|---|---|---|
| `FIB CONFIG class=… root=… tick=… tie=… tfs=… s=… look=… minLegAtr=… legPctl=… ratios=… mode=… tolAtr=… tolTicks=… minScore=… witnesses=… dailySession=…` | Info | once at start (Gate 0: also in the pre-registration journal line) |
| `FIB WARMUP tf=… need=…` / `FIB CALIB warming tf=…` | Info | once per τ |
| `FIB SWING tf=… id=… dir=Up/Down aT=… bT=… confT=… legAtr=… lagBars=…` | Journal | on every new swing |
| `FIB EMPTY tf=… reason=Lookback/MinLeg/Warmup` | Debug | when a swing becomes empty |
| `FIB CONF n=… top: score=… tf=… fam=…` | Debug | after each clustering |
| `G0F …` rows (per type, per τ split, CONF_NOFIB) | Journal | Gate-0 Finish |
| validation / instrument failures | Error, then throw | start |
Times in `yyyy-MM-dd HH:mm:ss` exchange time, invariant culture. Enum fields are written with `ToString()` (output only).

---

## 9. Test plan

### 9.1 Unit tests (off-MC, in the matching suites)
The core file `_FibLevels.Function.CS` is added to the compile lists of the suites that need it (`gen.sh`/`.csproj` of `tests/Gate0Tests`, `tests/MtfTests`, `tests/LevelStudyTests`, `tests/PriceActionTests`).

| ID | Suite | What it pins |
|---|---|---|
| T-F01 | Gate0Tests | Fractal pivot high/low, strength s, both tie rules; confirmBar = extremeBar + s |
| T-F02 | PriceActionTests | Parity: `FibSwingTracker` pivots = `_PriceActionEngine` (Fractal, layers 1, same s and tie rule) on seeded random bars, via the existing stub `IInstrument` |
| T-F03 | Gate0Tests | Anchor DV-5.2: B/A selection, confirmBar tie → later extremeBar → high; lookback inclusive; no fallback to an older pair |
| T-F04 | Gate0Tests | Min leg (ATR term and percentile term, warm-up of 20 swings) |
| T-F05 | Gate0Tests | Level formulas: L(f) and E(f), up- and down-legs, tick rounding; every preset mask; Custom mask 0 and out-of-range bits throw |
| T-F06 | Gate0Tests, MtfTests | No repaint: levels at time T from the live run equal levels from a fresh run on history truncated at T, for 200 random T |
| T-F07 | Gate0Tests | 60m RTH-anchored buckets (09:30 start, 15:30–16:00 short bucket, half-day close); daily bar from rthO/H/L/C |
| T-F08 | Gate0Tests | Registration at RTH open uses only swings whose createdTime is before the open bar; age = sessions since confirmation + 1; MaxAge cut |
| T-F09 | Gate0Tests | Roll reset: no swing spans a splice; warm-up restarts |
| T-F10 | MtfTests | Strategy feed under the HtfClosedIndex rule: Status Close → fed; None with t2 ≤ t1 → fed; None with t2 > t1, Open, Inside → not fed; each bar number fed exactly once; a gap feeds missed bars oldest-first |
| T-F11 | Gate0Tests | Tolerance = max(ticks·tick, atrFrac·ATR_base), inclusive boundary |
| T-F12 | Gate0Tests | Clustering determinism: 100 permutations of the same candidates give identical clusters |
| T-F13 | Gate0Tests | Scores and the three disjoint CONF types; CONF_NOFIB stays report-only; mode table §5.5 |
| T-F14 | Gate0Tests | Holm G0-F uses m = 10; the 36-type family is unchanged |
| T-F15 | LevelStudyTests | New `ELevelKind` members appended (`DvpConf` keeps its ordinal); `StudyType`/`StudyKey` for FibRet, FibExt, FibConf |
| T-F16 | Gate0Tests | Instrument handling: Future vs Stock tie rule; Unsupported / tick ≤ 0 → Error line then `InstrumentException` |
| T-F17 | Gate0Tests | DevEnd: nothing registered on or after 2025-01-01 |
| T-F20 | Gate0Tests | **Byte-identity:** journal and verdict hashes of Variants 0..13 and every canary are identical to origin/main |
| T-F21 | RepoLintTests | New .CS files listed in `PLStudies.csproj`; no `Enum.Parse` or name-based reflection |

### 9.2 Native checks (Analyst on EttienneMiniPC)
Charts set up by Analyst; dev window only (data before 2025-01-01); results reported as counts and signs only; nothing saved to the workspace.
| ID | Check |
|---|---|
| N-F1 | Compile in the PowerLanguage .NET Editor (staged by copy); no errors |
| N-F2 | `_TestGate0` Variant 14 on @ES 1-minute (2024 window): `FIB CONFIG` line correct, swings journaled with lag = s τ-bars, 0 Errors, G0-F rows present |
| N-F3 | `_TestGate0` Variant 15: CONF rows, CONF_NOFIB report-only row, 0 Errors |
| N-F4 | Regression: Variants 1 and 6 (spot check) give the same report as a run on the pre-change build, same chart and dates |
| N-F5 | `_FibLevelsTest` on @ES 1-minute with Data2 30m, Data3 60m, Data4 daily (RTH template): levels change only on Data1 bars where an HTF bar has just closed; Data Window values match an offline recomputation from the logged closed HTF bars |
| N-F6 | Same as N-F5 on @NQ |
| N-F7 | Detection: SPY chart logs `class=Stock tie=Strict` and runs; an unsupported chart stops with the clear exception |
| N-F8 | Run time with the engine on vs off (same chart), reported as a ratio |

---

## 10. Inputs

### 10.1 Gate 0
`_TestGate0` gets **no new inputs**: Variant 14/15 selects the families, and every Fib parameter is a pre-registered `Gate0Engine` constant with the §10.2 default (ratio set StandardExt, Gate-0 timeframes 30m/60m/D, strengths 5/4/3, look 8, min leg 1.5 ATR, percentile off, mode Any, tol 0.15 ATR30 / 2 ticks, min score 2). Gate-0 constants are pre-registered, never optimized.

### 10.2 Strategy inputs (individual native `[Input]`s)
Every consumer strategy (and `_FibLevelsTest`) declares the inputs it needs from this list and copies them into `FibConfig` in code. Header section 17 documents each one as below. Defaults are the same for **ES and NQ** (and their micros); scaling comes from tick and ATR.

| Input | Type | Default | Units | Constraints | Purpose / behaviour |
|---|---|---|---|---|---|
| `FibStream1` | int | 2 | data stream | ≥ 2, in `HtfStreams`, same instrument as Data1 | Lowest Fib timeframe (intended 30m). Also the ATR base for the tolerance |
| `FibStream2` | int | 3 | data stream | 0 = off, else as above, ≠ FibStream1 | Second timeframe (intended 60m) |
| `FibStream3` | int | 0 | data stream | 0 = off, else as above, distinct | Third timeframe (intended daily, RTH template) |
| `FibUseData1` | bool | false | — | — | Also treat Data1 as a Fib timeframe (counts toward the 3-timeframe limit) |
| `FibStrength1` | int | 5 | τ-bars each side | 1..20 | Pivot strength on FibStream1; confirmation lag = this many bars |
| `FibStrength2` | int | 4 | τ-bars each side | 1..20 | Pivot strength on FibStream2 |
| `FibStrength3` | int | 3 | τ-bars each side | 1..20 | Pivot strength on FibStream3 |
| `FibLookMult` | int | 8 | × strength, τ-bars | 2..20 | Max age of both anchors (DV-5.2) |
| `FibMinLegAtr` | double | 1.5 | ATR14 of that τ | ≥ 0 | Minimum swing size; smaller swings give no levels |
| `FibMinLegPctl` | double | 0 | fraction 0–1 | 0 ≤ x < 1 | Optional self-calibrated minimum: the x-quantile of the last 50 legs (in ATR) on that τ; 0 = off |
| `FibRatioSet` | `EFibRatioSet` | StandardExt | — | enum | Which ratios to emit (§1.1) |
| `FibRatioMask` | int | 0 | `EFibRatio` bits | used only when Custom; non-zero, defined bits only | Custom ratio selection (optimizer-friendly companion) |
| `FibConfMode` | `EFibConfMode` | Any | — | enum | Which clusters qualify (§5.5) |
| `FibConfTolAtr` | double | 0.15 | ATR14 of FibStream1 | 0 < x ≤ 1 | Confluence tolerance, ATR term |
| `FibConfTolTicks` | int | 2 | ticks | 0..20 | Confluence tolerance floor |
| `FibConfMinScore` | int | 2 | witness count | 2..7 | Minimum score of a published cluster |
| `FibNearAtr` | double | 6.0 | ATR14 of FibStream1 | > 0 | Levels farther than this from the last close are not published or clustered (noise cut, like DV-5.4 fibNear) |
| `FibWitnessVp` | bool | true | — | — | Count volume-profile levels as a witness group (only if the VP engine is enabled) |
| `FibWitnessVwap` | bool | true | — | — | Count VWAP / AVWAP levels (only if enabled) |
| `FibWitnessPriorDay` | bool | true | — | — | Count prior-day high/low/close, IB and overnight levels (only if enabled) |
| `FibWitnessDvp` | bool | false | — | — | Count M-DVP rails (only if DVP is enabled) |

`FibConfig.Validate()` reports every violated constraint and throws (no clamping), after one Error line.

### 10.3 Outputs that strategies consume (`_CustomSignal`, read-only)
- `ELevelKind` **appends** `FibRet, FibExt, FibConf` after `DvpConf` (ordinals unchanged).
- `IReadOnlyList<LevelRef> FibLevels(int ds)` — current levels of one Fib stream: kind FibRet/FibExt, `quality` = the ratio value, `tag` = `FIB:<tf>:<ratio enum name>:<swingId>`, `createdTime` = B's confirmTime, `sourceT0/T1` = A/B extreme times, `dataStream` = ds, roll flags as for other LevelRefs.
- `IReadOnlyList<LevelRef> FibConfluence()` — qualifying clusters as zone LevelRefs (kind FibConf, `quality` = score), plus `FibCluster FibClusterAt(int i)` with tfCount, famCount, score, nSwings and the witness bitmask.
- `int FibScoreAt(double price)` — point query (no clustering): witness groups within tol of a price (like DV-6.4 `FamiliesAt`).
- `bool FibSwing(int ds, out FibSwingInfo s)` — current anchor pair, direction, leg in ATR, confirm time; false when empty.
- `long FibRevision` — increments whenever any published set changes, so strategies rescan only on change.
- A2-33 hook: with `LevelStudyConfig.enabled` and Fib enabled, the host calls `levelStudyAdd` for FibRet/FibExt/FibConf on the first closed bar of each new trading day, as M-DVP DV-12.1 does.

---

## 11. Implementation order and PR breakdown (Coder)
Each code PR adds its new .CS files to `PLStudies.csproj` as `Compile Include` (deliberate csproj change only; never the editor's automatic rewrites) and to the test suites' compile lists.

| PR | Content | Depends on | Done when |
|---|---|---|---|
| **PR-F1** | `_FibLevels.Function.CS` (MC-free): `EFibRatio`, `EFibRatioSet`, `EFibRatioKind`, `EFibConfMode`, `EFibWitness`, `FibRatios`, `FibSwingTracker`, `FibLevelSet`, `FibClusterer`, `FibConfig` + `Validate`. No host changes | — | T-F01–F06, T-F11–F13 pass; parity T-F02 passes |
| **PR-F2** | Gate 0: `EGate0Family.Fib/MtfConfluence`, Variant 0..15, 60m RTH bucket, daily RTH bar feed, family 14/15 blocks in `candidates()`, G0-F Holm family and `G0F` rows, journal/pre-registration line, `_TestGate0` header text | PR-F1; `specs/gate0-prereg-fib-mtf.md` (Analyst) | T-F07–F09, F14, F16, F17, **F20 byte-identity** pass |
| **PR-F3** | `ELevelKind` append; `_CustomSignal` host: `FibConfig` property, lazy start, HtfClosedIndex feed, witness adapters, instrument detection, logging, outputs §10.3, A2-33 hook | PR-F1 (parallel with PR-F2) | T-F10, F15, F21 pass |
| **PR-F4** | `_FibLevelsTest.Strategy.CS` (all §10.2 inputs, full header incl. section 17) for the native checks | PR-F3 | compiles off-MC (`tests/SandboxCompile` pattern) |
| Analyst | Native checks N-F1–N-F8, then a docs PR updating the catalogue (§13) and the engines manual | PR-F2–F4 merged | results reported by count and sign |

---

## 12. Proposed — for Ettienne's confirmation
| ID | Choice | Proposed default | Alternative |
|---|---|---|---|
| P-1 | Extension convention | E(f) = A + f·D (beyond B, target projection) | DV-5.3 convention: f > 1 extends past A |
| P-2 | Gate-0 Fib timeframes | 30m, 60m, daily (RTH) | add 15m; or 30m + daily only |
| P-3 | 60m bucket alignment | RTH-anchored from 09:30 (last bucket 15:30–16:00 is 30 min) | clock-aligned (first bucket 09:30–10:00 is 30 min) |
| P-4 | Daily stream template for strategies | RTH day-session template for parity with Gate 0 | allow Globex daily as is (logged) |
| P-5 | Confluence tolerance | max(2 ticks, 0.15 × ATR14 of the lowest Fib timeframe, 30m) | Keller's 0.30 × ATR on 5m (Gate-0 σ) |
| P-6 | Self-calibrated leg filter | ATR term 1.5 on by default; percentile term available but off (0) | percentile on (e.g. 0.5 = median leg) |
| P-7 | G0-c BackAdjusted arm | families 14/15 not in the ~BA cohort in v1 | include with the splice shift |
| P-8 | Variant 0 overview | stays families 1..13 (byte-identical) | include 14/15 |
| P-9 | Report-only control | CONF_NOFIB (other families agreeing, no Fib) journaled outside Holm | none |
| P-10 | Holm | separate G0-F family, m = 10; the 36-type family unchanged | fold into one family (m = 46), which changes every earlier pHolm |
| P-11 | Pivot strengths | 5 / 4 / 3 on 30m / 60m / daily, look 8 × strength | Keller-style doubling (e.g. 20/40/80 on one timeframe) |
| P-12 | Ratio set | StandardExt: 0.236, 0.382, 0.5, 0.618, 0.786, 1.272, 1.618 | Core (0.382/0.5/0.618) to cut the type count |
| P-13 | Witness groups | VP, VWAP/AVWAP, PriorDay (incl. IB/ON) in Gate 0; DVP optional in strategies only | split PriorDay into PriorDay and IB/ON |
| P-14 | Build timing | **Settled (Ettienne, 2026-12-15, t932u): build now**, although the 2026-11-08 request put it after several workable signals | — |

---

## 13. Catalogue and index changes
- This PR adds a **G0-F** row to the catalogue module table (`specs/trading-idea-catalogue.md` §2, after the Gate0 row) and a §8 build-order row, both marked "spec draft". `docs/trading-idea-catalogue.pdf` is not regenerated here.
- Rows that should change once code lands (not edited here): **Gate0** (families 14/15, G0-F Holm family); **F-CONF** (pointer to the Fib confluence for Fib-based confluence); **YV-04** "Needs" ("✓ M-SWING (fib from last swing)" → G0-F `FibLevels`; its 0.705/0.886 zone is outside the standard set and would need Custom or Wide); **A2-33 harness** (FibRet/FibExt/FibConf kinds); engines manual (new §5 entry for G0-F).
