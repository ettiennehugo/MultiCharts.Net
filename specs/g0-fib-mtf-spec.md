# G0-F spec: Fibonacci level family and multi-timeframe confluence for Gate 0

> **Percent inputs are fractions (0–1), per PR #200.** This spec has one percent-style input, `FibMinLegPctl` (0–1). Fibonacci ratios (0.382, 1.618, …) are ratios of a swing, not percentages, and are written as decimals throughout.

**Rev 1.3 (draft), Tuesday 2026-12-15 (ET).** Prepared by Analyst (Grok Bot) for Coder. Coder reviews this spec, then implements it. **Docs only:** this PR changes no code and does not touch `PLStudies.csproj`. Ettienne merges.

**Request.** Ettienne asked on 2026-11-08 for a G0 spec that adds a Fibonacci level family and a multi-timeframe (MTF) confluence mode. On 2026-12-15 (t932u) he asked for it to be started now and driven to completion with Coder (P-14, settled).

**Base.** `origin/main` @ `19a9970` (the #213 merge). Every `file:line` below was read at that SHA.

**Status words.** **Decided** = fixed by an earlier Ettienne decision or a standing rule (cited). **Spec choice** = Analyst's default, open to Coder review. **Proposed (P-n)** = needs Ettienne's confirmation; listed with a recommendation in §12. The pre-registration note `specs/gate0-prereg-fib-mtf.md` (rev 1.2) records the Gate-0 constants and is part of this PR.

## Changelog
| Rev | Date | Change |
|---|---|---|
| 1.0 (draft) | 2026-12-15 | First draft. |
| 1.1 (draft) | 2026-12-15 | Pre-registration note `specs/gate0-prereg-fib-mtf.md` added; P-14 marked settled (Ettienne, 2026-12-15). |
| 1.2 (draft) | 2026-12-15 | Coder review of 96d7aa6 (22 comments, all checked against 19a9970). **Blockers fixed:** (1) Variant 15 gets a separate, never-registered witness list built as if families 1..13 were enabled (§5.1); (2) registered types per variant and mode, including ControlRT/ControlFL (§4.1); (3) Holm m = 10 on Variants 14/15, report-only rows in a separate unregistered aux study (§5.6); (4) separate `G0F PRE-REGISTERED` line on Variants 14/15 only (§8); (5) the G0-c shadow never allocates or feeds the Fib core and BackAdjusted is refused on 14/15 (§2.5); (6) strategy host in `_CustomSignal` with a virtual `fibWitnesses` hook overridden by the VP bases, typed accessor per group (§5.1.2, §7.2). **Non-blockers:** pivots now come from hosted `_PriceActionEngine` instances through their MC-free `Add()` (no mirrored tracker; warm-up = `IsWarm`) and ATR_τ is that engine's `Atr` (§2.1, §2.4); rounding is `Math.Round(x / tick) * tick` (to-even, the Gate-0 convention); DV-5.2 wording; percentile rank and history defined; "strictly after" test; study key unchanged; 60m P-3 options restated against the clock-aligned `Gate0Bucket`; no near filter in Gate 0 (stated); Data1/stream validation; HtfStreams rule; daily-session label from typed sessions; `InstrumentError.Fail` signature and null-profile scope; test placement (region extraction, MtfTests feed, InstrumentTests, GxMcCompile); §11 no stacked PRs; every new default added to §12 with a recommendation. |
| 1.3 (draft) | 2026-12-15 | Coder re-review of e595627. **N1 (remaining part of B2):** the Gate-0 daily bar gets its real close time (the close time of the session's last RTH bar, on every day incl. half-days and early-ending data), not the trading-day date, so a daily swing confirmed at the close of session D is first registered at the open of D+1 (new §3.1 rule, §2.3, §4.2, T-F08 daily case, T-F07). **N2:** Data1 with `FibUseData1` must be Regular Minute ≥ 5, Hour or Day; Tick, Second, Minute < 5 and non-Regular Data1 are refused with a named error (§10.2). **N3:** the aux `Analyse` result's own `pHolm` and `verdict` are cleared, and `G0F REPORT` lines carry no verdict (§5.6, T-F19). Prereg bumped to rev 1.3. |

---

## 0. Scope, what exists, and standing rules

### 0.1 What "G0" is today
G0 is **Gate 0**: the level-family measurement harness. `Gate0Engine` (`_Gate0.Function.CS`, pure C#, no MultiCharts types) is hosted only by `_TestGate0`. It re-aggregates closed Data1 bars (1-tick, N-second or 1-minute; guard `Gate0Data1.Check` L56) into RTH-only 1m/5m/15m/30m buckets, builds the level families of each RTH session at the RTH open, and feeds them to a hosted `_LevelStudy` (A2-33: 20 matched controls at 0.9–1.1× distance, paired edge, Holm, quality terciles, Kaplan–Meier). It also runs the G0-b canaries.

| Item | Where (origin/main @ 19a9970) |
|---|---|
| Families enum `EGate0Family` (0 = All, 1..13) | `_Gate0.Function.CS` L29 |
| Type list `AllTypes` (36 types; Holm m = 36, AV_OPEN retired by #44) | `_Gate0.Function.CS` L399–405 |
| `Configure()`: shared `PreRegistration()` line for every study run (L559); G0-c shadow `m_ba` = copy with the same variant (L560–565) | `_Gate0.Function.CS` L555–567 |
| Variant validation (level study 0..13; BackAdjusted only in EventStudy) | `_Gate0.Function.CS` L542–544 |
| `Fam(f)` = `variant == 0 \|\| variant == (int)f` | `_Gate0.Function.CS` L579 |
| Only other `Fam()` use outside `candidates()`: 1m RTH bars kept for the HVN/LVN h_cv arm | `_Gate0.Function.CS` L771 |
| Candidate builder `candidates()` (one block per family, gated by `Fam()`; `addQ(type, price, age, quality)`, ages 1..`MaxAge` = 15) | `_Gate0.Function.CS` L877–950 |
| `registerLevels`: ControlFL / ControlRT shift and prefix `FL:` / `RT:`; `Math.Round(px / tick) * tick`; key `type@price#no`; `study.AddLevel` | `_Gate0.Function.CS` L986–1009 |
| G0-c `baCapture` turns the shadow's candidates into `<T>~BA` rows | `_Gate0.Function.CS` L1024–1030 |
| `Finish()`: `Analyse` → `HolmFixed(a2l, AllTypes.Length)` → Verdict / Summary lines → paired-edge rows (`r.Line()`) | `_Gate0.Function.CS` L1051–1090 |
| `Gate0Bucket` is clock-aligned (`EndOf` rounds the close time up to a multiple of the bucket length) | `_Gate0.Function.CS` L262–275 |
| `Gate0Session` (`rthO/H/L/C`, `ibH/L`, `onH/L`, `poc/vah/val`, `vwap`) | `_Gate0.Function.CS` L289–310 |
| `ELevelKind` (append-only; last member `DvpConf`) and `LevelRef` | `_LevelRef.Function.CS` L15–17, L20ff |
| M-MTF closed-bar rule `_MtfMath.BarZeroClosed` / `ClosedIndex`; host `HtfStreams` (set by the derived strategy), `HtfClosedIndex`, `HtfClosedBar`, same-instrument and session checks | `_MtfMath.Function.CS` L29–45; `_CustomSignal.Strategy.CS` L3514–3541, L3572–3605 |
| `_PriceActionEngine`: MC-free `Add(barNumber, time, o, h, l, c, v)` (L270), pivots only once `IsWarm` (L280, L394: atrLength TRs and volumeLength volumes seen), `OnRoll` (L252), `LastHigh/LastLow/High/Low` (L295–298), `Atr` (SMA of TR, L190), config L49–80 (`history = 50`), tie rule L414–418, fractal L420–434, Futures preset tie rule `LeftInclusive` L84 | `_PriceActionEngine.Function.CS` |
| Strategy-side witness sources: `CurrentVwap1..3`, `CurrentVwap1Sigma..3Sigma`, `OwnCompletedProfiles` on `_VolumeProfileBase` (L1832–1844, L984); `Session` (`SessionStats`: `priorRthHigh/Low/Close`, `ibHigh/ibLow/ibComplete`, `ethHigh/ethLow`) and `PriorRthProfile()` on `_VolumeProfileFuturesBase` (L388–396, L417, L551); existing virtual-hook precedent `entryGateLevels` (`_CustomSignal` L3198, overridden at `_VolumeProfileFuturesBase` L566); DVP rails `dvpRails(ds)` (`_CustomSignal` L528) | as listed |
| M-DVP Fib lattice (pre-registered 24-ratio set, MostRecentPivot anchor) and the weightless family-count confluence | `specs/m-dvp-spec.md` §5 (DV-5.1–5.5), §6 (DV-6.1–6.5) |
| Instrument profile and errors: `EAssetClass` (L29), `InstrumentError.Fail(Action<string> errorSink, InstrumentSubject s, string reason, string detail, string action)` writes the Error line and throws (L110–116); `InstrumentProfileOf(ds)` returns null when profiles are off (`_CustomSignal` L4566) | `_InstrumentProfile.Function.CS`; `_TestGate0` L231–265 |

### 0.2 What this spec adds (and what it does not)
1. **Family 14, `Fib`:** Fibonacci retracement and extension levels from confirmed swings, computed **per timeframe**.
2. **Family 15, `MtfConfluence`:** clusters where Fib levels from **2+ timeframes**, or Fib levels and **other G0 families** (volume profile, VWAP, prior-day/structure levels), agree within a tolerance; scored by a weightless witness count.
3. **One core file, `_FibLevels.Function.CS`,** used by both hosts: `Gate0Engine` (event study, `_TestGate0`) and `_CustomSignal` (strategies). No parallel engine: pivots come from hosted `_PriceActionEngine` instances (unchanged), the anchor rule is M-DVP DV-5.2, the clusterer is M-DVP DV-6.2, and the strategy HTF feed is M-MTF `HtfClosedIndex`.

**Not changed:** the user's PriceAction library (standing rule), `_PriceActionEngine` (used, not edited), the M-DVP lattice and its pre-registered 24-ratio set, Gate-0 families 1..13, their types, keys, controls, Holm m = 36, the shared `PreRegistration()` line, and the G0-b canaries. Variants 0..13 and every canary must stay **byte-identical** (§9.1 T-F20).

### 0.3 Standing rules that bind this spec
| Rule | How it applies here |
|---|---|
| Percent inputs are fractions 0–1 (2026-12-09, #200) | `FibMinLegPctl` 0–1. Tolerances are ATR fractions or ticks. No /100 anywhere. |
| No enums or API members as strings | Ratios are a `[Flags]` enum with a typed value table; timeframe slots, modes and witness groups are enums. `ToString()` is used for journal output only, never parsed. MC status via the typed members `htfBarZeroClosed` already uses; sessions via `IInstrument.Sessions` → `_MtfMath.Session`. |
| PriceAction library unchanged | `_PriceActionEngine` is hosted through its existing MC-free `Add()`; no API change. |
| Engines run only when used | Gate 0: allocated only for Variant 14/15 and never in the G0-c shadow; strategies: only when `FibConfig.enabled` (§7). |
| Self-calibrate from history while running | Minimum swing size and confluence tolerance are ATR fractions of ATRs computed live; optional leg-size percentile calibrates on the run's own swings (§2.4). No per-symbol lookup tables. |
| Instrument auto-detection via IInstrument / M-INSTR, config logged, clear exceptions | §6. |
| Logging per line with `File.AppendAllText` | Through the existing sinks (Gate0 `journal/warn/debug/error`; `_CustomSignal` trace writer). No `StreamWriter` (§8). |
| New .CS files need a `PLStudies.csproj` Compile Include | Coder adds the include in the code PRs (§11). This spec PR does not touch the csproj. |
| Individual native inputs, not input classes (2026-11-08) | Strategies expose the individual `[Input]`s of §10.2. `FibConfig` is an internal engine config set from them in code (same as `DvpConfig`), never an `[Input]`. |
| HtfClosedIndex rule | An HTF bar is closed iff `Status == Close`, or `Status == None` and the Data2 time ≤ the Data1 time (§3.2). |
| No stacked PRs | Each code PR is based on main and opened (or rebased) only after its dependency has merged (§11). |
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
- Presets (`FibRatios.Mask(EFibRatioSet)`): **Standard** = R236|R382|R500|R618|R786; **Core** = R382|R500|R618; **StandardExt** = Standard|X1272|X1618 (**default, P-12**); **Wide** = StandardExt|R886|X2000|X2618; **Custom** = the `FibRatioMask` input (an int of `EFibRatio` bits). `FibRatioMask` is read only when the set is Custom; Validate fails when Custom has mask 0 or bits outside the defined flags.
- 0 and 1 (the swing ends B and A) are **not** emitted: they are the pivots themselves, which are not a Fibonacci claim.

### 1.2 Level formula (per swing A → B)
B is the newer anchor, A the older one (§2.2). Let D = B − A (positive for an up-leg, negative for a down-leg).
- **Retracement** of ratio f: `L(f) = B − f·D`. This is the M-DVP DV-5.3 convention (f = 0 at B, f = 1 at A); for an up-leg the levels sit below B.
- **Extension** of ratio f: `E(f) = A + f·D`, i.e. beyond B in the leg's direction (projection target convention). **(P-1)**
- **Rounding:** every level price is `Math.Round(x / tick) * tick` (the .NET default, midpoint to even), the same expression Gate 0 uses for HVN/LVN (L925–926) and in `registerLevels` (L1007). Both hosts use it, so a level rounds identically in Gate 0 and in strategies, and `registerLevels` re-rounding is a no-op.

---
## 2. Swings and anchors (deterministic, no repaint)

### 2.1 Pivots: hosted `_PriceActionEngine` per timeframe
For each Fib timeframe τ the core owns one `_PriceActionEngine` and feeds it closed τ-bars through the existing MC-free entry point `Add(barNumber, time, o, h, l, c, v)` (L270). Config (set in code, never an input), following the DV-5.1 hosting pattern:
`PriceActionConfig { enabled = true, pivotMode = Fractal, layers = 1, minBreakoutLayer = 0, strength = s_τ, tieRule = <§6>, atrLength = 14, volumeLength = 14, candles = false, history = 50 }` (`minBreakoutLayer = 0` is required by `Validate` when `layers = 1`, as DV-5.1 notes).
- The fractal rule, tie rule and closed-bar commit are the engine's own (L414–434): the middle bar of the last 2s+1 closed τ-bars is a pivot when it beats the s bars on each side. Pivots are immutable; `extremeBar/extremeTime` = the middle bar, `confirmBar/confirmTime` = the bar that completed the window.
- **Warm-up is the engine's `IsWarm`** (L280, L394): no pivot is produced until 14 true ranges and 14 volumes have been seen on that τ since the start or the last `OnRoll`. The first possible pivot therefore confirms on the τ-bar max(14, 2s+1) after the start. This is stated so nobody expects pivots during warm-up.
- `history = 50` pivots per side is enough: the anchor (§2.2) reads only the latest pivot of each side and the latest opposite pivot before it.
- Why not a mirrored tracker (rev 1.0–1.1): `_PriceActionEngine` already has an MC-free `Add()`, so a second implementation of the same rule would be a parallel engine with a parity risk (the review's warm-up trap). Hosting it costs only test wiring (§9.1).

### 2.2 Anchor (DV-5.2 with endBar = the latest closed τ-bar)
DV-5.2 is written for the as-of-t−1 DVP snapshot. Here it is applied with **endBar = the latest closed τ-bar t** (equivalent for the latest closed bar, not verbatim):
- **B** = the most recently confirmed pivot of either side with confirmBar ≤ t. Ties in confirmBar go to the later extremeBar, then to the high.
- **A** = the confirmed pivot of the opposite side with the latest extremeBar **before** B's extremeBar.
- Both extremeBars must be within `FibLookMult · s_τ` τ-bars of t (inclusive). If not, the swing is **empty**. No fallback to an older pair.
- **Minimum leg:** |D| ≥ max(`FibMinLegAtr` · ATR_τ, the percentile threshold of §2.4); otherwise the swing is empty. ATR_τ is the value as of bar t.
- Up-leg when B is a high (A low → B high); down-leg when B is a low. One swing per timeframe in v1.

### 2.3 Confirmation lag and as-of time (stated)
- A pivot of strength s on τ is known at the **close of the s-th τ-bar after the extreme bar** (30m, s = 5 → 2.5 h; 60m, s = 4 → 4 RTH hours; daily, s = 3 → 3 sessions).
- A swing and its levels get `createdTime` = the confirming τ-bar's **real close time**: the time of the Data1 bar that closed the τ bucket (strategies: the τ-bar's own time, which MultiCharts stamps at the bar's end; hourly τ-bars of clock-aligned 60m likewise). **The daily bar's time is never a date at 00:00** (a trading-day date would put createdTime before that session's 09:30 open and let the swing be used in its own confirming session); in Gate 0 it is the close time of the session's last RTH bar (§3.1). The daily confirmation lag of s sessions therefore ends at the close of that session, not at its midnight.
- **Usable strictly after createdTime.** Strategies: the confirming τ-bar becomes closed on some Data1 bar k (under the §3.2 rule); the new set is published on Data1 bar k+1, and bar k still sees the previous set (test T-F22). Gate 0: the set is used from the first RTH open strictly after createdTime; for a daily swing confirmed at the close of session D that is the open of D+1, never the open of D (T-F08).
- **No repaint:** levels change only when a new pivot confirms, a swing leaves the lookback, or ATR_τ changes the leg-filter outcome on a new τ-bar. An anchor change creates a new set with a new `swingId`; the old set is retired, never edited. Rebuilding from history truncated at any time T gives exactly the live set at T (T-F06).

### 2.4 Self-calibration
- **ATR_τ = the hosted engine's `Atr`** (SMA of true range over `atrLength` = 14 τ-bars, NaN until warm; `OnRoll` restarts it and skips the splice true range). Both hosts use the same source, so Gate 0 and strategies agree. Gate 0's own `m_atr5/m_atr30/m_atrD` are not read or changed by the Fib core. **(P-24)**
- **Optional leg percentile** (`FibMinLegPctl` = p, fraction 0–1; 0 = off):
  - History per τ: |D| / ATR_τ of every anchor pair that **passed the lookback test**, recorded **before** the leg filter (so the history does not depend on the filter it calibrates), keeping the last `FibLegCalibN` (= 50) pairs; a pair is recorded once, when its B first becomes the anchor.
  - Threshold: sort the history ascending; rank = ⌈p · n⌉ (1-based, clamped to 1..n); threshold = that value × the current ATR_τ.
  - Until n ≥ 20 the percentile term is 0 and `FIB CALIB warming tf=…` is journaled once per τ.
  - The history restarts at a roll.

### 2.5 Rolls (A2-39 Reset) and the G0-c shadow
- At a futures roll (Gate 0 `Gate0Bar.roll`; strategies `rollOn(ds)`), the core calls `OnRoll` on every hosted engine and clears swings and the leg history (A2-39 Reset, like every other multi-session Gate-0 source). Events on the roll session ±1 are dropped by the existing Gate-0 filter.
- **G0-c shadow (P-7):** the Fib core is allocated only when `!m_shadow`, so the shadow `m_ba` never allocates or feeds it and its `candidates()` never contain FIB or CONF rows. In addition, `Configure()` returns the error "G0-c RollArm BackAdjusted is not available for Variant 14/15 (G0-F v1)" when `rollArm == BackAdjusted` and the variant is 14 or 15 (P-26). No `FIB~BA` / `CONF~BA` rows exist in v1 (tests T-F09b, T-F20).

---

## 3. Timeframes and closed-bar feeds

### 3.1 Gate 0 (event study)
Gate 0 keeps building its own RTH buckets from closed Data1 bars (it predates VPB-8; families 1..13 depend on it). A Fib τ-bar is only ever a bucket Gate 0 has already closed (stamped end reached, or a bar of a later bucket arrived), the Gate-0 equivalent of the HtfClosedIndex rule.

Gate-0 Fib timeframes (constants, **P-2**): **30m** (the existing RTH 30m buckets), **60m**, and **daily** (the RTH session bar `rthO/H/L/C`, fed when `closeRth` closes the session).
- **Daily bar time (N1):** the daily engine is fed with bar time = **the Eastern close time of the session's last RTH bar**, which the Fib core tracks itself (the last RTH Data1 bar seen for `m_cur`; no new field on `Gate0Session`). This equals 16:00 on a normal day and the early close on a half-day, and it is the last available bar when data ends early. It is never `Gate0Bar.day` (a date at 00:00) and never the time of the bar on which `closeRth` runs. Pivots, `confirmTime` and `createdTime` of daily swings are therefore real session-close times (§2.3), so the RTH open of the confirming session is before createdTime and the swing is first registered at the next session's open. The rule does not depend on when `closeRth` runs. The session's trading day is kept only as the age key (date part).
- **60m alignment (P-3).** `Gate0Bucket` is clock-aligned (`EndOf`, L268–270). Two options:
  - **Clock-aligned (recommended):** reuse `new Gate0Bucket(60)`, fed with RTH bars only, as the 30m bucket is. RTH 60m bars are 09:30–10:00 (a 30-minute first bucket, journaled `short=1`), 10:00–11:00, …, 15:00–16:00. No new aggregator; hour boundaries match a 60m MultiCharts series on a Globex template for every bar after 10:00.
  - **RTH-anchored:** a new aggregator in the core with buckets starting at 09:30 (last bucket 15:30–16:00 is 30 minutes). `Gate0Bucket` cannot be reused.
  - Either way the 60m bucket is allocated only for Variant 14/15. Half-day sessions end with whatever bucket is open at the early close.
- 15m and 5m are not Fib timeframes in v1 (Trader Dale: not lower than 30m).

### 3.2 Strategies (`_CustomSignal` host)
Strategies use native MultiCharts series (M-MTF, VPB-8; no internal HTF bar building).
- **HtfStreams:** the host does **not** edit `HtfStreams` (a property the derived strategy sets, L3514). `FibConfig.Validate` fails when a configured Fib stream is not listed in `HtfStreams`, so the existing same-instrument and session checks (L3574–3605) always run on it.
- **Feed:** on every Data1 closed bar, for each Fib stream ds: `i = HtfClosedIndex(ds)`, closed under the M-MTF rule (**an HTF bar is closed iff Status is Close, or Status is None and its time ≤ the Data1 time**, `_MtfMath.BarZeroClosed`). Its bar number n = `BarsOfData(ds).CurrentBar − i`. The sequencing is a small MC-free class in the core, `FibHtfFeed` (§9.1 T-F10): given n and the last fed number m, it returns *skip* (n ≤ m), *feed one* (n = m + 1), or *replay* (n > m + 1: the host feeds the missed closed bars oldest-first via `HtfClosedBar(ds, ago, …)` with ago = n − k + i for k = m+1..n). Each bar number is fed exactly once.
- A forming HTF bar (`HtfForming`) is never fed.
- Data1 as a Fib timeframe only when `FibUseData1 = true` (default false); Data1 bars are fed at their close. Validation (§10.2) caps the total at 3 timeframes and requires Data1 of at least 5 minutes.
- **Daily session label (P-4):** `FIB CONFIG` writes `dailySession=RTH|Other|Unknown` for the stream in the daily slot (if any), computed from `IInstrument.Sessions` mapped to `_MtfMath.Session` (the `mtfSessions` path `checkHtfSessions` uses): RTH when every session's start and end equal the Data1 profile's RTH start and end, Other otherwise, Unknown when the session list is unavailable. It is a **label only**; it changes no behaviour.
- **60m stream alignment:** for parity with the recommended clock-aligned Gate-0 60m, the strategy 60m stream should be on the instrument's default (Globex) template, whose 60m bars end on the hour. The native checks use that set-up (§9.2).

---

## 4. Family 14 `Fib` and family 15 `MtfConfluence` in Gate 0

### 4.1 What each variant registers
`EGate0Family` **appends** `Fib = 14, MtfConfluence = 15` (existing ordinals unchanged). Level-study Variant validation becomes 0..15. **Variant 0 (All) keeps families 1..13 only (P-8):** `Fam()` is unchanged, and the Fib blocks in `candidates()` are gated by `variant == 14` / `variant == 15` explicitly (plus `m_fib != null`), not by `Fam()`.

| Variant | Mode | Registered with `study` (Holm G0-F, m = 10) | Report-only (aux study, §5.6) |
|---|---|---|---|
| 14 | EventStudy | the 7 FIB types | the 7 FIB types split by τ |
| 15 | EventStudy | the 3 CONF types | `CONF_NOFIB` |
| 14 / 15 | ControlFL | the same types, shifted and prefixed `FL:` by the unchanged `registerLevels` | none |
| 14 / 15 | ControlRT | the same types, random prior-session closes, prefixed `RT:` | none |
| 14 / 15 | Strategy | not runnable: `_TestGate0` still throws "use EventStudy/Control*/Canary" | — |
| 14 / 15 | Canary | invalid: the canary Variant ranges are unchanged (0..8, 100..123, 130..133) | — |

- **Variant 15 computes Fib levels internally** (for every τ) as cluster members but **does not register** the FIB types.
- Variant 14 does not run the clusterer.
- In both, families 1..13 register nothing (`Fam()` is false for them), as for any single-family variant.

### 4.2 Variant 14 candidates
At each RTH open, for each τ with a non-empty swing whose createdTime is before the RTH open bar (so a daily swing confirmed at session D's close is first registered at the open of D+1, §3.1), for each ratio of the Gate-0 set (**StandardExt**, 7 ratios, constant): `addQ(type, price, age, quality)` with
- **type** = `FIB_236`, `FIB_382`, `FIB_500`, `FIB_618`, `FIB_786`, `FIB_X1272`, `FIB_X1618` (pooled across τ);
- **age** = the number of sessions from the session in which B confirmed to the registering session (prior session or overnight before this open = 1); the existing `addQ` filter keeps 1..`MaxAge` (15);
- **quality** = |D| / ATR_τ (leg size in ATRs), for the existing quality terciles;
- **key:** unchanged. `registerLevels` builds `type@price#no` as today (L1008). τ and swingId are not in the key; they are kept in a parallel list (§5.6) that never touches `registerLevels`, so keys of families 1..13 stay byte-identical.
- Exact duplicates (same tick price and type, different τ) register once, keeping the higher τ. **Spec choice.**
- **No near filter in Gate 0** (as for families 1..13; only `MaxAge` and the matched-control design apply). Strategies have `FibNearAtr` (§10.2), so the hosts differ here on purpose (P-16).

---

## 5. Confluence (family 15)

### 5.1 Witnesses
```csharp
public enum EFibWitness { FibTf1 = 0, FibTf2 = 1, FibTf3 = 2, VolumeProfile = 3, Vwap = 4, PriorDay = 5, Dvp = 6 }
```
FibTf1..3 are the Fib levels (all ratios of the set) of the 1st, 2nd and 3rd timeframe slot (§10.2 order).

#### 5.1.1 Gate 0: a separate, never-registered witness list
On Variant 15, `Fam()` is false for families 1..13, so `candidates()` holds none of their levels. The core therefore gets a **separate witness list** built at the RTH open:
- `candidates()` is refactored to take the family predicate as a parameter: the registration path passes `Fam` (unchanged behaviour, byte-identical, T-F20); the witness path passes a predicate that is true for PriorProfile, NakedPoc, IbEdge, Overnight, Avwap, Vwap, Weekly and CompositeVa **regardless of variant** (HvnLvn is included for its base HVN/LVN types; its h_cv sensitivity arm needs the 1m bars that L771 keeps only when `Fam(HvnLvn)`, so `HVN_HCV`/`LVN_HCV` are dropped from the witness list by type).
- Witness types and groups: **VolumeProfile** = POC, VAH, VAL, NPOC, WPOC, WVAH, WVAL, CVAH, CVAL, HVN, LVN; **Vwap** = VWAP, VWAP+1, VWAP−1, AV_PH, AV_PL, AV_WK, AV_MO, AV_PC; **PriorDay** = IBH, IBL, ONH, ONL plus the prior RTH high, low and close from `p1.rthH/rthL/rthC` (added only in the witness path, internal names `PDH/PDL/PDC`).
- Not witnesses: SP*, DV*, GMM*, SIG*, the HCV arms.
- The witness list is **never** passed to `registerLevels`, `study` or the aux study as levels; it only feeds the clusterer. `CONF_NOFIB` uses the same list.
- Witness prices are rounded like levels (§1.2) before clustering.

#### 5.1.2 Strategies: typed accessor per group
The host calls one virtual hook on each Data1 closed bar: `protected virtual void fibWitnesses(FibWitnessList w)` on `_CustomSignal` (same pattern as `entryGateLevels`, L3198 / L566). Each override calls `base` first, then adds its groups if the matching `FibWitness*` input is true. NaN, ≤ 0 or "not seen yet" (0) values are skipped.

| Group | Where | Typed accessors |
|---|---|---|
| Dvp | `_CustomSignal` (default body) | `dvpRails(ds)` for each DVP stream, only when the DVP engine is enabled (`FibWitnessDvp`) |
| Vwap | `_VolumeProfileBase` override | `CurrentVwap1`, `CurrentVwap2`, `CurrentVwap3`, and each ± `CurrentVwap1Sigma` / `CurrentVwap2Sigma` / `CurrentVwap3Sigma` (a slot that is Disabled returns NaN and is skipped) |
| VolumeProfile | `_VolumeProfileBase` override | `OwnCompletedProfiles(1)[0]` → `poc`, `vah`, `val` (completed profile only, P-25) |
| VolumeProfile (futures) | `_VolumeProfileFuturesBase` override | replaces the base VP entries with `PriorRthProfile()` → `poc`, `vah`, `val` when it is non-null |
| PriorDay | `_VolumeProfileFuturesBase` override | `Session.priorRthHigh`, `priorRthLow`, `priorRthClose`; `Session.ibHigh`, `ibLow` when `ibComplete`; `Session.ethHigh`, `ethLow` when > 0 |

- On a strategy deriving directly from `_CustomSignal`, only the FibTf groups (and Dvp if enabled) exist; `FibConfMode = FibPlusFamily` then fails Validate with "no non-Fib witness group available on this base".
- M-AVWAP anchors and HVN/LVN are not strategy witnesses in v1 (P-25).
- The Fib engine never switches another engine on. Active groups are logged in `FIB CONFIG witnesses=…`.

### 5.2 Tolerance (self-calibrating)
`tol = max(FibConfTolTicks · tick, FibConfTolAtr · ATR_base)`, where ATR_base = ATR_τ of the **FibTf1** slot (Gate 0: the 30m engine's `Atr` as of the last closed 30m bucket before the RTH open, frozen for the session; strategies: as of the last fed FibTf1 bar). **(P-5)**

### 5.3 Clustering (M-DVP DV-6.2, deterministic and weightless)
Over all candidates (Fib levels plus the witness levels of §5.1, each at its rounded price):
1. For every unclaimed candidate c: `F(c)` = distinct witness groups among unclaimed candidates within tol of c (inclusive), `K(c)` = their count.
2. Seed = max F, then max K, then min |P − ref| (Gate 0: ref = the RTH open bar's open; strategies: the last Data1 close), then the lowest price.
3. The cluster = every unclaimed candidate within tol of the seed. Claim them and repeat until none are left.
4. Cluster price = seed price; `lo/hi` = min/max member price.
Output is independent of candidate order (T-F12).

### 5.4 Scoring
`tfCount` = distinct FibTf groups (0..3); `famCount` = distinct non-Fib groups (0..4); `score` = `tfCount + famCount` (weightless, as DV-6.5; no weights, following Keller's withdrawal of the published weights); `nSwings` = distinct swingIds (diagnostic).

### 5.5 Qualifying clusters and types
```csharp
public enum EFibConfMode { MtfOnly = 0, FibPlusFamily = 1, Any = 2 }
```
A cluster must contain at least one Fib level and have `score ≥ FibConfMinScore` (2, P-15). Then:
| Mode | Qualifies when |
|---|---|
| MtfOnly | tfCount ≥ 2 |
| FibPlusFamily | tfCount ≥ 1 and famCount ≥ 1 |
| Any (**default, P-17**) | tfCount ≥ 2 or famCount ≥ 1 |

Gate 0 (mode fixed at Any) registers qualifying clusters under three **disjoint** types: `CONF_MTF` (tfCount ≥ 2, famCount = 0), `CONF_FIBFAM` (tfCount = 1, famCount ≥ 1), `CONF_MTF_FAM` (tfCount ≥ 2, famCount ≥ 1). Quality = score, age = 1 (rebuilt each RTH open).
**Report-only control `CONF_NOFIB` (P-9):** clusters of the witness list alone (no Fib member) with famCount ≥ 2, built by a second clustering pass over the witness list only; it shows whether Fib adds anything over the other families' own agreement.

### 5.6 Holm, report-only rows and result lines (Gate 0)
- **Registered types:** `G0fTypes = { FIB_236, FIB_382, FIB_500, FIB_618, FIB_786, FIB_X1272, FIB_X1618, CONF_MTF, CONF_FIBFAM, CONF_MTF_FAM }` (a new static list; `AllTypes` is unchanged).
- **Holm:** in `Finish()` the call becomes `HolmFixed(a2l, variant == 14 || variant == 15 ? G0fTypes.Length : AllTypes.Length)`. On Variants 14/15 the main `study` holds only G0-F types, so G0-F m = 10 is applied to them (fixed, conservative, as for the 36-type family). For every other variant the call is unchanged (m = 36).
- **Report-only rows** never go through `study`:
  - A second `_LevelStudy fibAux` is created on Variants 14/15 in EventStudy mode only, with the same config, session reference and 5m bars as `study` (the `baStudy` pattern, L561).
  - It receives the per-τ split levels (Variant 14: the same candidates typed `FIB_<ratio>@30m`, `@60m`, `@D`, from the parallel τ-keyed list; duplicates are not merged here) and `CONF_NOFIB` (Variant 15), each with key `type@price#no` numbered after the main candidates.
  - In `Finish()`, `fibAux` is finished, analysed and scored by the same paired-edge path (`Analyse` → `PairedReaction` → `ScoreEdge`), with **no Holm call** by `Gate0Engine`. `_LevelStudy.Analyse` itself runs its own Holm and sets `verdict` on every type it returns (L234–235), so after `Analyse` the aux rows' `pHolm` is **cleared to NaN** and their `verdict` **cleared to ""**; neither is read again. `ScoreEdge` fills the aux `Gate0Result` the same way as the main rows, but its verdict is not used.
  - Its rows are written **only** as `G0F REPORT …` journal lines (type, levels, touches, pairs, edge, t, p, CI; **no pHolm and no verdict**). They are never added to the result list, never written as `r.Line()` or A2-33 `Summary` lines, and are filtered by DevEnd and the roll window like the main events.

---
## 6. Instrument auto-detection and per-instrument config
- The host reads `InstrumentProfileOf(1)` (M-INSTR, built from `IInstrument`): asset class, root, tick, RTH window. The core itself is MC-free and receives these as plain fields; the class → tie-rule mapping is a static helper `FibInstrumentRules.TieRule(EAssetClass)` in its own region `// <fib-instr>` of `_FibLevels.Function.CS` (§9.1).
- **Future** (ES, NQ, MES, MNQ, …): tie rule `LeftInclusive` (= the Futures preset `_VolumeProfileFuturesBase` applies), roll reset on. **Stock / SpotFx:** tie rule `Strict` (Library preset), no roll handling. **(P-23)**
- **Index / Crypto / Unsupported:** `InstrumentError.Fail(errorSink, subject, reason, detail, action)` (L110–116), which writes the one Error line and throws `InstrumentException` itself; engine `FIB`, action "use a futures, stock or FX chart". Tick ≤ 0 is already refused by M-INSTR / `Gate0Engine.Configure` (L536–540).
- **Null profile** (`InstrumentConfig` off, `InstrumentProfileOf` returns null): refused **only** when the Fib core is needed, i.e. `_TestGate0` with Variant 14/15 or a strategy with `FibConfig.enabled`. Error line "FIB: instrument profile unavailable (InstrumentConfig.enabled is false); G0-F needs the profile for class and tick", then `InvalidOperationException` (there is no `InstrumentSubject` without a profile). Variants 0..13, canaries and strategies without Fib keep today's "no new refusal" behaviour.
- **No per-symbol tables:** ES and NQ use the same defaults; tolerances and leg thresholds scale through ATR and tick. `FIB CONFIG` records class, root, tick, tie rule, timeframes, strengths, ratio set (enum names), mode, tolerance terms, witness groups and `dailySession`.

---

## 7. Hosting and performance

### 7.1 Gate 0
The Fib core, its `_PriceActionEngine` instances, the 60m bucket and `fibAux` are allocated in `Configure()` only when `!m_shadow` and Variant is 14 or 15. For every other Variant nothing is allocated and no code path changes (T-F20).

### 7.2 Strategies: where the host lives (decision)
**The Fib host lives in `_CustomSignal`**, with the `fibWitnesses` virtual hook overridden by `_VolumeProfileBase` and `_VolumeProfileFuturesBase` (§5.1.2). Reasons:
- `HtfStreams`, `HtfClosedIndex`/`HtfClosedBar`, `rollOn(ds)`, `InstrumentProfileOf`, the trace writer, the A2-33 `levelStudyAdd` hook and the DVP rails all live in `_CustomSignal`. Putting the host there keeps the feed, lifecycle and outputs in one place, next to the M-DVP host it mirrors.
- The witness sources live in the VP bases. A virtual hook is the existing pattern for exactly this split (`entryGateLevels`: default on `_CustomSignal`, filled by `_VolumeProfileFuturesBase` from `Session` and `PriorRthProfile()`).
- A strategy on a plain `_CustomSignal` still gets Fib levels and MTF-only confluence. Hosting in `_VolumeProfileBase` would deny it Fib levels for no reason.

Details:
- `_CustomSignal` gets `protected FibConfig FibConfig` (no `[Input]`), created lazily like `DvpConfig`/`PriceActionConfig`. The engine starts in `StartCalc` only when `FibConfig.enabled`, and steps only on closed Data1 bars.
- `fibWitnesses` is called only when Fib is enabled and `FibConfMode` needs witnesses.

### 7.3 Cost
- Each closed τ-bar costs one `Add()`. Levels are rebuilt only when a swing changes.
- Clustering is O(n²) over n ≤ ~80 candidates and runs only at the RTH open (Gate 0), or in strategies when a swing changed or the rounded witness price set differs from the last one.
- No per-bar allocation: ring buffers and a pooled `LevelRef` list (the `DvpLattice` pattern).
- N-F8 reports the run-time ratio with and without the engine; there is no hard gate in v1.

---

## 8. Logging
All lines go through the existing per-line sinks (Gate0 `journal / warn / debug / error` delegates; the `_CustomSignal` trace writer, one `File.AppendAllText` per line). No `StreamWriter`, no held-open files.

| Line | Level | When |
|---|---|---|
| `G0F PRE-REGISTERED (spec g0-fib-mtf rev 1.3, prereg gate0-prereg-fib-mtf rev 1.3): …constants…; Holm G0-F m = 10 over <types>; report-only <types> outside Holm` | Journal | Gate 0 only, in `Configure()`, **only when variant is 14 or 15** (and `StudyMode && !m_shadow`), written after the unchanged shared `PreRegistration()` line. The shared line is not edited, so Variants 0..13 stay byte-identical. On 14/15 the G0F line states that its m = 10 replaces the shared line's m for this run. |
| `FIB CONFIG class=… root=… tick=… tie=… tfs=… s=… look=… minLegAtr=… legPctl=… legCalibN=… ratios=… mode=… tolAtr=… tolTicks=… minScore=… nearAtr=… witnesses=… dailySession=…` | Info | once at start |
| `FIB WARMUP tf=… need=…` / `FIB CALIB warming tf=…` | Info | once per τ |
| `FIB SWING tf=… id=… dir=Up/Down aT=… bT=… confT=… legAtr=… lagBars=…` | Journal | on every new swing |
| `FIB EMPTY tf=… reason=Lookback/MinLeg/Warmup` | Debug | when a swing becomes empty |
| `FIB CONF n=… top: score=… tf=… fam=…` | Debug | after each clustering |
| `G0F REPORT …` (per-τ split, `CONF_NOFIB`) | Journal | Gate-0 `Finish`, Variants 14/15 EventStudy only |
| validation / instrument failures | Error, then throw | start |

Times are written `yyyy-MM-dd HH:mm:ss` (exchange time, invariant culture). Enum fields are written with `ToString()`, output only.

---

## 9. Test plan

### 9.1 Unit tests (off-MC)
**Wiring.** `_FibLevels.Function.CS` has three regions: `// <fib-core>` (ratios, swings over hosted `_PriceActionEngine`, levels, calibration, clusterer, `FibConfig`), `// <fib-feed>` (`FibHtfFeed`, no other dependency) and `// <fib-instr>` (`FibInstrumentRules`, needs `EAssetClass`). Each suite's `gen.sh` extracts the regions it needs into `Generated/` (as Gate0Tests already extracts `<dvp-core>`), or the suite links whole files with the existing `<Compile Include="..\..\<file>" Link="Linked\<file>.cs" />` pattern:
- **Gate0Tests:** links `_PriceActionEngine.Function.CS` and `_RollDetector.Function.CS`, plus `tests/PriceActionTests/McShim.cs` for the `IInstrument` type the engine's adapter names. It extracts `<fib-core>`.
- **MtfTests:** extracts `<fib-feed>` only (it links only `_MtfMath` today).
- **InstrumentTests:** extracts `<fib-instr>` next to its `<instr-core>` extraction.
- **LevelStudyTests:** links `_LevelRef`.
- **Root strategy and base changes** (`_CustomSignal`, `_VolumeProfileBase`, `_VolumeProfileFuturesBase`, `_FibLevelsTest`): compiled against the MC stubs by `tests/GxMcCompile`. Add `_FibLevelsTest.Strategy.CS` to `TOUCHED` in `stage-root.py` and `_FibLevels.Function.CS` to its function list. `tests/SandboxCompile` does not stage root files.

| ID | Suite | What it pins |
|---|---|---|
| T-F01 | Gate0Tests | Hosted engine config validates (`layers = 1`, `minBreakoutLayer = 0`); pivots equal the engine's own `LastHigh/LastLow`; both tie rules |
| T-F02 | Gate0Tests | Warm-up: no pivot before `IsWarm`; the first pivot confirms at bar max(14, 2s+1); `OnRoll` restarts warm-up |
| T-F03 | Gate0Tests | Anchor (DV-5.2, endBar = latest closed τ-bar): B/A selection, tie order, lookback inclusive, no fallback |
| T-F04 | Gate0Tests | Min leg: ATR term; percentile term with rank ⌈p·n⌉, history recorded before the leg filter, n < 20 → off, roll restart |
| T-F05 | Gate0Tests | L(f), E(f), up- and down-legs; `Math.Round(x / tick) * tick` incl. exact midpoints (to even); every preset mask; Custom mask 0 / undefined bits fail |
| T-F06 | Gate0Tests | No repaint: live set at T = set from history truncated at T, 200 random T |
| T-F07 | Gate0Tests | 60m buckets (as chosen in P-3) incl. the short bucket and a half-day; daily bar from `rthO/H/L/C`, stamped with the last RTH bar's close time (normal day, half-day early close, data ending before the RTH end), never the trading-day date |
| T-F08 | Gate0Tests | Registration at RTH open uses only swings created before the open bar; **daily case:** a daily swing whose confirming pivot completes at the close of session D is not registered at the open of D and is first registered at the open of D+1 with age 1 (also across a weekend and a half-day); no daily level is ever registered at an open on or before its confirming session's close; age rule; `MaxAge` cut; keys `type@price#no` unchanged |
| T-F09 | Gate0Tests | Roll reset: no swing spans a splice; warm-up and leg history restart |
| T-F09b | Gate0Tests | G0-c: `m_ba` has no Fib core; `Configure` refuses BackAdjusted on 14/15; no `~BA` FIB/CONF rows |
| T-F10 | MtfTests | `FibHtfFeed` + the HtfClosedIndex rule: Close → fed; None with t2 ≤ t1 → fed; None with t2 > t1, Open, Inside → not fed; skip / feed one / replay oldest-first; each number exactly once |
| T-F11 | Gate0Tests | Tolerance = max(ticks·tick, atrFrac·ATR_base), inclusive boundary |
| T-F12 | Gate0Tests | Clustering determinism over 100 permutations |
| T-F13 | Gate0Tests | Scores, the disjoint CONF types, the mode table, the `CONF_NOFIB` pass |
| T-F14 | Gate0Tests | Variant 15 witness list: built with families 1..13 on regardless of variant, the listed types only (no HCV arms), never registered; registration-path output unchanged |
| T-F15 | LevelStudyTests | `ELevelKind` appends `FibRet, FibExt, FibConf` (`DvpConf` keeps its ordinal); `StudyType`/`StudyKey` |
| T-F16 | InstrumentTests | `FibInstrumentRules`: Future → LeftInclusive, Stock/SpotFx → Strict, Index/Crypto/Unsupported → refusal reason |
| T-F17 | Gate0Tests | DevEnd: nothing registered on or after 2025-01-01 (main and aux) |
| T-F18 | Gate0Tests | Per-variant registration table §4.1 incl. ControlFL/ControlRT prefixes; Variant 0 without 14/15 |
| T-F19 | Gate0Tests | Holm: m = 10 on Variants 14/15, m = 36 otherwise; aux rows have pHolm cleared to NaN and verdict cleared after `Analyse`, and appear only as `G0F REPORT` lines with no verdict |
| T-F20 | Gate0Tests | **Byte-identity:** journal and result hashes of Variants 0..13 (incl. BackAdjusted runs) and every canary equal origin/main; the `G0F PRE-REGISTERED` line appears only on 14/15 |
| T-F21 | RepoLintTests | New .CS files listed in `PLStudies.csproj`; no `Enum.Parse` or name-based reflection |
| T-F22 | MtfTests | "Strictly after": on the Data1 bar where the confirming τ-bar becomes closed, the published set is still the old one; it changes on the next Data1 bar. The deferred publish is part of `FibHtfFeed` (it holds a pending revision until the next Data1 call), so it is testable without MultiCharts |
| T-F23 | GxMcCompile | `_CustomSignal` host, the two `fibWitnesses` overrides and `_FibLevelsTest` compile against the MC stubs |

### 9.2 Native checks (Analyst on EttienneMiniPC)
Analyst sets up the charts. Dev window only (data before 2025-01-01). Results are reported as counts and signs only, and nothing is saved to the workspace.
| ID | Check |
|---|---|
| N-F1 | Compile in the PowerLanguage .NET Editor (staged by copy); no errors |
| N-F2 | `_TestGate0` Variant 14 on @ES 1-minute (2024 window): `G0F PRE-REGISTERED` and `FIB CONFIG` lines correct, swings journaled with lag = s τ-bars, 0 Errors, G0-F rows and `G0F REPORT` rows present |
| N-F3 | `_TestGate0` Variant 15: CONF rows, `CONF_NOFIB` report row, 0 Errors; BackAdjusted on Variant 15 stops with the §2.5 message |
| N-F4 | Regression: Variants 1 and 6 (spot check) give the same journal as the pre-change build, same chart and dates; no `G0F` line |
| N-F5 | `_FibLevelsTest` on @ES 1-minute with Data2 30m and Data3 60m on the default template and Data4 daily on an RTH template: levels change only on the Data1 bar after an HTF bar closed; Data Window values match an offline recomputation from the logged closed HTF bars |
| N-F6 | Same as N-F5 on @NQ |
| N-F7 | Detection: SPY chart logs `class=Stock tie=Strict` and runs; an unsupported chart stops with the clear exception; profiles off + Fib on stops with the null-profile message |
| N-F8 | Run time with the engine on vs off (same chart), reported as a ratio |

---

## 10. Inputs

### 10.1 Gate 0
`_TestGate0` gets **no new inputs**. Variant 14/15 selects the families, and every Fib parameter is a pre-registered `Gate0Engine` constant (see the prereg note):
- **Timeframes and pivots:** 30m / 60m / daily; strengths 5 / 4 / 3; lookback 8 × strength.
- **Leg filter:** minimum leg 1.5 ATR_τ; percentile off; calibration history 50.
- **Ratios:** StandardExt.
- **Confluence:** mode Any; tolerance max(2 ticks, 0.15 × ATR_τ of the 30m slot); min score 2.
- **Fixed rules:** no near filter; tie rule by asset class.

Gate-0 constants are pre-registered and never optimized.

### 10.2 Strategy inputs (individual native `[Input]`s)
Every consumer strategy (and `_FibLevelsTest`) declares the inputs it needs from this list and copies them into `FibConfig` in code. Header section 17 documents each one as below. Defaults are the same for **ES and NQ** (and the micros); scaling comes from tick and ATR. Every default is a P-item in §12.

| Input | Type | Default | Units | Constraints | Purpose / behaviour |
|---|---|---|---|---|---|
| `FibStream1` | int | 2 | data stream | ≥ 2, listed in `HtfStreams` | First HTF Fib timeframe (intended 30m) |
| `FibStream2` | int | 3 | data stream | 0 = off, else ≥ 2, in `HtfStreams`, distinct | Second (intended 60m) |
| `FibStream3` | int | 0 | data stream | 0 = off, else as above | Third (intended daily, RTH template) |
| `FibUseData1` | bool | false | — | Data1 is Regular and Minute with size ≥ 5, Hour, or Day (typed `Resolution` members) | Also use Data1 as a Fib timeframe |
| `FibStrengthData1` | int | 10 | Data1 bars each side | 1..50 | Pivot strength when `FibUseData1` |
| `FibStrength1` | int | 5 | τ-bars each side | 1..20 | Strength on FibStream1; confirmation lag = this many bars |
| `FibStrength2` | int | 4 | τ-bars each side | 1..20 | Strength on FibStream2 |
| `FibStrength3` | int | 3 | τ-bars each side | 1..20 | Strength on FibStream3 |
| `FibLookMult` | int | 8 | × strength, τ-bars | 2..20 | Max age of both anchors (DV-5.2) |
| `FibMinLegAtr` | double | 1.5 | ATR_τ | ≥ 0 | Minimum swing size |
| `FibMinLegPctl` | double | 0 | fraction 0–1 | 0 ≤ x < 1 | Optional self-calibrated minimum (§2.4); 0 = off |
| `FibRatioSet` | `EFibRatioSet` | StandardExt | — | enum | Which ratios to emit |
| `FibRatioMask` | int | 0 | `EFibRatio` bits | read only when Custom; then non-zero, defined bits only | Custom selection (optimizer companion) |
| `FibConfMode` | `EFibConfMode` | Any | — | MtfOnly needs ≥ 2 timeframes; FibPlusFamily needs a non-Fib group | Which clusters qualify |
| `FibConfTolAtr` | double | 0.15 | ATR_τ of FibTf1 | 0 < x ≤ 1 | Tolerance, ATR term |
| `FibConfTolTicks` | int | 2 | ticks | 0..20 | Tolerance floor |
| `FibConfMinScore` | int | 2 | witness count | 2..7 | Minimum published score |
| `FibNearAtr` | double | 6.0 | ATR_τ of FibTf1 | > 0 | Levels farther than this from the last close are not published or clustered (strategies only) |
| `FibWitnessVp` | bool | true | — | — | Count VP levels (VP bases only) |
| `FibWitnessVwap` | bool | true | — | — | Count VWAP slots ± σ (VP bases only) |
| `FibWitnessPriorDay` | bool | true | — | — | Count prior RTH H/L/C, IB, overnight (futures base only) |
| `FibWitnessDvp` | bool | false | — | — | Count M-DVP rails (only if DVP is enabled) |

**Timeframe slots and validation** (`FibConfig.Validate()` reports every violation in one Error line, then throws; no clamping):
- **Slot order:** FibTf1 = Data1 if `FibUseData1`, then FibStream1, FibStream2, FibStream3 in input order, skipping zeros. Each stream keeps its own strength input, and Data1 uses `FibStrengthData1`.
- **Limits:** the total number of timeframes must be 1..3. Exceeding it fails with "Fib timeframes: at most 3 (FibUseData1 plus FibStream1..3)". A stream that is not listed in `HtfStreams` or a duplicate stream also fails. When `FibUseData1` is true, Data1 must be a **Regular** chart (typed `ChartType.Regular`) with `Resolution.Type` = `Minute` and size ≥ 5, or `Hour`, or `Day` (P-19). Refused with the error "FIB: FibUseData1 needs Regular Data1 of 5-minute bars or coarser (Minute ≥ 5, Hour, Day); Data1 is <resolution label>": Tick and Second Data1, Minute with size 1..4, Week or coarser, and any non-Regular chart type (Renko, Kagi, point-and-figure, volume/Contract, range/Point, Change). Tick and Second bars are refused because a single Data1 bar would then be a Fib timeframe finer than 5 minutes; the label is for the message only, never parsed.
- The tolerance base is always the FibTf1 slot.

### 10.3 Outputs that strategies consume (`_CustomSignal`, read-only)
- `ELevelKind` **appends** `FibRet, FibExt, FibConf` after `DvpConf` (ordinals unchanged).
- `IReadOnlyList<LevelRef> FibLevels(int slot)`: the current levels of one timeframe slot.
  - Kind FibRet or FibExt; `quality` = the ratio value; `tag` = `FIB:<tf>:<ratio enum name>:<swingId>`.
  - `createdTime` = B's confirmTime; `sourceT0/T1` = the A/B extreme times; `dataStream` = the slot's stream; roll flags as for other LevelRefs.
- `IReadOnlyList<LevelRef> FibConfluence()`: qualifying clusters as zone LevelRefs (kind FibConf, `quality` = score), plus `FibCluster FibClusterAt(int i)` (tfCount, famCount, score, nSwings, witness bitmask).
- `int FibScoreAt(double price)`: the number of witness groups within tol of a price, without clustering (like DV-6.4 `FamiliesAt`).
- `bool FibSwing(int slot, out FibSwingInfo s)`: the current anchor pair, direction, leg in ATR and confirm time; false when empty.
- `long FibRevision`: increments whenever any published set changes.
- **A2-33 hook:** with `LevelStudyConfig.enabled` and Fib enabled, the host calls `levelStudyAdd` for FibRet/FibExt/FibConf on the first closed bar of each new trading day, as M-DVP DV-12.1 does.

---

## 11. Implementation order and PR breakdown (Coder)
**No stacked PRs.**
- Each code PR is branched from main and opened (or rebased onto main) only **after its dependency has merged to main**, which is the lesson from #194/#195 and #206/#207.
- Each PR adds its new .CS files to `PLStudies.csproj` as `Compile Include`. Commit only that deliberate change, never the editor's automatic rewrites.
- Each PR also adds the files to the test suites' compile or extraction lists (§9.1).

| PR | Content | Starts after | Done when |
|---|---|---|---|
| **PR-F1** | `_FibLevels.Function.CS`: `<fib-core>` (enums, `FibRatios`, swings over hosted `_PriceActionEngine`, `FibLevelSet`, calibration, `FibClusterer`, `FibConfig` + `Validate`), `<fib-feed>` (`FibHtfFeed`), `<fib-instr>` (`FibInstrumentRules`); suite wiring. No host changes | #214 merged | T-F01–F06, F10, F11–F13, F16, F22 pass |
| **PR-F2** | Gate 0: `EGate0Family.Fib/MtfConfluence`, Variant 0..15, BackAdjusted refusal on 14/15, 60m bucket per P-3, daily RTH feed, `candidates()` predicate refactor, witness list, family 14/15 blocks, `G0fTypes` and the Holm branch, `fibAux` and `G0F REPORT` lines, the `G0F PRE-REGISTERED` line, `_TestGate0` header text and the null-profile check on 14/15 | PR-F1 merged | T-F07–F09b, F14, F17–F20 pass |
| **PR-F3** | `ELevelKind` append; `_CustomSignal` host (`FibConfig` property, lazy start, HtfClosedIndex feed through `FibHtfFeed`, `fibWitnesses` hook, detection, logging, outputs §10.3, A2-33 hook); the `_VolumeProfileBase` and `_VolumeProfileFuturesBase` overrides | PR-F1 merged (independent of PR-F2) | T-F15, F21, F22, F23 (bases) pass |
| **PR-F4** | `_FibLevelsTest.Strategy.CS` (all §10.2 inputs, full header incl. section 17), added to GxMcCompile `TOUCHED` | PR-F3 merged | T-F23 passes |
| Analyst | Native checks N-F1–N-F8, then a docs PR (catalogue §13, engines manual) | PR-F2–F4 merged | results by count and sign |

---

## 12. Proposed — for Ettienne's confirmation
Each item has Analyst's recommendation. The prereg note's constants follow these recommendations and are amended before any Variant 14/15 run is read if Ettienne changes one.

| ID | Choice | Recommendation | Alternative |
|---|---|---|---|
| P-1 | Extension convention | E(f) = A + f·D (beyond B, target projection): it is what traders draw as 1.272/1.618 targets | DV-5.3: f > 1 extends past A |
| P-2 | Gate-0 Fib timeframes | 30m, 60m, daily (RTH) | add 15m (needs a 4th FibTf group); or 30m + daily only |
| P-3 | 60m alignment | **Clock-aligned** `Gate0Bucket(60)` (first RTH bucket 09:30–10:00 is 30 min): no new aggregator, and it matches hourly bars on the default template | RTH-anchored from 09:30 (new aggregator) |
| P-4 | Daily stream template (strategies) | RTH day-session template for parity with Gate 0; `dailySession` is a log label only | Globex daily, logged |
| P-5 | Confluence tolerance | max(2 ticks, 0.15 × ATR_τ of the 30m slot) | Keller's 0.30 × ATR on 5m (`m_atr5`, different base) |
| P-6 | Leg filter | 1.5 × ATR_τ on; percentile off (0) until the ATR-only results are read | percentile on (e.g. 0.5) |
| P-7 | G0-c shadow | families 14/15 never in the shadow | include with splice shifting of Fib bars, pivots and swings |
| P-8 | Variant 0 | stays families 1..13 (byte-identical) | include 14/15 (ends Variant-0 byte-identity) |
| P-9 | Report-only control | keep `CONF_NOFIB` (outside Holm): it is the direct test of whether Fib adds anything | none |
| P-10 | Holm | separate G0-F family, m = 10, fixed | one family m = 46 (changes every earlier pHolm, breaks T-F20) |
| P-11 | Pivot strengths | 5 / 4 / 3 on 30m / 60m / daily, look 8 × strength | Keller-style doubling on one timeframe |
| P-12 | Ratio set | StandardExt (7 ratios) | Core (3 ratios; m would be 6 if not kept fixed) |
| P-13 | Gate-0 witness groups | VP, VWAP/AVWAP, PriorDay incl. IB/ON | split IB/ON into its own group (famCount up to 5) |
| P-14 | Build timing | **Settled (Ettienne, 2026-12-15, t932u): build now** | — |
| P-15 | `FibConfMinScore` | 2 (any agreement of two independent witnesses) | 3 (stricter, fewer clusters) |
| P-16 | `FibNearAtr` | 6.0 in strategies; no near filter in Gate 0 (consistent with families 1..13) | same filter in Gate 0 too |
| P-17 | `FibConfMode` | Any (Gate 0 fixed; strategies default) | FibPlusFamily (stricter Fib-and-VP framing) |
| P-18 | `FibStream1/2/3` | 2 / 3 / 0 (30m, 60m, no third) | 2 / 3 / 4 with a daily Data4 |
| P-19 | `FibUseData1` | false; `FibStrengthData1` 10; Data1 must be ≥ 5-minute | allow 1-minute Data1 |
| P-20 | `FibWitness*` | Vp true, Vwap true, PriorDay true, Dvp false (DVP consumers wait on PR-D9) | Dvp true where DVP is on |
| P-21 | `FibRatioMask` | 0 (unused unless Custom) | — |
| P-22 | `FibLegCalibN` | 50 swings, minimum 20 before use, rank ⌈p·n⌉ | 100 / 30 |
| P-23 | Tie rule by asset class | Future LeftInclusive (Futures preset), Stock/SpotFx Strict (Library preset) | Strict everywhere |
| P-24 | ATR source | the hosted engine's `Atr` (SMA14 of TR), same in both hosts | Gate 0's Wilder `m_atr30`/`m_atrD` (hosts would differ) |
| P-25 | Strategy witness scope | completed prior profile only (no developing profile); no M-AVWAP or HVN/LVN in v1 | add the developing POC/VAH/VAL and AVWAP anchors |
| P-26 | BackAdjusted on 14/15 | refused with a clear error | silently run with no ~BA rows |

---

## 13. Catalogue and index changes
- This PR adds a **G0-F** row to the catalogue module table (`specs/trading-idea-catalogue.md` §2, after the Gate0 row) and a §8 build-order row, both marked "spec draft". `docs/trading-idea-catalogue.pdf` is not regenerated here.
- The pre-registration note `specs/gate0-prereg-fib-mtf.md` is in this PR, so it is registered when #214 merges, before PR-F2.
- Rows that should change once code lands (not edited here):
  - **Gate0:** families 14/15 and the G0-F Holm family.
  - **F-CONF:** a pointer to the Fib confluence.
  - **YV-04 "Needs":** M-SWING fib → G0-F `FibLevels`. Its 0.705–0.886 zone needs Custom/Wide.
  - **A2-33 harness:** the FibRet/FibExt/FibConf kinds.
  - **Engines manual:** a new G0-F section.
