# G0-F spec: Fibonacci level family and multi-timeframe confluence for Gate 0

> **Percent inputs are fractions (0–1), per PR #200.** This spec has one percent-style input, `FibMinLegPctl` (0–1). Fibonacci ratios (0.382, 1.618, …) are ratios of a swing, not percentages, and are written as decimals throughout.

**Rev 1.6 (draft), Thursday 2026-12-17 (ET).** Docs only: rev 1.6 aligns the spec with the merged code of PR-F1 … PR-F4 (#220 `831167d`, #221 `a1792fe`, #222 `131313a`, #223 `7053f76`); it changes no rule, default or decision. Prepared by Analyst (Grok Bot). **Rev 1.5.5 (draft), Tuesday 2026-12-15 (ET).** Prepared by Analyst (Grok Bot) for Coder. Coder reviews this spec, then implements it. **Docs only:** this PR changes no code and does not touch `PLStudies.csproj`. Ettienne merges.

**Request.** Ettienne asked on 2026-11-08 for a G0 spec that adds a Fibonacci level family and a multi-timeframe (MTF) confluence mode. On 2026-12-15 (t932u) he asked for it to be started now and driven to completion with Coder (P-14, settled).

**Base.** `origin/main` @ `19a9970` (the #213 merge). Every `file:line` below was read at that SHA. **Rev 1.6 code references** (`_FibLevels.Function.CS`, `_CustomSignal.Strategy.CS`, `_Gate0.Function.CS`, `_FibLevelsTest.Strategy.CS`) were read at `origin/main` @ `7053f76`.

**Status words.** **Decided** = fixed by an earlier Ettienne decision or a standing rule (cited). **Spec choice** = Analyst's default, open to Coder review. **Decided (Ettienne, 2026-12-15 8:55 PM ET)** = answered on the §12 card. **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received** = a recommendation Ettienne did not answer himself (not a card answer). **Decided (Ettienne, 2026-12-15 9:03 PM ET; recommended option)** = P-27..P-31, answered at 9:03 PM ET. **Decided (Ettienne, 2026-12-15 9:07 PM ET; alternative chosen)** = P-32, answered at 9:07 PM ET. **Proposed (P-n)** = still needs Ettienne's confirmation; listed in §12. The pre-registration note `specs/gate0-prereg-fib-mtf.md` (rev 1.5) records the Gate-0 constants and is part of this PR.

## Changelog
| Rev | Date | Change |
|---|---|---|
| 1.0 (draft) | 2026-12-15 | First draft. |
| 1.1 (draft) | 2026-12-15 | Pre-registration note `specs/gate0-prereg-fib-mtf.md` added; P-14 marked settled (Ettienne, 2026-12-15). |
| 1.2 (draft) | 2026-12-15 | Coder review of 96d7aa6 (22 comments, all checked against 19a9970). **Blockers fixed:** (1) Variant 15 gets a separate, never-registered witness list built as if families 1..13 were enabled (§5.1); (2) registered types per variant and mode, including ControlRT/ControlFL (§4.1); (3) Holm m = 10 on Variants 14/15, report-only rows in a separate unregistered aux study (§5.6); (4) separate `G0F PRE-REGISTERED` line on Variants 14/15 only (§8); (5) the G0-c shadow never allocates or feeds the Fib core and BackAdjusted is refused on 14/15 (§2.5); (6) strategy host in `_CustomSignal` with a virtual `fibWitnesses` hook overridden by the VP bases, typed accessor per group (§5.1.2, §7.2). **Non-blockers:** pivots now come from hosted `_PriceActionEngine` instances through their MC-free `Add()` (no mirrored tracker; warm-up = `IsWarm`) and ATR_τ is that engine's `Atr` (§2.1, §2.4); rounding is `Math.Round(x / tick) * tick` (to-even, the Gate-0 convention); DV-5.2 wording; percentile rank and history defined; "strictly after" test; study key unchanged; 60m P-3 options restated against the clock-aligned `Gate0Bucket`; no near filter in Gate 0 (stated); Data1/stream validation; HtfStreams rule; daily-session label from typed sessions; `InstrumentError.Fail` signature and null-profile scope; test placement (region extraction, MtfTests feed, InstrumentTests, GxMcCompile); §11 no stacked PRs; every new default added to §12 with a recommendation. |
| 1.3 (draft) | 2026-12-15 | Coder re-review of e595627. **N1 (remaining part of B2):** the Gate-0 daily bar gets its real close time (the close time of the session's last RTH bar, on every day incl. half-days and early-ending data), not the trading-day date, so a daily swing confirmed at the close of session D is first registered at the open of D+1 (new §3.1 rule, §2.3, §4.2, T-F08 daily case, T-F07). **N2:** Data1 with `FibUseData1` must be Regular Minute ≥ 5, Hour or Day; Tick, Second, Minute < 5 and non-Regular Data1 are refused with a named error (§10.2). **N3:** the aux `Analyse` result's own `pHolm` and `verdict` are cleared, and `G0F REPORT` lines carry no verdict (§5.6, T-F19). Prereg bumped to rev 1.3. |
| 1.4 (draft) | 2026-12-15 | Ettienne's §12 card answers (2026-12-15 8:55 PM ET). **P-2:** Gate 0 Fib timeframes are 15m, 30m, 60m, daily; fourth FibTf group; tfCount 0..4; Holm G0-F stays m = 10 (types unchanged, recomputed §5.6). **P-3:** 60m RTH-anchored from 09:30 with a new aggregator `FibRthBucket` (§3.1); strategy 60m stream rule and its mismatch (§3.2, new P-27). **P-11:** Keller-style doubling ranges on every timeframe: strengths 20/40/80 on each τ, lookback 8 × strength (§2.1–2.2); Fib witness groups count per τ across ranges (§5.1, §5.4); new inputs `FibPivot`/`FibRanges`. **P-5:** tolerance 0.30 × 5m ATR: Gate 0 `m_atr5`, strategies own Wilder ATR14 on RTH 5m buckets built from Data1 (§5.2). **P-18:** `FibStream1/2/3` = 2/3/4 with daily Data4; which resolution sits on which stream is P-29 (recommended 15m, 30m, daily). All other P-items decided as recommended. Coder nit: typed resolution members in §10.2. Ettienne 8:57 PM ET: strictness settings (min score, mode, near-ATR) are adjustable strategy inputs, fixed in Gate 0 (§10.1, §10.2). New Proposed: P-27 (strategy 60m alignment), P-28 (number of doubling ranges), P-29 (which three timeframes strategies use), P-30 (`FibConfMinScore` range with 4 Fib groups), P-31 (report-only split by range). |
| 1.5 (draft) | 2026-12-15 | **Ettienne 9:03 PM ET, recommended options taken:** P-27 strategy 60m stream on the RTH day-session template, `h60Align` logged, checked in N-F5/N-F6 (§3.2); P-28 FibRanges = 3, strengths 20/40/80 (§2.1); P-29 strategy Data2 = 15m, Data3 = 30m, Data4 = daily (§3.2, §10.2); P-30 `FibConfMinScore` range 2..8 (§10.2); P-31 report-only split by doubling range added, labels `@S<s_j>` from the actual strengths (§4.1, §5.6). **Coder rev 1.4 re-review (8834517):** B-R4-1 strategy daily bar close time derived from the Data1 bar where the daily is first seen closed (§2.3, §3.2, N-F5); B-R4-2 5m ATR also from Data1 that is exactly Regular Minute 5, FibUseData1 then requires Minute 5 (**Proposed P-32**, §5.2, §10.2); N-R4-1 `rollOn(1)` named; N-R4-2 ATR5 = 0 guard; N-R4-3 60m session-close flush before next RTH-open registration; N-R4-4 duplicate timeframe compared by duration; N-R4-5 daily s = 80 warm-up; nits (prereg rev citation, §7.3, log fields); §12.1 labels for items Ettienne did not answer himself. |
| 1.5.1 (draft) | 2026-12-15 | **P-32, Decided (Ettienne, 2026-12-15 9:07 PM ET; alternative chosen):** `FibUseData1` is dropped; every Fib strategy requires Data1 of 1 minute or finer (Tick, Second, Regular Minute 1), and Validate refuses anything else with a named exception; the 5m ATR is always built from Data1; the input row, its typed resolution check and the 5m-Data1 ATR path are removed (§3.2, §5.2, §10.2, T-F11b, T-F24). P-19 is superseded by P-32. **Coder rev 1.5 re-review (765a6ab), no blockers:** N-R5-1 daily release rule stated unconditionally (daily k+1 exists by bar existence, or a Data1 bar of a later `tradingDayKey` has arrived; trading-day source named; each fed daily stamped with the feeding call's Data1 time) (§2.3, §3.2, T-F22); N-R5-2 replayed dailies share the call time, which is safe, and follow the same release rule; N-R5-3 Data1-duration duplicate clause dropped; N-R5-4 RTH test for 5m buckets = Gate 0 bar-end in (09:30, 16:00]; nits (doubled period, P-19 label in §3.2). |
| 1.5.2 (draft) | 2026-12-15 | Coder rev 1.5.1 final check (1dbc2c0). **B-R51-1:** the "later trading day seen in Data1" release of a daily bar applies only on hosts whose `tradingDayKey` is the Globex trading day, told by the new typed virtual `FibGlobexDayKeyed`; every other host, including a plain `_CustomSignal` futures chart keyed by calendar date, releases daily k only when daily k+1 exists; T-F22 case for a Globex-template daily stamped 18:00 the previous day on a calendar-keyed host (§2.3, §3.2, §7.2). **N-R51-1:** strategy Data1 validation reuses `Gate0Data1.Check` (Regular, Tick size 1, Second size dividing 60, Minute 1); Second bars close by bar-end time like minute bars (§5.2, §10.2). **N-R51-2:** slot-to-group mapping per host: Gate 0 FibTf1..4 = 15m/30m/60m/daily; strategies FibStream1..3 → FibTf1..3, FibTf4 unused (§5.1). **Nits:** prereg cites spec rev 1.5.2; N-F5 says the daily is seen closed at the start of the next trading day (18:00 ET) when Data1 has overnight bars. |
| 1.5.3 (draft) | 2026-12-15 | Coder rev 1.5.2 pass (4351ddb), two nits. **Slot mapping:** direct mapping `FibStreamN` → FibTfN, no skipping. All three strategy streams are required (P-18 layout Data2/3/4, P-29 resolutions), so Validate refuses any of `FibStream1/2/3` set to 0; the "0 = off" option of `FibStream2/3` is removed (§5.1, §10.2). A strategy whose chart has fewer timeframes cannot use the Fib engine in v1. Catalogue G0-F row says rev 1.5.3. |
| 1.5.4 (draft) | 2026-12-15 | Parent correction to rev 1.5.3: the "0 = off" option of `FibStream2/3` is restored, because strategy settings must stay configurable. `FibStream1` is required (refused if 0); `FibStream2` or `FibStream3` = 0 turns that slot off. The mapping stays direct, `FibStreamN` → FibTfN; an off slot leaves its FibTf group empty (never scores), with no shifting or skipping; tfCount counts only active slots. The 1..3 strategy timeframe wording is restored; T-F24 tests refusing `FibStream1` = 0 and accepting `FibStream2/3` = 0 (§5.1, §10.2). Catalogue G0-F row says rev 1.5.4; prereg Matches line cites spec rev 1.5.4. |
| 1.5.5 (draft) | 2026-12-15 | When `FibConfMode` is `MtfOnly` and fewer than 2 Fib slots are active, Validate writes a Warning at startup (no exception) saying that no cluster can qualify; new log line and T-F24 case (§8, §10.2). Catalogue G0-F row says rev 1.5.5; prereg Matches line cites spec rev 1.5.5. |
| 1.6 (draft) | 2026-12-17 | Code alignment after PR-F1 … PR-F4 merged (#220–#223); no rule, default or decision changes. (1) §3.2 `HtfStreams`: the host does not edit `HtfStreams`; `FibConfig.Validate` reports a configured Fib stream that is not listed in `HtfStreams` as a violation, and `FibConfig.Check` writes the one Error line and throws `FibConfigException` (as built). A derived strategy must list its Fib streams, as `_FibLevelsTest` does from its active streams. (2) §3.2 `maxBack`/`dropped`: `maxBack = max(0, MaxBarsBack − (CurrentBar − n))`; bars older than that floor are not read and counted as `dropped`; `FIB FEED dropped` is Info on a slot's first feed and Warning on later gaps. (3) §5.2 exchange time: the strategy host converts each Data1 bar time to US Eastern with `ToZone` before feeding the 5m RTH ATR buckets. (4) §2.3/§10.3 `createdTime`: the time of the τ-bar on which the set was (re)created; B's confirm time is kept separately as `bConfirmTime`. (5) §5.2/§8: when the 5m ATR becomes usable again the `FIB CONF skip` line is written with `reason=None`. (6) §10.2 `FibNearAtr`: `Near()` returns false while ATR5 is NaN or ≤ 0. (7) §9.1: `<fib-feed>` calls `_MtfMath.ClosedIndex` (MtfTests links `_MtfMath`). (8) §3.2/§8 `FIB CONFIG`: `dailySession`/`h60Align` are `RTH|Other|Unknown`, or `None` when no daily / no 60m stream is active; they are read on the first calculated bar through `FibInstrumentRules.SessionLabel` (#223 `95f0e5a`). (9) §3.1/§8: Gate 0 `FIB DAILY skip day=yyyy-MM-dd reason=mid-session roll (daily bar not fed)` (#222, Analyst reading #4). (10) §8/§10.3/§10.4: `_FibLevelsTest` (`FIBT SETUP/STATE/LVL/CONF/TIMING`), the read-only `FibAtr5Value` accessor on `_CustomSignal`, and the `BaselineFibOff` compile-time switch for N-F8 (#223). (11) §11: PR-F1 … PR-F4 merged; §13 catalogue G0-F rows updated. |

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
1. **Family 14, `Fib`:** Fibonacci retracement and extension levels from confirmed swings, computed **per timeframe and, on each timeframe, per Keller doubling range** (rev 1.4).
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

### 2.1 Pivots and Keller doubling ranges
**Keller's doubling (source).** Keller B5 builds its lattice from "up to 4 swing ranges at different scales (anchor bounded to 8× pivot strength, each range ~doubles the last)" (educator notes, keller-b5-p1-2 L72). Appendix E sets the strengths p1 = fibPivot, p2 = ×2, p3 = ×4, p4 = ×8 with fibPivot 20 (keller-b5-p6-appx L53). The repo's DV-5.1 uses the same ladder: s_j = fibPivot·2^(j−1) (20, 40, 80), fibRanges 3 (≤ 4), fibLookMult 8 (`specs/m-dvp-spec.md` L94–96, L170).

**Decision (P-11, Ettienne 2026-12-15 8:55 PM ET): Keller-style doubling on one timeframe replaces 5/4/3 per timeframe.** Reading used here:
- **Base timeframe:** each Fib timeframe τ is itself the "one timeframe". On every τ the core runs the doubling ladder on that τ's own closed bars. The multi-timeframe confluence (P-2, family 15) still compares Fib levels across τ.
- **Ladder:** ranges j = 1..FibRanges with strength **s_j = FibPivot · 2^(j−1)**: **20, 40, 80** for FibRanges = 3 (the DV-5.1 default, recommended) or 20, 40, 80, 160 for 4 (book maximum). **P-28, Decided (Ettienne, 2026-12-15 9:03 PM ET; recommended option): FibRanges = 3, strengths 20, 40, 80.** Strategies may still set FibRanges 1..4.
- **Lookback:** FibLookMult = **8** × s_j τ-bars, as Keller and DV-5.2.
- **Daily warm-up (N-R4-5):** on the daily timeframe, s = 80 confirms 80 sessions after the extreme bar, and the lookback is 8 × 80 = 640 sessions. Early data and the period after a roll therefore have empty large daily ranges for a long time; this is expected, not an error.
- **Range count per τ:** the doubling replaces the single swing per timeframe of rev 1.3, so each τ holds up to FibRanges swings ("ranges"), one per j.

**Hosted engines.** For each (τ, j) the core owns one `_PriceActionEngine` and feeds it closed τ-bars through the existing MC-free `Add(barNumber, time, o, h, l, c, v)` (L270), the DV-5.1 hosting pattern. Config (set in code, never an input):
`PriceActionConfig { enabled = true, pivotMode = Fractal, layers = 1, minBreakoutLayer = 0, strength = s_j, tieRule = <§6>, atrLength = 14, volumeLength = 14, candles = false, history = 50 }`.
- The fractal rule, tie rule and closed-bar commit are the engine's own (L414–434). Pivots are immutable; `extremeBar/extremeTime` = the middle bar, `confirmBar/confirmTime` = the bar that completed the window.
- **Warm-up is the engine's `IsWarm`** (L280, L394): no pivot until 14 true ranges and 14 volumes exist on τ since the start or the last `OnRoll`. The first possible pivot of range j confirms on the τ-bar max(14, 2·s_j+1).
- `history = 50` pivots per side is enough: the anchor (§2.2) reads only the latest pivot of each side and the latest opposite pivot before it.
- `_PriceActionEngine` is hosted, not mirrored or edited (rev 1.2 decision, accepted by Coder).

### 2.2 Anchor (DV-5.2 with endBar = the latest closed τ-bar), per (τ, j)
DV-5.2 is written for the as-of-t−1 DVP snapshot. Here it is applied with **endBar = the latest closed τ-bar t**:
- **B** = the most recently confirmed pivot of either side with confirmBar ≤ t, from range j's engine. Ties in confirmBar go to the later extremeBar, then to the high.
- **A** = the confirmed pivot of the opposite side (same range j) with the latest extremeBar **before** B's extremeBar.
- Both extremeBars must be within 8 · s_j τ-bars of t (inclusive). If not, the range is **empty**. No fallback to an older pair.
- **Minimum leg (P-6, decided as recommended; not replaced by doubling):** |D| ≥ max(1.5 · ATR_τ, the percentile threshold of §2.4); otherwise the range is empty. ATR_τ is the range-j engine's `Atr` as of bar t.
- Up-leg when B is a high; down-leg when B is a low.
- Two ranges of the same τ may select the same anchor pair; then their levels coincide. They stay separate ranges (own rangeId) but count once as a witness group (§5.4).

### 2.3 Confirmation lag and as-of time (stated)
- A pivot of strength s_j on τ is known at the **close of the s_j-th τ-bar after the extreme bar**. Examples with s = 20: 15m → 5 h of RTH bars; 30m → 10 RTH hours; 60m → 20 RTH hours; daily → 20 sessions. With s = 80 the lag is four times longer.
- A range and its levels get `createdTime` = the confirming τ-bar's **real close time** (rev 1.6: as built, `createdTime` is the time of the τ-bar on which the set was (re)created, which is B's confirming bar when the set is created by B's confirmation; see the rev 1.6 note below): the time of the Data1 bar that closed the τ bucket (strategies: an intraday τ-bar's own time, which MultiCharts stamps at the bar's end). **The daily bar's time is never a date at 00:00**; in Gate 0 it is the close time of the session's last RTH bar (§3.1).
- **Strategy daily streams (B-R4-1; clarified in rev 1.5.1, N-R5-1).** MultiCharts is not assumed to stamp a daily bar at its close: it may stamp the date (00:00) or the session start. The rule below holds whatever the stamp, and the host **never uses a daily stream bar's own stamp as a time**.
  - **Release rule (unconditional; B-R51-1):** the host feeds daily bar k only when **daily bar k+1 exists in the stream**. On a host whose trading-day key is the Globex trading day (see below), daily bar k is also fed when **a Data1 bar whose trading day is later than daily bar k's trading day has arrived**. **On every other host, daily k is released only when daily k+1 exists.** "Daily bar k+1 exists" is tested by bar existence (the stream's `CurrentBar` is at least k+1), **not** by the `HtfClosedIndex` result, because the M-MTF notes say that index can map one bar back for one call in realtime (IOG off, shared end time). Until released, daily bar k is not fed, so the forming daily is never fed. The last daily bar of the chart is never released, which is conservative.
  - **Trading-day source and host kind (B-R51-1):** the host's `tradingDayKey(DateTime barTime)` (`_CustomSignal.Strategy.CS` L4994). On a plain `_CustomSignal` it is the calendar date (`barTime.Date`, L4997), or the M-INSTR auto rule under `TradingDayRoll == ETradingDayRoll.Auto`, which also returns the calendar date for futures (`autoTradingDayOf` L4721–4728). Only the futures base `_VolumeProfileFuturesBase` overrides it with the Globex trading day (`GlobexDate`, `_VolumeProfileFuturesBase.Strategy.CS` L374, via `_CmeSessionClock.GlobexTradingDayEt`).
  - **Why other hosts may not use the later-trading-day release:** a Globex-template daily can be stamped at its session start, 18:00 ET of the previous evening. With a calendar-date key that stamp gets the previous date, so the first Data1 bar after midnight has a later key and would release daily k while it is still forming (look-ahead).
  - **How the spec tells the host kind (typed, no string check):** `_CustomSignal` gets a new protected virtual property `protected virtual bool FibGlobexDayKeyed { get { return false; } }`, and `_VolumeProfileFuturesBase` overrides it with `protected override bool FibGlobexDayKeyed { get { return true; } }`. The later-trading-day release is used only when `FibGlobexDayKeyed` is true. A derived strategy that overrides `tradingDayKey` itself must not set `FibGlobexDayKeyed` true unless its key is the Globex trading day; leaving it false is always safe.
  - **On Globex-keyed hosts:** the Data1 bar's trading day is `tradingDayKey(Bars.Time[0])`. Daily bar k's trading day is `tradingDayKey` of daily bar k's own stamp, used **only** as a day key. The next Globex trading day starts at 18:00 ET, after the RTH close and before the next RTH open; weekends, holidays, half-days and a missing Data1 day are still safe, because the later-daily condition releases the bar.
  - **Close time:** each fed daily bar is stamped with **the Data1 time of the call that first feeds it**. The host uses that time as the bar's time in `Add()`, as createdTime of ranges confirmed on it, and in `LevelRef.createdTime`.
  - **Replay (N-R5-2):** daily bars replayed on one call (missed bars, oldest first) all share that call's Data1 time. This is safe: the shared time is later than each bar's real close, never earlier, so nothing becomes usable too soon. Replayed bars follow the same release rule, so a daily bar that is not yet released is not replayed either.
  - The daily bar's own stamp is used only for diagnostics (N-F5 logs it against the session close).
- **`createdTime` vs `bConfirmTime` (rev 1.6, code alignment; PR-F1 interpretation 1).** The core sets a range's `createdTime` to the time of the τ-bar on which that set was made (`evaluate(barNumber, time)`, `_FibLevels.Function.CS` L296). When a set is created by B's confirmation this is B's confirm time. When a range becomes non-empty again without a new pivot (for example because ATR_τ or the leg-percentile threshold changed), it is the later τ-bar on which the set was re-created. B's confirm time is kept separately as `bConfirmTime` (logged as `confT` on `FIB RANGE`). Levels copy their range's `createdTime`; `LevelRef.createdTime` of a Fib level is that value (`_CustomSignal.Strategy.CS` L1231). The usable-strictly-after rule below is unchanged.
- **Usable strictly after createdTime.** Strategies: the confirming τ-bar becomes closed on some Data1 bar k (under the §3.2 rule); the new set is published on Data1 bar k+1, and bar k still sees the previous set (test T-F22). Gate 0: the set is used from the first RTH open strictly after createdTime; for a daily range confirmed at the close of session D that is the open of D+1, never the open of D (T-F08).
- **No repaint:** levels change only when a new pivot confirms, a range leaves its lookback, or ATR_τ changes the leg-filter outcome on a new τ-bar. An anchor change creates a new set with a new `rangeId`; the old set is retired, never edited. Rebuilding from history truncated at any time T gives exactly the live set at T (T-F06).

### 2.4 Self-calibration
- **ATR_τ for legs = the hosted engine's `Atr`** of that (τ, j) (SMA of true range over `atrLength` = 14 τ-bars, NaN until warm; `OnRoll` restarts it and skips the splice true range). Both hosts use the same source. **(P-24, Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received.)** The confluence tolerance uses a separate 5m ATR (§5.2, P-5).
- **Optional leg percentile** (`FibMinLegPctl` = p, fraction 0–1; 0 = off, P-6):
  - History per (τ, j): |D| / ATR_τ of every anchor pair that **passed the lookback test**, recorded **before** the leg filter, keeping the last `FibLegCalibN` (= 50) pairs; a pair is recorded once, when its B first becomes the anchor.
  - Threshold: sort ascending; rank = ⌈p · n⌉ (1-based, clamped to 1..n); threshold = that value × the current ATR_τ.
  - Until n ≥ 20 the percentile term is 0 and `FIB CALIB warming tf=… r=…` is journaled once per (τ, j).
  - The history restarts at a roll.

### 2.5 Rolls (A2-39 Reset) and the G0-c shadow
- At a futures roll (Gate 0 `Gate0Bar.roll`; strategies `rollOn(ds)`), the core calls `OnRoll` on every hosted engine and clears ranges and the leg histories (A2-39 Reset). Events on the roll session ±1 are dropped by the existing Gate-0 filter.
- **G0-c shadow (P-7, P-26; Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received):** the Fib core is allocated only when `!m_shadow`, so the shadow `m_ba` never allocates or feeds it. `Configure()` returns the error "G0-c RollArm BackAdjusted is not available for Variant 14/15 (G0-F v1)" when `rollArm == BackAdjusted` and the variant is 14 or 15. No `FIB~BA` / `CONF~BA` rows exist in v1 (T-F09b, T-F20).

---

## 3. Timeframes and closed-bar feeds

### 3.1 Gate 0 (event study)
Gate 0 keeps building its own RTH buckets from closed Data1 bars. A Fib τ-bar is only ever a bucket Gate 0 has already closed (stamped end reached, or a bar of a later bucket arrived).

**Gate-0 Fib timeframes (P-2, decided by Ettienne 2026-12-15 8:55 PM ET): 15m, 30m, 60m, daily.**
| τ | Source | Alignment | Partial buckets |
|---|---|---|---|
| 15m | the existing RTH 15m buckets `m_b15` (already built for every study run, L469) | clock-aligned; 09:30, 09:45 and 10:00 are 15-minute boundaries, so clock-aligned = RTH-anchored | none on a normal day; a bucket open at an early close is closed with the session |
| 30m | the existing RTH 30m buckets `m_b30` | clock-aligned = RTH-anchored (09:30 is a 30-minute boundary) | as 15m |
| 60m | **new** `FibRthBucket` (below), allocated only for Variant 14/15 | **RTH-anchored from 09:30 (P-3, decided by Ettienne)** | last bucket 15:30–16:00 is 30 min; half-days and early-ending data |
| daily | the RTH session bar `rthO/H/L/C`, fed when `closeRth` closes the session | session | half-days end at the early close |

- **Mid-session roll (rev 1.6, as built in PR-F2 #222 `8038355`, Analyst reading #4 on #222):** when a roll bar arrives after the session's first RTH bar, the daily slot was reset inside the session, so that session's daily τ-bar would mix pre-roll prices into the new contract. Gate 0 does not feed it and writes `FIB DAILY skip day=yyyy-MM-dd reason=mid-session roll (daily bar not fed)` (Info; `_Gate0.Function.CS` L674–679). A roll before the session's first RTH bar does not skip the daily bar.
- **Daily bar time (N1):** bar time = **the Eastern close time of the session's last RTH bar**, tracked by the Fib core itself (the last RTH Data1 bar seen for `m_cur`). 16:00 on a normal day, the early close on a half-day. Never `Gate0Bar.day` (00:00) and never the time of the bar on which `closeRth` runs. The trading day is kept only as the age key.
- **60m RTH-anchored aggregator `FibRthBucket` (P-3).** New MC-free class in `<fib-core>`. Fed only with RTH Data1 bars, with the same close rules as `Gate0Bucket`:
  - A bucket's nominal end is 09:30 + k·60 min for the session: 10:30, 11:30, 12:30, 13:30, 14:30, 15:30, then 16:00.
  - **Minute data:** the bucket closes on the bar stamped exactly at its nominal end (PostBar rule).
  - **Tick data:** the bucket closes when a bar of a later bucket arrives (PreBar rule); the closing bar's time is not part of the bucket.
  - **End of session:** a bucket still open when the session's RTH ends is closed by the Fib core at the session close: after the last RTH bar, when the first non-RTH bar or the next trading day's first bar arrives, whichever comes first. Its time is the close time of the session's last RTH bar.
  - **Before the next registration (N-R4-3):** this session-close flush always happens before the next RTH-open registration, so the last 60m bar of a session is fed before the next session's levels are registered. In Gate 0 the PreBar flush runs before `rthOpen` (L595–606).
  - **Normal day:** 09:30–10:30, 10:30–11:30, 11:30–12:30, 12:30–13:30, 13:30–14:30, 14:30–15:30, **15:30–16:00** (30 minutes, journaled `short=1`).
  - **Half-day** (for example an early close at 13:00): buckets 09:30–10:30, 10:30–11:30, 11:30–12:30, and the open bucket 12:30–13:00 closed at the early close (30 minutes, `short=1`). An early close that falls on a bucket boundary gives no short bucket.
  - **Difference from `Gate0Bucket(60)`:** `Gate0Bucket` is clock-aligned (`EndOf` rounds the close time up to a multiple of 60 minutes, L268–270), so its RTH buckets would be 09:30–10:00 (30 min), 10:00–11:00, …, 15:00–16:00. `FibRthBucket` shifts every boundary by 30 minutes: full hours start at 09:30, and the short bucket is last instead of first. `Gate0Bucket` is not changed.
  - Roll: on a roll bar the open 60m bucket is closed before the roll as the PreBar flush does for the other buckets (L601), and the hosted engines are reset (§2.5).

### 3.2 Strategies (`_CustomSignal` host)
Strategies use native MultiCharts series (M-MTF, VPB-8; no internal HTF bar building).
- **Chart layout (P-18, decided by Ettienne: `FibStream1/2/3` = 2/3/4 with a daily Data4).** Data1 = the strategy chart; Data2, Data3, Data4 = the three Fib streams. Resolution layout (**P-29, Decided (Ettienne, 2026-12-15 9:03 PM ET; recommended option)**): **Data2 = 15m, Data3 = 30m, Data4 = daily (RTH day-session template)**. This layout has no strategy 60m stream, so the P-27 alignment question does not affect the defaults. A strategy may still set a stream to 60m; then the P-27 rule applies. All three are listed in `HtfStreams`.
- **HtfStreams:** the host does **not** edit `HtfStreams`. A configured Fib stream that is not listed in `HtfStreams` is a violation: `FibConfig.Validate` reports "`FibStreamN=ds is not listed in HtfStreams`", and `FibConfig.Check` (called by `startFib`) writes that one Error line and throws `FibConfigException`, so the run stops (rev 1.6 wording; the refusal is unchanged, test `a stream not in HtfStreams is refused`). The derived strategy therefore lists its Fib streams in `HtfStreams`; `_FibLevelsTest` sets `HtfStreams` from its active `FibStream1/2/3` in `StartCalc`, before `base.StartCalc()`. Listing them makes the same-instrument and session checks (L3574–3605 at rev 1.5.5) run on them.
- **Feed:** on every Data1 closed bar, for each Fib stream ds: `i = HtfClosedIndex(ds)`, closed under the M-MTF rule (**an HTF bar is closed iff Status is Close, or Status is None and its time ≤ the Data1 time**). Its bar number n = `BarsOfData(ds).CurrentBar − i`. `FibHtfFeed` (T-F10) returns *skip* (n ≤ m), *feed one* (n = m + 1) or *replay* (n > m + 1, missed closed bars oldest-first via `HtfClosedBar(ds, ago, …)`). Each bar number is fed exactly once, and each fed bar goes to every range engine of that stream.
- A forming HTF bar is never fed.
- **Replay limit `maxBack` and `dropped` (rev 1.6, as built in PR-F1/PR-F3; PR-F1 interpretation 5).** For newest closed (or released) bar number n, the host passes `maxBack = max(0, MaxBarsBack − (CurrentBar − n))`, the number of closed bars before n that it can still read back. `FibHtfFeed.Plan` starts the replay at the first bar not yet fed and never goes below bar n − `maxBack` (nor below bar 1); bars older than that floor are not read and are counted as `dropped`. On a slot's first feed this is history older than MaxBarsBack, logged `FIB FEED dropped tf=… ds=… n=… dropped=… maxBack=… (history before MaxBarsBack is not read)` at Info. On a later gap (closed bars missed beyond MaxBarsBack) the same line is a Warning with "(closed bars missed beyond MaxBarsBack)". A normal run with the default MaxBarsBack writes neither.
- **Daily streams:** a daily bar is fed only under the §2.3 release rule: daily k+1 exists; on Globex-keyed hosts (`FibGlobexDayKeyed`) also when a Data1 bar of a later `tradingDayKey` has arrived. Its bar time in `Add()` is the Data1 time of the call that first feeds it, never the daily bar's own stamp (§2.3, B-R4-1).
- Data1 is never a Fib timeframe: `FibUseData1` is dropped (**P-32, Decided (Ettienne, 2026-12-15 9:07 PM ET; alternative chosen)**). Strategy Fib timeframes come only from Data2/3/4. This supersedes P-19 (`FibUseData1` false).
- **Daily session label (P-4, Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received):** `FIB CONFIG` writes `dailySession=RTH|Other|Unknown` for the daily stream, from `IInstrument.Sessions` mapped to `_MtfMath.Session`. Label only. **Rev 1.6, as built (#223 `95f0e5a`):** the label comes from `FibInstrumentRules.SessionLabel(InstrumentProfileOf(ds))`, which compares the profile's sessions in exchange time with the profile's RTH window (Unknown when the profile or its sessions are not available). Both labels are read on the **first calculated bar**, after `profilesFirstBar` has filled the session fields, and appended to the `FIB CONFIG` line written there; at StartCalc the sessions are not filled yet, so a StartCalc read gave Unknown. `dailySession=None` means no daily stream is active.
- **60m stream alignment (consequence of P-3).** A native 60m series on the instrument's default (Globex) template is **clock-aligned**: its bars end on the hour, so its RTH bars are 09:30–10:00, 10:00–11:00, …, 15:00–16:00. Gate 0's RTH-anchored 60m bars are 09:30–10:30, …, 15:30–16:00. **The two do not match**, so strategy 60m swings and levels differ from Gate 0's 60m. Strategies cannot build RTH-anchored bars internally (VPB-8). A native series is anchored to its session template, so a 60m stream on an RTH day-session template starting 09:30 is expected to give RTH-anchored bars, but this is unverified in Ettienne's install. Rule (**P-27, Decided (Ettienne, 2026-12-15 9:03 PM ET; recommended option)**): a strategy 60m stream uses the RTH day-session template, `FIB CONFIG` logs `h60Align=RTH|Other|Unknown` from the typed sessions (`None` when no 60m stream is active; rev 1.6, read on the first calculated bar as for `dailySession`), and N-F5/N-F6 compare the logged closed 60m bars with Gate 0's 09:30-anchored buckets. If the native runs show that MultiCharts still clock-aligns 60m on the RTH template, the result is logged as a known difference between strategy 60m and Gate 0 60m and reported to Ettienne; the P-29 default layout uses no 60m stream.

---

## 4. Family 14 `Fib` and family 15 `MtfConfluence` in Gate 0

### 4.1 What each variant registers
`EGate0Family` **appends** `Fib = 14, MtfConfluence = 15` (existing ordinals unchanged). Level-study Variant validation becomes 0..15. **Variant 0 (All) keeps families 1..13 only (P-8, Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received):** `Fam()` is unchanged, and the Fib blocks in `candidates()` are gated by `variant == 14` / `variant == 15` explicitly (plus `m_fib != null`), not by `Fam()`.

| Variant | Mode | Registered with `study` (Holm G0-F, m = 10) | Report-only (aux study, §5.6) |
|---|---|---|---|
| 14 | EventStudy | the 7 FIB types | the 7 FIB types split by τ; and split by doubling range (`FIB_<ratio>@S<s_j>`, P-31 decided) |
| 15 | EventStudy | the 3 CONF types | `CONF_NOFIB` |
| 14 / 15 | ControlFL | the same types, shifted and prefixed `FL:` by the unchanged `registerLevels` | none |
| 14 / 15 | ControlRT | the same types, random prior-session closes, prefixed `RT:` | none |
| 14 / 15 | Strategy | not runnable: `_TestGate0` still throws "use EventStudy/Control*/Canary" | — |
| 14 / 15 | Canary | invalid: the canary Variant ranges are unchanged (0..8, 100..123, 130..133) | — |

- **Variant 15 computes Fib levels internally** (for every τ and range j) as cluster members but **does not register** the FIB types.
- Variant 14 does not run the clusterer.
- In both, families 1..13 register nothing (`Fam()` is false for them), as for any single-family variant.

### 4.2 Variant 14 candidates
At each RTH open, for each (τ, range j) with a non-empty range whose createdTime is before the RTH open bar (so a daily swing confirmed at session D's close is first registered at the open of D+1, §3.1), for each ratio of the Gate-0 set (**StandardExt**, 7 ratios, constant): `addQ(type, price, age, quality)` with
- **type** = `FIB_236`, `FIB_382`, `FIB_500`, `FIB_618`, `FIB_786`, `FIB_X1272`, `FIB_X1618` (pooled across the 4 timeframes and all ranges); the type list does not grow with 15m or with ranges;
- **age** = the number of sessions from the session in which B confirmed to the registering session (prior session or overnight before this open = 1); the existing `addQ` filter keeps 1..`MaxAge` (15);
- **quality** = |D| / ATR_τ (leg size in ATRs), for the existing quality terciles;
- **key:** unchanged. `registerLevels` builds `type@price#no` as today (L1008). τ, range j and rangeId are not in the key; they are kept in a parallel list (§5.6) that never touches `registerLevels`, so keys of families 1..13 stay byte-identical.
- Exact duplicates (same tick price and type, from different τ or ranges) register once, keeping the higher τ, then the larger strength. **Spec choice.**
- **No near filter in Gate 0** (as for families 1..13; only `MaxAge` and the matched-control design apply). Strategies have `FibNearAtr` (§10.2), so the hosts differ here on purpose (P-16).

---

## 5. Confluence (family 15)

### 5.1 Witnesses
```csharp
public enum EFibWitness { FibTf1 = 0, FibTf2 = 1, FibTf3 = 2, FibTf4 = 3, VolumeProfile = 4, Vwap = 5, PriorDay = 6, Dvp = 7 }
```
FibTf1..4 are the Fib levels (all ratios of the set, **all doubling ranges j**) of the 1st..4th timeframe slot. **Slot-to-group mapping (N-R51-2):** Gate 0 uses FibTf1 = 15m, FibTf2 = 30m, FibTf3 = 60m (RTH-anchored), FibTf4 = daily. Strategies map FibStream1 → FibTf1, FibStream2 → FibTf2, FibStream3 → FibTf3 (defaults 15m, 30m, daily by P-29); **FibTf4 is unused in strategies** since `FibUseData1` was dropped (P-32). In strategies the mapping is direct (`FibStreamN` → FibTfN, rev 1.5.4): `FibStream1` is required, and `FibStream2` or `FibStream3` = 0 turns that slot off. An off slot leaves its FibTf group empty, so it never scores; the other slots are not shifted or skipped. tfCount counts only the active slots. FibTf4 contributes nothing in strategies. Ordinals changed from rev 1.3 because the enum is new and not yet coded. **One Fib witness group per timeframe, not per range:** ranges of one τ are the same kind of evidence at different scales, so a price named by two ranges of the same τ counts once (Keller: levels from one source agreeing is arithmetic). Range ids are kept for the diagnostic `nRanges`.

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
**Decision (P-5, Ettienne 2026-12-15 8:55 PM ET): tolerance = Keller's 0.30 × ATR on 5m.**
- `tol = FibConfTolAtr · ATR5`, with `FibConfTolAtr` = **0.30**. The tick floor of rev 1.3 is dropped (Keller's rule has none); `FibConfTolTicks` is removed.
- Inclusive boundary (a candidate exactly tol away is inside).
- **Not ready (N-R4-2):** while ATR5 is NaN, or ATR5 ≤ 0 (so tol would be 0), no clustering and no confluence publication happen, and `FIB CONF skip reason=Atr5NaN/Atr5Zero atr5=…` is journaled (Debug) on the transition. When the 5m ATR becomes usable again the same line is written with `reason=None` (rev 1.6, as built: `FibConfluence.SkipTransition`; `EFibConfSkip` = None / Atr5NaN / Atr5Zero).
- **Gate 0:** ATR5 = `m_atr5`, Gate 0's own Wilder ATR14 on the RTH 5m buckets (L470, L784), read at the RTH open, the same value Gate 0 freezes as the A2-33 sigma (L988). It is read, never changed.
- **Strategies:** the core keeps its own 5m ATR: RTH 5m buckets built from closed Data1 bars with the `Gate0Bucket(5)` rules (clock-aligned; 09:30 is a 5-minute boundary), fed to a Wilder ATR14 with the `Gate0Atr` recurrence (L245–258: simple mean of the first 14 TRs, then Wilder). **Roll (N-R4-1):** on futures the 5m ATR resets its previous close when `rollOn(1)` is true on Data1; Stock/SpotFx have no roll handling (§6), so it is never reset there. The value used is the one as of the last closed 5m bucket before the current Data1 bar. **Bar time zone (rev 1.6, as built in PR-F3; PR-F1 interpretation 6):** the host converts each Data1 bar time to US Eastern with `ToZone(t1, m_fibEt)` before feeding `FibAtr5` (`_CustomSignal.Strategy.CS` L1046, L1092), so the RTH test of the 5m buckets is Eastern whatever the chart's time zone (an Exchange-zone chart of a CME symbol stamps Central time).
- **Data1 resolution (B-R4-2; P-32, Decided (Ettienne, 2026-12-15 9:07 PM ET; alternative chosen)):** every Fib strategy requires Data1 of **1 minute or finer**: 1-tick, N-second, meaning Regular Tick size 1, Regular Second with a size dividing 60, or Regular Minute 1, checked by `Gate0Data1.Check` (§10.2, N-R51-1). Anything else is refused by Validate with the named exception. **Second bars** close by bar-end time like minute bars (the PostBar rule), because a Second size that divides 60 never straddles a bucket boundary. The 5m ATR is **always built from closed Data1 bars**; there is no 5m-Data1 path. **RTH test for the 5m buckets (N-R5-4):** a 5m bucket is RTH when its bar-end time is in (09:30, 16:00], as Gate 0's `IsRthTime` (`_Gate0.Function.CS` L580).
- **Reconciliation with P-24:** P-24 keeps the hosted engines' SMA14 `Atr` of each τ for the **minimum-leg** test only. The **tolerance** uses the Wilder 5m ATR above, as Ettienne chose `m_atr5`. So the two ATRs differ in method (SMA vs Wilder) and timeframe (τ vs 5m) by design; both hosts use the same Wilder 5m source for the tolerance (test T-F11b compares the strategy 5m ATR with `m_atr5` on the same bars).

### 5.3 Clustering (M-DVP DV-6.2, deterministic and weightless)
Over all candidates (Fib levels plus the witness levels of §5.1, each at its rounded price):
1. For every unclaimed candidate c: `F(c)` = distinct witness groups among unclaimed candidates within tol of c (inclusive), `K(c)` = their count.
2. Seed = max F, then max K, then min |P − ref| (Gate 0: ref = the RTH open bar's open; strategies: the last Data1 close), then the lowest price.
3. The cluster = every unclaimed candidate within tol of the seed. Claim them and repeat until none are left.
4. Cluster price = seed price; `lo/hi` = min/max member price.
Output is independent of candidate order (T-F12).

### 5.4 Scoring
`tfCount` = distinct FibTf groups (0..4, one per timeframe); `famCount` = distinct non-Fib groups (0..4, or 3 in Gate 0); `score` = `tfCount + famCount` (weightless, as DV-6.5; no weights, following Keller's withdrawal of the published weights); `nRanges` = distinct rangeIds in the cluster (diagnostic; Keller's range count, not part of the score).

### 5.5 Qualifying clusters and types
```csharp
public enum EFibConfMode { MtfOnly = 0, FibPlusFamily = 1, Any = 2 }
```
A cluster must contain at least one Fib level and have `score ≥ FibConfMinScore` (2; P-15, decided as recommended). Then:
| Mode | Qualifies when |
|---|---|
| MtfOnly | tfCount ≥ 2 |
| FibPlusFamily | tfCount ≥ 1 and famCount ≥ 1 |
| Any (**default; P-17, decided as recommended**) | tfCount ≥ 2 or famCount ≥ 1 |

Gate 0 (mode fixed at Any) registers qualifying clusters under three **disjoint** types: `CONF_MTF` (tfCount ≥ 2, famCount = 0), `CONF_FIBFAM` (tfCount = 1, famCount ≥ 1), `CONF_MTF_FAM` (tfCount ≥ 2, famCount ≥ 1). Quality = score, age = 1 (rebuilt each RTH open).
**Report-only control `CONF_NOFIB` (P-9):** clusters of the witness list alone (no Fib member) with famCount ≥ 2, built by a second clustering pass over the witness list only; it shows whether Fib adds anything over the other families' own agreement.

### 5.6 Holm, report-only rows and result lines (Gate 0)
- **Registered types:** `G0fTypes = { FIB_236, FIB_382, FIB_500, FIB_618, FIB_786, FIB_X1272, FIB_X1618, CONF_MTF, CONF_FIBFAM, CONF_MTF_FAM }` (10 types; adding 15m and the doubling ranges adds no registered type, only report-only splits) (a new static list; `AllTypes` is unchanged).
- **Holm:** in `Finish()` the call becomes `HolmFixed(a2l, variant == 14 || variant == 15 ? G0fTypes.Length : AllTypes.Length)`. On Variants 14/15 the main `study` holds only G0-F types, so G0-F m = 10 is applied to them (fixed, conservative, as for the 36-type family). **Rev 1.4 recomputation:** 7 FIB types + 3 CONF types = **m = 10**, unchanged by P-2/P-11 (P-10 Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received). For every other variant the call is unchanged (m = 36).
- **Report-only rows** never go through `study`:
  - A second `_LevelStudy fibAux` is created on Variants 14/15 in EventStudy mode only, with the same config, session reference and 5m bars as `study` (the `baStudy` pattern, L561).
  - It receives the per-τ split levels (Variant 14: the same candidates typed `FIB_<ratio>@15m`, `@30m`, `@60m`, `@D`, from the parallel list keyed by τ and range; duplicates are not merged here) and the per-range split `FIB_<ratio>@S20/@S40/@S80` (pooled across τ; **P-31, Decided (Ettienne, 2026-12-15 9:03 PM ET; recommended option)**). The labels use the actual strengths s_j, written `@S<s_j>`, so with the Gate-0 default FibPivot 20 they are `@S20/@S40/@S80`. Also `CONF_NOFIB` (Variant 15). Each aux row has key `type@price#no` numbered after the main candidates.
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
The Fib core, its `_PriceActionEngine` instances, the 60m `FibRthBucket`, the 5m tolerance ATR and `fibAux` are allocated in `Configure()` only when `!m_shadow` and Variant is 14 or 15. For every other Variant nothing is allocated and no code path changes (T-F20).

### 7.2 Strategies: where the host lives (decision)
**The Fib host lives in `_CustomSignal`**, with the `fibWitnesses` virtual hook overridden by `_VolumeProfileBase` and `_VolumeProfileFuturesBase` (§5.1.2). Reasons:
- `HtfStreams`, `HtfClosedIndex`/`HtfClosedBar`, `rollOn(ds)`, `InstrumentProfileOf`, the trace writer, the A2-33 `levelStudyAdd` hook and the DVP rails all live in `_CustomSignal`. Putting the host there keeps the feed, lifecycle and outputs in one place, next to the M-DVP host it mirrors.
- The witness sources live in the VP bases. A virtual hook is the existing pattern for exactly this split (`entryGateLevels`: default on `_CustomSignal`, filled by `_VolumeProfileFuturesBase` from `Session` and `PriorRthProfile()`).
- A strategy on a plain `_CustomSignal` still gets Fib levels and MTF-only confluence. Hosting in `_VolumeProfileBase` would deny it Fib levels for no reason.

Details:
- `_CustomSignal` gets `protected FibConfig FibConfig` (no `[Input]`), created lazily like `DvpConfig`/`PriceActionConfig`. The engine starts in `StartCalc` only when `FibConfig.enabled`, and steps only on closed Data1 bars.
- `fibWitnesses` is called only when Fib is enabled and `FibConfMode` needs witnesses.

### 7.3 Cost
- Each closed τ-bar costs one `Add()` per doubling range, so FibRanges `Add()` calls (3 by default), one for each range engine of that τ. Levels are rebuilt only when a range changes.
- Clustering is O(n²) over n ≤ 84 Fib levels (4 timeframes × 3 ranges × 7 ratios) plus the witness levels and runs only at the RTH open (Gate 0), or in strategies when a range changed or the rounded witness price set differs from the last one.
- No per-bar allocation: ring buffers and a pooled `LevelRef` list (the `DvpLattice` pattern).
- N-F8 reports the run-time ratio with and without the engine; there is no hard gate in v1.

---

## 8. Logging
All lines go through the existing per-line sinks (Gate0 `journal / warn / debug / error` delegates; the `_CustomSignal` trace writer, one `File.AppendAllText` per line). No `StreamWriter`, no held-open files.

| Line | Level | When |
|---|---|---|
| `G0F PRE-REGISTERED (spec g0-fib-mtf rev 1.5, prereg gate0-prereg-fib-mtf rev 1.5): …constants…; Holm G0-F m = 10 over <types>; report-only <types> outside Holm` | Journal | Gate 0 only, in `Configure()`, **only when variant is 14 or 15** (and `StudyMode && !m_shadow`), written after the unchanged shared `PreRegistration()` line. The shared line is not edited, so Variants 0..13 stay byte-identical. On 14/15 the G0F line states that its m = 10 replaces the shared line's m for this run. |
| `FIB CONFIG class=… root=… tick=… tie=… tfs=… pivot=… ranges=… strengths=… look=… minLegAtr=… legPctl=… legCalibN=… ratios=… mode=… tolAtr=… atr5=… minScore=… nearAtr=… witnesses=… dailySession=… h60Align=…` | Info | once, on the first calculated bar (rev 1.6). `dailySession` and `h60Align` = `RTH\|Other\|Unknown`, or `None` when no daily / no 60m stream is active; read then through `FibInstrumentRules.SessionLabel` |
| `FIB WARMUP tf=… r=… need=…` / `FIB CALIB warming tf=… r=…` | Info | once per (τ, range) |
| `FIB RANGE tf=… r=… id=… dir=Up/Down aT=… bT=… confT=… legAtr=… lagBars=…` | Journal | on every new swing |
| `FIB EMPTY tf=… r=… reason=Lookback/MinLeg/Warmup` | Debug | when a swing becomes empty |
| `FIB CONF n=… top: score=… tf=… fam=…` | Debug | after each clustering |
| `FIB CONF skip reason=Atr5NaN/Atr5Zero/None atr5=…` | Debug | when the 5m ATR becomes unusable, or usable again (`reason=None`) (§5.2) |
| `FIB FEED dropped tf=… ds=… n=… dropped=… maxBack=… (history before MaxBarsBack is not read)` / `… (closed bars missed beyond MaxBarsBack)` | Info on a slot's first feed / Warning on a later gap | strategies, when bars older than the replay floor were not read (§3.2; rev 1.6) |
| `FIB DAILY skip day=yyyy-MM-dd reason=mid-session roll (daily bar not fed)` | Info | Gate 0, when a roll after the session's first RTH bar makes that session's daily τ-bar a mixed-contract bar (§3.1; rev 1.6, #222) |
| `FIBT SETUP …`, `FIBT STATE …`, `FIBT LVL …`, `FIBT CONF …`, `FIBT TIMING …` | Info / Journal / Info | `_FibLevelsTest` only (§10.4; rev 1.6, #223) |
| `FIB DAILYSTAMP ds=… n=… stamp=… seenClosedAt=…` | Debug | strategies, each daily bar first seen closed: its own stamp and the Data1 time used as its close time (§2.3) |
| `G0F REPORT …` (per-τ split, per-range split `@S<s_j>`, `CONF_NOFIB`) | Journal | Gate-0 `Finish`, Variants 14/15 EventStudy only |
| `FIB WARN mode=MtfOnly activeSlots=… : fewer than 2 active Fib slots, no cluster can qualify` | Warning | strategies, at startup, when `FibConfMode` is `MtfOnly` and fewer than 2 Fib slots are active (rev 1.5.5); the run continues |
| validation / instrument failures | Error, then throw | start |

Times are written `yyyy-MM-dd HH:mm:ss` (exchange time, invariant culture). Enum fields are written with `ToString()`, output only.

---

## 9. Test plan

### 9.1 Unit tests (off-MC)
**Wiring.** `_FibLevels.Function.CS` has three regions: `// <fib-core>` (ratios, swings over hosted `_PriceActionEngine`, levels, calibration, clusterer, `FibConfig`), `// <fib-feed>` (`FibHtfFeed`; rev 1.6: it calls `_MtfMath.ClosedIndex` for the closed-bar rule instead of copying it, and MtfTests already links `_MtfMath`) and `// <fib-instr>` (`FibInstrumentRules`, needs `EAssetClass`). Each suite's `gen.sh` extracts the regions it needs into `Generated/` (as Gate0Tests already extracts `<dvp-core>`), or the suite links whole files with the existing `<Compile Include="..\..\<file>" Link="Linked\<file>.cs" />` pattern:
- **Gate0Tests:** links `_PriceActionEngine.Function.CS` and `_RollDetector.Function.CS`, plus `tests/PriceActionTests/McShim.cs` for the `IInstrument` type the engine's adapter names. It extracts `<fib-core>`.
- **MtfTests:** extracts `<fib-feed>` only (it links only `_MtfMath` today).
- **InstrumentTests:** extracts `<fib-instr>` next to its `<instr-core>` extraction.
- **LevelStudyTests:** links `_LevelRef`.
- **Root strategy and base changes** (`_CustomSignal`, `_VolumeProfileBase`, `_VolumeProfileFuturesBase`, `_FibLevelsTest`): compiled against the MC stubs by `tests/GxMcCompile`. Add `_FibLevelsTest.Strategy.CS` to `TOUCHED` in `stage-root.py` and `_FibLevels.Function.CS` to its function list. `tests/SandboxCompile` does not stage root files.

| ID | Suite | What it pins |
|---|---|---|
| T-F01 | Gate0Tests | Hosted engine config validates (`layers = 1`, `minBreakoutLayer = 0`) for every strength 20/40/80 (160 with 4 ranges); pivots equal the engine's own `LastHigh/LastLow`; both tie rules; doubling ladder s_j = FibPivot·2^(j−1) |
| T-F02 | Gate0Tests | Warm-up: no pivot before `IsWarm`; the first pivot confirms at bar max(14, 2s+1); `OnRoll` restarts warm-up |
| T-F03 | Gate0Tests | Anchor per (τ, j) (DV-5.2, endBar = latest closed τ-bar): B/A selection, tie order, lookback 8·s_j inclusive, no fallback |
| T-F04 | Gate0Tests | Min leg: ATR term; percentile term with rank ⌈p·n⌉, history recorded before the leg filter, n < 20 → off, roll restart |
| T-F05 | Gate0Tests | L(f), E(f), up- and down-legs; `Math.Round(x / tick) * tick` incl. exact midpoints (to even); every preset mask; Custom mask 0 / undefined bits fail |
| T-F06 | Gate0Tests | No repaint: live set at T = set from history truncated at T, 200 random T |
| T-F07 | Gate0Tests | `FibRthBucket`: RTH-anchored 60m boundaries 10:30 … 15:30, last bucket 15:30–16:00 short (`short=1`); half-day early close closes the open bucket (short when not on a boundary, not short on a boundary); data ending early; tick-data PreBar close vs minute-data PostBar close; differs from `Gate0Bucket(60)` on the same bars; 15m and 30m buckets unchanged; roll flush; daily bar from `rthO/H/L/C`, stamped with the last RTH bar's close time (normal day, half-day early close, data ending before the RTH end), never the trading-day date |
| T-F08 | Gate0Tests | Registration at RTH open uses only swings created before the open bar; **daily case:** a daily swing whose confirming pivot completes at the close of session D is not registered at the open of D and is first registered at the open of D+1 with age 1 (also across a weekend and a half-day); no daily level is ever registered at an open on or before its confirming session's close; age rule; `MaxAge` cut; keys `type@price#no` unchanged |
| T-F09 | Gate0Tests | Roll reset: no swing spans a splice; warm-up and leg history restart |
| T-F09b | Gate0Tests | G0-c: `m_ba` has no Fib core; `Configure` refuses BackAdjusted on 14/15; no `~BA` FIB/CONF rows |
| T-F10 | MtfTests | `FibHtfFeed` + the HtfClosedIndex rule: Close → fed; None with t2 ≤ t1 → fed; None with t2 > t1, Open, Inside → not fed; skip / feed one / replay oldest-first; each number exactly once |
| T-F11 | Gate0Tests | Tolerance = 0.30 × ATR5, inclusive boundary; no tick floor; no clustering while ATR5 is NaN or ≤ 0, with the `FIB CONF skip` line; strategy 5m ATR reset on `rollOn(1)` for futures only |
| T-F11b | Gate0Tests | Strategy-side 5m Wilder ATR14 on RTH 5m buckets built from Data1 equals Gate 0's `m_atr5` on the same bars; roll reset; refuses Data1 coarser than 1 minute (Regular Minute 5, Minute 15, Hour, Day) with the named exception (P-32) |
| T-F12 | Gate0Tests | Clustering determinism over 100 permutations |
| T-F13 | Gate0Tests | Scores with 4 Fib groups (tfCount 0..4), one Fib group per τ across ranges (`nRanges` diagnostic), the disjoint CONF types, the mode table, the `CONF_NOFIB` pass; strictness settings `FibConfMinScore`, `FibConfMode`, `FibNearAtr` change the published set as specified |
| T-F14 | Gate0Tests | Variant 15 witness list: built with families 1..13 on regardless of variant, the listed types only (no HCV arms), never registered; registration-path output unchanged |
| T-F15 | LevelStudyTests | `ELevelKind` appends `FibRet, FibExt, FibConf` (`DvpConf` keeps its ordinal); `StudyType`/`StudyKey` |
| T-F16 | InstrumentTests | `FibInstrumentRules`: Future → LeftInclusive, Stock/SpotFx → Strict, Index/Crypto/Unsupported → refusal reason |
| T-F17 | Gate0Tests | DevEnd: nothing registered on or after 2025-01-01 (main and aux) |
| T-F18 | Gate0Tests | Per-variant registration table §4.1 incl. ControlFL/ControlRT prefixes; Variant 0 without 14/15; duplicate rule across τ and ranges; report-only splits @15m/@30m/@60m/@D and per-range `@S20/@S40/@S80` (P-31); aux rows outside Holm |
| T-F24 | MtfTests / GxMcCompile | §10.2 validation: 3 stream timeframes accepted; `FibStream1` = 0 refused; `FibStream2` = 0 and `FibStream3` = 0 accepted as off slots, with the direct mapping kept and tfCount counting only active slots (rev 1.5.4); `FibConfMode` = `MtfOnly` with `FibStream2` = `FibStream3` = 0 (1 active slot) writes the `FIB WARN mode=MtfOnly` line once and does not throw; with 2 active slots no such Warning (rev 1.5.5); stream resolutions per slot; Data1 rule with typed `Bars.Info.Resolution.Type`: Tick, Second and Regular Minute 1 accepted; Regular Minute 5, Minute 15, Hour and Day refused with the named exception (P-32); no `FibUseData1` input exists; duplicate timeframes compared by duration (Minute 60 vs Hour 1 refused); `FibConfMinScore` 2 and 8 accepted, 1 and 9 refused (P-30); strictness inputs out of range refused |
| T-F19 | Gate0Tests | Holm: m = 10 (7 FIB + 3 CONF) on Variants 14/15, m = 36 otherwise; aux rows have pHolm cleared to NaN and verdict cleared after `Analyse`, and appear only as `G0F REPORT` lines with no verdict |
| T-F20 | Gate0Tests | **Byte-identity:** journal and result hashes of Variants 0..13 (incl. BackAdjusted runs) and every canary equal origin/main; the `G0F PRE-REGISTERED` line appears only on 14/15 |
| T-F21 | RepoLintTests | New .CS files listed in `PLStudies.csproj`; no `Enum.Parse` or name-based reflection |
| T-F22 | MtfTests | "Strictly after": on the Data1 bar where the confirming τ-bar becomes closed, the published set is still the old one; it changes on the next Data1 bar. The deferred publish is part of `FibHtfFeed` (it holds a pending revision until the next Data1 call), so it is testable without MultiCharts. Daily case (B-R4-1): a daily bar stamped 00:00 of its date, or with a Status None stamp ≤ the Data1 time, is not fed while it is the newest daily bar and no later trading day has arrived; it is fed when daily k+1 exists (bar existence) or, on a Globex-keyed host (`FibGlobexDayKeyed`), when a Data1 bar of a later `tradingDayKey` arrives, with that call's Data1 time; **B-R51-1 case:** a Globex-template daily stamped 18:00 of the previous day on a calendar-keyed host (`FibGlobexDayKeyed` false) is not released by the Data1 bars after midnight or during the next RTH session, and is fed only when daily k+1 exists; replayed dailies share that time; its ranges are usable only from the next Data1 bar |
| T-F23 | GxMcCompile | `_CustomSignal` host, the two `fibWitnesses` overrides and `_FibLevelsTest` compile against the MC stubs |

### 9.2 Native checks (Analyst on EttienneMiniPC)
Analyst sets up the charts. Dev window only (data before 2025-01-01). Results are reported as counts and signs only, and nothing is saved to the workspace.
| ID | Check |
|---|---|
| N-F1 | Compile in the PowerLanguage .NET Editor (staged by copy); no errors |
| N-F2 | `_TestGate0` Variant 14 on @ES 1-minute (2024 window): `G0F PRE-REGISTERED` and `FIB CONFIG` lines correct, swings journaled with lag = s_j τ-bars, 0 Errors, G0-F rows and `G0F REPORT` rows present |
| N-F3 | `_TestGate0` Variant 15: CONF rows, `CONF_NOFIB` report row, 0 Errors; BackAdjusted on Variant 15 stops with the §2.5 message |
| N-F4 | Regression: Variants 1 and 6 (spot check) give the same journal as the pre-change build, same chart and dates; no `G0F` line |
| N-F5 | `_FibLevelsTest` on @ES 1-minute with Data2 15m, Data3 30m (default template) and Data4 daily on an RTH template (P-29 layout, decided); plus a 60m stream on an RTH template to check the P-27 alignment against Gate 0's RTH-anchored 60m buckets: levels change only on the Data1 bar after an HTF bar closed; strictness inputs changed one at a time change the published clusters as §10.2 says; Data Window values match an offline recomputation from the logged closed HTF bars. **Daily stamp check (B-R4-1):** each `FIB DAILYSTAMP` line is compared with the session close; the daily ranges' createdTime must equal `seenClosedAt`, never `stamp`, and must fall on the first Data1 bar of the next session when the daily bar closes at the session end. With overnight bars in Data1 (Globex template), the daily is seen closed at the start of the next trading day (18:00 ET), on Globex-keyed hosts by the later-trading-day release, and on other hosts only when the next daily exists |
| N-F6 | Same as N-F5 on @NQ |
| N-F7 | Detection: SPY chart logs `class=Stock tie=Strict` and runs; an unsupported chart stops with the clear exception; profiles off + Fib on stops with the null-profile message |
| N-F8 | Run time with the engine on vs off (same chart), reported as a ratio |

---

## 10. Inputs

### 10.1 Gate 0
`_TestGate0` gets **no new inputs**. Variant 14/15 selects the families, and every Fib parameter is a pre-registered `Gate0Engine` constant (see the prereg note). **The strictness settings are fixed pre-registered values in Gate 0, not inputs** (Ettienne, 2026-12-15 8:57 PM ET): minimum score 2, mode Any, no near-ATR limit.
- **Timeframes and ranges:** 15m / 30m / 60m (RTH-anchored) / daily; Keller doubling with FibPivot 20, FibRanges 3 (strengths 20/40/80; P-28); lookback 8 × strength.
- **Leg filter:** minimum leg 1.5 ATR_τ; percentile off; calibration history 50.
- **Ratios:** StandardExt.
- **Confluence:** mode Any; tolerance 0.30 × `m_atr5`; min score 2; no near filter.
- **Fixed rules:** tie rule by asset class.

Gate-0 constants are pre-registered and never optimized.

### 10.2 Strategy inputs (individual native `[Input]`s)
Every consumer strategy (and `_FibLevelsTest`) declares the inputs it needs from this list and copies them into `FibConfig` in code. Header section 17 documents each one as below. Defaults are the same for **ES and NQ** (and the micros); scaling comes from tick and ATR. Every default is a P-item in §12.

| Input | Type | Default | Units | Constraints | Purpose / behaviour |
|---|---|---|---|---|---|
| `FibStream1` | int | 2 | data stream | ≥ 2, listed in `HtfStreams` | Fib stream 1 (P-18, decided: 2/3/4). **Resolution: 15m** (P-29, decided) |
| `FibStream2` | int | 3 | data stream | 0 = off, else ≥ 2, in `HtfStreams`, distinct | Fib stream 2. 0 turns FibTf2 off (rev 1.5.4). **Resolution: 30m** (P-29, decided) |
| `FibStream3` | int | 4 | data stream | 0 = off, else as FibStream2 | Fib stream 3. 0 turns FibTf3 off (rev 1.5.4). **Resolution: daily on an RTH template** (P-29, P-4) |
| `FibPivot` | int | 20 | τ-bars each side | 2..100 | Keller base pivot strength; range j uses FibPivot·2^(j−1) (P-11) |
| `FibRanges` | int | 3 | ranges per timeframe | 1..4 | Number of doubling ranges on each timeframe (P-28, decided: 3, strengths 20/40/80) |
| `FibLookMult` | int | 8 | × strength, τ-bars | 2..20 | Max age of both anchors (DV-5.2) |
| `FibMinLegAtr` | double | 1.5 | ATR_τ | ≥ 0 | Minimum swing size |
| `FibMinLegPctl` | double | 0 | fraction 0–1 | 0 ≤ x < 1 | Optional self-calibrated minimum (§2.4); 0 = off |
| `FibRatioSet` | `EFibRatioSet` | StandardExt | — | enum | Which ratios to emit |
| `FibRatioMask` | int | 0 | `EFibRatio` bits | read only when Custom; then non-zero, defined bits only | Custom selection (optimizer companion) |
| `FibConfMode` | `EFibConfMode` (typed enum, never a string) | Any | — | MtfOnly needs ≥ 2 active Fib slots; FibPlusFamily needs a non-Fib group. If `MtfOnly` is set with fewer than 2 active Fib slots, Validate writes a Warning at startup and does not throw (rev 1.5.5) | **Strictness:** which clusters qualify (§5.5) |
| `FibConfTolAtr` | double | 0.30 | ATR of 5m (Wilder 14) | 0 < x ≤ 1 | Tolerance (P-5, decided: Keller 0.30 × ATR on 5m) |
| `FibConfMinScore` | int | 2 | witness count | 2..8 (P-30, decided) | **Strictness:** minimum published score |
| `FibNearAtr` | double | 6.0 | ATR of 5m (Wilder 14, same source as the tolerance) | > 0 | **Strictness:** levels farther than this from the last close are not published or clustered (strategies only). Rev 1.6, as built: `Near()` returns false while ATR5 is NaN or ≤ 0, so during that warm-up or not-ready state no level counts as near; confluence is not published then anyway (§5.2) |
| `FibWitnessVp` | bool | true | — | — | Count VP levels (VP bases only) |
| `FibWitnessVwap` | bool | true | — | — | Count VWAP slots ± σ (VP bases only) |
| `FibWitnessPriorDay` | bool | true | — | — | Count prior RTH H/L/C, IB, overnight (futures base only) |
| `FibWitnessDvp` | bool | false | — | — | Count M-DVP rails (only if DVP is enabled) |

**Strictness settings adjustable (Ettienne, 2026-12-15 8:57 PM ET).** `FibConfMinScore`, `FibConfMode` and `FibNearAtr` are fields of the core config `FibConfig` (`minScore`, `mode` of the typed enum `EFibConfMode`, `nearAtr`) and of the strategy host's `FibConfig` property on `_CustomSignal`. **Every signal that uses the Fib/confluence engine declares them as individual native `[Input]`s** with the names, types, defaults, units and ranges above, copies them into `FibConfig` in code, and documents them in its header §17. Defaults stay 2, Any and 6.0. In Gate 0 they are fixed pre-registered constants (§10.1), not inputs. `FibNearAtr` is measured in the same 5m ATR as the tolerance, so the units do not depend on which timeframe is FibTf1.

**Timeframe slots and validation** (`FibConfig.Validate()` reports every violation in one Error line, then throws; no clamping):
- **Slot mapping (rev 1.5.4):** direct, `FibStream1` → FibTf1, `FibStream2` → FibTf2, `FibStream3` → FibTf3, with no shifting or skipping. `FibStream1` is required: Validate refuses `FibStream1` = 0 with "FIB: FibStream1 is required; FibStream1 is 0". `FibStream2` or `FibStream3` = 0 turns that slot off; the off slot's FibTf group stays empty and never scores. Data1 is never a Fib slot (P-32). Every active slot runs the same doubling ladder (FibPivot, FibRanges).
- **Limits:** the number of active strategy timeframes must be 1..3 (`FibStream1` plus any of `FibStream2/3` not 0; Gate 0 has 4). A stream that is not listed in `HtfStreams` or a duplicate stream fails.
- **Data1 (P-32, Decided (Ettienne, 2026-12-15 9:07 PM ET; alternative chosen); N-R51-1):** the check reuses Gate 0's guard `Gate0Data1.Check(bool regular, EGate0BarUnit unit, long size, string label)` (`_Gate0.Function.CS` L56–62), with `regular = Bars.Info.Resolution.ChartType == ChartType.Regular` and a typed switch on `Bars.Info.Resolution.Type` mapping `EResolution.Tick` → `EGate0BarUnit.Tick`, `EResolution.Second` → `EGate0BarUnit.Second`, `EResolution.Minute` → `EGate0BarUnit.Minute`, every other member → `EGate0BarUnit.Other`. It accepts only Regular charts with Tick size 1, Second size dividing 60 (1..60), or Minute size 1. When it returns non-null, Validate fails with "FIB: Fib strategies need 1-minute or finer Data1 (Tick 1, N-second with N dividing 60, Regular Minute 1); <Gate0Data1 reason>". The label is for the message only, never parsed.
- **Slot resolution:** each Fib stream must be Regular with a resolution of at least 15 minutes (typed members: `BarsOfData(ds).Info.Resolution.ChartType == ChartType.Regular`; `Resolution.Type == EResolution.Minute` with `Size >= 15`, or `EResolution.Hour`, or `EResolution.Day`). Two Fib streams with the same **duration** fail with "Fib streams: duplicate timeframe". The duration is compared in minutes (Minute size = size, Hour size = 60 × size, Day = one session), so Minute 60 and Hour 1 are the same timeframe (N-R4-4).
- **5m ATR:** always built from closed Data1 bars; Data1 is 1 minute or finer by the Data1 rule above (§5.2).

### 10.3 Outputs that strategies consume (`_CustomSignal`, read-only)
- `ELevelKind` **appends** `FibRet, FibExt, FibConf` after `DvpConf` (ordinals unchanged).
- `IReadOnlyList<LevelRef> FibLevels(int slot)`: the current levels of one timeframe slot, all ranges.
  - Kind FibRet or FibExt; `quality` = the ratio value; `tag` = `FIB:<tf>:S<strength>:<ratio enum name>:<rangeId>`.
  - `createdTime` = the time of the τ-bar on which the set was (re)created (rev 1.6; B's confirmTime when the set was created by B's confirmation, kept separately as `bConfirmTime`, §2.3); `sourceT0/T1` = the A/B extreme times; `dataStream` = the slot's stream; roll flags as for other LevelRefs.
- `IReadOnlyList<LevelRef> FibConfluence()`: qualifying clusters as zone LevelRefs (kind FibConf, `quality` = score), plus `FibCluster FibClusterAt(int i)` (tfCount, famCount, score, nRanges, witness bitmask).
- `int FibScoreAt(double price)`: the number of witness groups within tol of a price, without clustering (like DV-6.4 `FamiliesAt`).
- `bool FibRange(int slot, int range, out FibSwingInfo s)`: the current anchor pair, direction, leg in ATR and confirm time of doubling range `range` (1..FibRanges) in one timeframe slot; false when that range is empty.
- `long FibRevision`: increments whenever any published set changes.
- `protected double FibAtr5Value` (rev 1.6, PR-F4 #223): read-only; the strategy 5m Wilder ATR14 the tolerance uses (§5.2), as of the last closed RTH 5m bucket before the current Data1 bar; NaN while Fib is off or fewer than 14 buckets have closed. Added for `_FibLevelsTest`; no behaviour change.
- **A2-33 hook:** with `LevelStudyConfig.enabled` and Fib enabled, the host calls `levelStudyAdd` for FibRet/FibExt/FibConf on the first closed bar of each new trading day, as M-DVP DV-12.1 does.

---

### 10.4 Test strategy `_FibLevelsTest` (rev 1.6, as built in PR-F4 #223)
The spec left the test strategy's output open; this records what #223 built and what N-F5 … N-F8 checked.
- `_FibLevelsTest : _VolumeProfileFuturesBase`, so it has the §5.1.2 witness groups and the Globex-keyed daily release. It never sends an order. It declares all 18 §10.2 inputs as individual native `[Input]`s with the §10.2 defaults, copies them into `FibConfig` and sets `FibConfig.enabled` in `StartCalc` before `base.StartCalc()`, and fills `HtfStreams` from its active Fib streams. Header section 17 documents every input.
- `static readonly bool BaselineFibOff = false`: a compile-time switch, not an input, like `_DvpEngineTest`'s `BaselineDvpOff`. `true` leaves the Fib engine off for the N-F8 timing baseline; it needs a temporary edit and a recompile, and is set back to false afterwards.
- Log lines (times `yyyy-MM-dd HH:mm:ss`):
  - `FIBT SETUP streams=<1>/<2>/<3> data1=… data2=… data3=… data4=… data5=… barZone=… fib=on|off` (Info, first closed bar; a stream that does not exist reads `missing`).
  - `FIBT STATE t=… et=… rev=… close=… atr5=… ranges=[s1r1:<rangeId>/<Up|Down>/<a>/<b>/<createdTime> … ]` (Journal, on each closed Data1 bar where `FibRevision` changed; `empty` for an empty range; `t` is the chart's bar time, `et` the same time in US Eastern; `atr5` = `FibAtr5Value`).
  - `FIBT LVL s=… kind=FibRet|FibExt px=… ratio=… created=… aT=… bT=… ds=… tag=…` (Journal, same bars; one per published level).
  - `FIBT CONF i=… px=… lo=… hi=… score=… tf=… fam=… nRanges=… mask=… tag=…` (Journal, same bars; one per published cluster).
  - `FIBT TIMING fib=on|off elapsedMs=… bars=…` (Info, on the last bar on the chart or in StopCalc; N-F8 compares `fib=on` with `fib=off`).
- N-F7 "profiles off" (`InstrumentConfig.enabled = false`) needs a temporary edit in a scratch copy, because `InstrumentConfig.enabled` is not an input.

---

## 11. Implementation order and PR breakdown (Coder)
**Status (rev 1.6):** PR-F1 #220 (merged 2026-12-16 22:42 ET), PR-F3 #221 (2026-12-17 09:26 ET), PR-F2 #222 (09:43 ET) and PR-F4 #223 (11:53 ET) are merged to main. Analyst's native checks for these PRs passed, including N-F5 … N-F8 on #223.

**No stacked PRs.**
- Each code PR is branched from main and opened (or rebased onto main) only **after its dependency has merged to main**, which is the lesson from #194/#195 and #206/#207.
- Each PR adds its new .CS files to `PLStudies.csproj` as `Compile Include`. Commit only that deliberate change, never the editor's automatic rewrites.
- Each PR also adds the files to the test suites' compile or extraction lists (§9.1).

| PR | Content | Starts after | Done when |
|---|---|---|---|
| **PR-F1** | `_FibLevels.Function.CS`: `<fib-core>` (enums, `FibRatios`, doubling ranges over hosted `_PriceActionEngine`, `FibLevelSet`, `FibRthBucket`, strategy 5m Wilder ATR, calibration, `FibClusterer`, `FibConfig` + `Validate`), `<fib-feed>` (`FibHtfFeed`), `<fib-instr>` (`FibInstrumentRules`); suite wiring. No host changes | #214 merged | T-F01–F06, F10, F11–F13, F16, F22 pass |
| **PR-F2** | Gate 0: `EGate0Family.Fib/MtfConfluence`, Variant 0..15, BackAdjusted refusal on 14/15, 15m/30m buckets, RTH-anchored 60m `FibRthBucket` (P-3), daily RTH feed with real close time, doubling ranges (P-11), 5m tolerance ATR (P-5), `candidates()` predicate refactor, witness list, family 14/15 blocks, `G0fTypes` and the Holm branch, `fibAux` and `G0F REPORT` lines, the `G0F PRE-REGISTERED` line, `_TestGate0` header text and the null-profile check on 14/15 | PR-F1 merged | T-F07–F09b, F14, F17–F20 pass |
| **PR-F3** | `ELevelKind` append; `_CustomSignal` host (`FibConfig` property, lazy start, HtfClosedIndex feed through `FibHtfFeed`, `fibWitnesses` hook, `FibGlobexDayKeyed` virtual (false) with the `_VolumeProfileFuturesBase` override (true) (§2.3, B-R51-1), detection, logging, outputs §10.3, A2-33 hook); the `_VolumeProfileBase` and `_VolumeProfileFuturesBase` overrides | PR-F1 merged (independent of PR-F2) | T-F15, F21, F22, F23 (bases) pass |
| **PR-F4** | `_FibLevelsTest.Strategy.CS` (all §10.2 inputs as individual native inputs, incl. the three strictness inputs; full header incl. section 17 documenting every input with default, units and range), added to GxMcCompile `TOUCHED` | PR-F3 merged | T-F23, T-F24 pass |
| Analyst | Native checks N-F1–N-F8, then a docs PR (catalogue §13, engines manual) | PR-F2–F4 merged | results by count and sign |

---

## 12. Decisions and remaining Proposed items

### 12.1 Decided or taken (Ettienne's §12 card, 2026-12-15 8:55 PM ET; his 8:57 PM ET strictness note; his P-27..P-31 answers, 9:03 PM ET; his P-32 answer, 9:07 PM ET)
"Decided" rows are Ettienne's own answers. Rows marked **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received** were not answered by him and are not presented as his decisions.
| ID | Choice | Decision | Where specced |
|---|---|---|---|
| P-1 | Extension convention | **Decided (as recommended):** E(f) = A + f·D, beyond B | §1.2 |
| P-2 | Gate-0 Fib timeframes | **Decided (against the recommendation):** 15m, 30m, 60m, daily (four timeframes) | §3.1, §5.1, §5.4, §5.6 |
| P-3 | 60m alignment | **Decided (against the recommendation):** RTH-anchored from 09:30, new `FibRthBucket` | §3.1, §3.2 |
| P-4 | Daily stream template | **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received:** RTH day-session template; `dailySession` label only | §3.2 |
| P-5 | Confluence tolerance | **Decided (against the recommendation):** Keller's 0.30 × ATR on 5m (Gate 0 `m_atr5`) | §5.2 |
| P-6 | Leg filter | **Decided (as recommended):** 1.5 × ATR_τ, percentile off; doubling does not replace it | §2.2, §2.4 |
| P-7 | G0-c shadow | **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received:** families 14/15 never in the shadow | §2.5 |
| P-8 | Variant 0 | **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received:** stays families 1..13 | §4.1 |
| P-9 | Report-only control | **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received:** keep `CONF_NOFIB` | §5.5 |
| P-10 | Holm | **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received:** separate G0-F family, m = 10, fixed | §5.6 |
| P-11 | Pivot strengths | **Decided (against the recommendation):** Keller-style doubling on one timeframe: strengths 20/40/80 on each τ, lookback 8 × strength | §2.1, §2.2 |
| P-12 | Ratio set | **Decided (as recommended):** StandardExt, seven ratios incl. extensions | §1.1 |
| P-13 | Gate-0 witness groups | **Decided (as recommended):** VP, VWAP/AVWAP, PriorDay incl. IB/ON | §5.1.1 |
| P-14 | Build timing | **Settled (Ettienne, 2026-12-15, t932u):** build now | — |
| P-15 | `FibConfMinScore` | **Decided (as recommended; question skipped):** 2; adjustable strategy input (8:57 PM ET) | §10.2 |
| P-16 | `FibNearAtr` | **Decided (as recommended; question skipped):** 6.0 in strategies only; adjustable strategy input (8:57 PM ET) | §10.2 |
| P-17 | `FibConfMode` | **Decided (as recommended; question skipped):** Any; adjustable typed-enum strategy input (8:57 PM ET) | §10.2 |
| P-18 | `FibStream1/2/3` | **Decided (against the recommendation):** 2 / 3 / 4, with a daily Data4 | §3.2, §10.2 |
| P-19 | `FibUseData1` | **Superseded by P-32 (Ettienne, 2026-12-15 9:07 PM ET):** the input is dropped, so Data1 is never a Fib timeframe. Earlier status: Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received: false | §3.2, §10.2 |
| P-20 | `FibWitness*` | **Decided (as recommended):** VP, VWAP, PriorDay on; DVP off | §5.1.2 |
| P-21 | `FibRatioMask` | **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received:** 0 | §10.2 |
| P-22 | `FibLegCalibN` | **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received:** 50, minimum 20, rank ⌈p·n⌉ | §2.4 |
| P-23 | Tie rule | **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received:** Future LeftInclusive, Stock/SpotFx Strict | §6 |
| P-24 | ATR source for legs | **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received:** hosted engine `Atr` (SMA14); tolerance uses the 5m Wilder ATR (P-5) | §2.4, §5.2 |
| P-25 | Strategy witness scope | **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received:** completed prior profile only | §5.1.2 |
| P-26 | BackAdjusted on 14/15 | **Recommended; Ettienne was told these would be taken unless he objects (2026-12-15); no objection received:** refused with a clear error | §2.5 |
| P-27 | Strategy 60m alignment | **Decided (Ettienne, 2026-12-15 9:03 PM ET; recommended option):** a strategy 60m stream uses the RTH day-session template, logs `h60Align`, and is checked in N-F5/N-F6 | §3.2 |
| P-28 | Doubling ranges per timeframe | **Decided (Ettienne, 2026-12-15 9:03 PM ET; recommended option):** FibRanges = 3 (strengths 20/40/80) | §2.1, §10.2 |
| P-29 | Strategy stream layout | **Decided (Ettienne, 2026-12-15 9:03 PM ET; recommended option):** Data2 = 15m, Data3 = 30m, Data4 = daily (RTH) | §3.2, §10.2 |
| P-30 | `FibConfMinScore` range | **Decided (Ettienne, 2026-12-15 9:03 PM ET; recommended option):** 2..8 | §10.2 |
| P-31 | Report-only split by doubling range | **Decided (Ettienne, 2026-12-15 9:03 PM ET; recommended option):** added, `FIB_<ratio>@S<s_j>` (`@S20/@S40/@S80` at FibPivot 20), outside Holm | §4.1, §5.6 |
| P-32 | Strategy Data1 resolution (Coder B-R4-2) | **Decided (Ettienne, 2026-12-15 9:07 PM ET; alternative chosen):** drop `FibUseData1`; every Fib strategy requires Data1 of 1 minute or finer (Tick, Second, Regular Minute 1); Validate refuses anything else with a clear exception; the 5m ATR is always built from Data1 | §3.2, §5.2, §10.2 |

### 12.2 Still Proposed — for Ettienne's confirmation
None. All items P-1 … P-32 are decided, taken as recommended with no objection, settled (P-14) or superseded (P-19).

## 13. Catalogue and index changes
- This PR adds a **G0-F** row to the catalogue module table (`specs/trading-idea-catalogue.md` §2, after the Gate0 row) and a §8 build-order row, both marked "spec draft". `docs/trading-idea-catalogue.pdf` is not regenerated here.
- **Rev 1.6:** both G0-F rows now say built and merged (PR-F1 … PR-F4, #220–#223).
- The pre-registration note `specs/gate0-prereg-fib-mtf.md` is in this PR, so it is registered when #214 merges, before PR-F2.
- Rows that should change once code lands (not edited here):
  - **Gate0:** families 14/15 and the G0-F Holm family.
  - **F-CONF:** a pointer to the Fib confluence.
  - **YV-04 "Needs":** M-SWING fib → G0-F `FibLevels`. Its 0.705–0.886 zone needs Custom/Wide.
  - **A2-33 harness:** the FibRet/FibExt/FibConf kinds.
  - **Engines manual:** a new G0-F section.
