# PS-25 (= KD-01) · Accept-beyond-rail continuation on detrended rails (DVP rail continuation) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. ATR multiples (`DeltaAtr`, `StopRailAtr`, `MaxSigmaAtr`) are multiples of ATR, not percentages.

**Rev 1.0 (draft), Saturday 26 Dec 2026 (CT).** First Batch 2 spec for PS-25, written for Coder's spec review. Checked against `origin/main` @ `679d4a1` (after PR #248 merged): `specs/m-dvp-spec.md` rev 6.4, `specs/trading-idea-catalogue.md` (PS-25 §3.1, §3.16, §5.3), `specs/strategies/00-programme-overview.md` rev 1.21, and the live code (`_DvpEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PortMM.Function.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`). Every class, method, property and enum named below was read on that commit. Rules the sources do not settle are marked **PROPOSED** or **[GAP]** and listed in §14. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A close beyond a trend-relative value rail that *stays* beyond it means the trend has re-rated and the manifold is out of date; responsive traders who faded the rail are offside, and continuation runs to the next rail (Cat. PS-25, "Why it might work"). Keller B5 8.3 rule 5: "every rail a destination, every acceptance the entry" (a **hypothesis**, not census).
- **Source.** Keller B5 Ch 5.1 (loc 2684–2726), 5.4 #20/#21 (loc 3264), 5.2 #17 (loc 2753), 8.1 (loc 6058–6125), 8.3 rule 5 (loc 6186–6213); continuity with Keller B4 §8.4 / PS-01, PS-02, DV-02 (Cat. PS-25).
- **Evidence.** **C (+) family, FX/crypto, exhibit-level**; **setup untested**; **E for the geometry**. Accepted-rail exhibits: MFE/MAE 6.3/0.45 ATR FX, 6.2/0.3 crypto (loc 2684); #20/#21 ratios 19.6/24.0 FX, 47.0/undefined crypto (loc 6058). The book's own caveat: MAE is measured *after* acceptance was visible, and the population comparison of first-close vs after-acceptance entry was **not done**. **FX/crypto only · no true delta · ES prior 0** (Cat. PS-25, §3.16 evidence rule).
- **Question this host answers:** on ES, does entering after N-bar acceptance beyond a detrended VA rail beat entering at the first close beyond it, and beat shifted rails and a flat-profile twin (Cat. PS-25 Test · Kill)?
- **Holm.** PS-25 (KD-01's primary core only) is a member of the Holm family {PS-01, PS-02, DV-02, A2-31, PS-25}, **m = 5, family-wise α = 0.05**, fixed before any dev read; m stays 5 even if the A2-31/PS-25 tie-break drops one (Cat. PS-25, §3.16; m-dvp DV-1.9). The A2-31 vs PS-25 tie-break (> 70% trade overlap) uses dev data only, net expectancy after A2-40/A2-59, and is the only declared P&L choice.

## 2. Instruments and timeframes
- **Markets.** ES (MES for live sizing) (Cat. PS-25). NQ and other roots only as later replications; ES and NQ count as correlated replication (Prog §6 item 8).
- **Signal stream.** M-DVP streams 15m (Data1), 60m and 240m (Cat. PS-25). The primary reads the **15m Data1** stream. 240m is diagnostic only (m-dvp DV-7.5, Q4 DECIDED 2026-10-23). The 60m stream is MT-07's layer, not PS-25's primary.
- **Data.** 1m-built bars, unadjusted `@ES`; a fit window may not cross a roll (Cat. PS-25; m-dvp DV-1.7, DV-7.1: a window with a roll bar inside is truncated to start on the newest roll bar and fitted once `RollMinBars` = 60 post-roll bars have accrued, otherwise skipped). **ETH primary** (all bars); RTH-only is the sensitivity arm (m-dvp DV-7.6). RTH share of fit-window volume is journaled and results are split {< 50%, ≥ 50%}, report-only.
- **Chart start.** 2016-01-01 for dev and holdout evaluation runs, because the online degree path depends on the first bar the engine is fed (m-dvp Q21 DECIDED 2026-11-01; DV-3.10.8, DV-3.10.9). A holdout chart must start on the same first bar as the dev chart.
- **Layout for `ThreeCap`.** Data1 = @ES 15-minute, plus a separate **1-day** series named by `AdvDataStream` (§6).

## Current code on `main` (checked on `origin/main` @ `679d4a1`)
The file on `main` is `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS` (class `_PS_25_AcceptBeyondRail`, base `_VolumeProfileFuturesBase`). It is the 2026-11-15 sandbox port with later shared fixes (#159 sizer, T-C3 floor migration, the 2026-12-20 no-cost-row rule), **not** a full-spec build of this spec. `sandbox/_MT_07_HtfDetrendedRail.Strategy.CS` derives from `_PS_25_AcceptBeyondRail`, and `sandbox/_KD_05_HTFDetrendedRail.Strategy.CS` derives from `_MT_07_HtfDetrendedRail`, so any rebuild must keep those two derived files compiling.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Event rail | VAH/VAL (primary cell), POC as sweep axis | `dvpRailPrice(ds, ELevelKind.DvpVah, 0)` only; long only |
| Trigger / acceptance | `dvpTriggered` + `dvpAccepted(ds, rail, dir, N, true, 0)` + `!dvpBackInside`, each bar against its own rail | `m_hold` counts consecutive closes > VAH + 0.10 × `averageTrueRange(…, 14)` against the **current** VAH; no trigger test, no per-bar rail, no `BackInside` |
| Entry | buy-stop 1 tick above the high of the N-th acceptance bar, valid 2 bars | buy-stop `Math.Max(h0, h1) + tickSize()`, re-sent by `sandboxBook()` |
| Stop | max(lowest low of the acceptance bars − 1 tick, rail − 0.5 ATR) — reading **PROPOSED**, §14 item 2 | `Math.Min(Math.Min(l0, l1), vah − 0.5 × atr)` (the farther of the two) |
| Exit | primary: EX-05 trail + 41-bar time stop | fixed +2σ target (`ETargetMode.SingleTarget`), `TimeStopBars` 41, no trail |
| Filters | `sigmaAtr` ≤ 4 from `dvpSnapshot`; `dvpTradeable`; roll window | ATR(14) only; `rollSkip()`; `!IsRth()` blocks non-RTH bars (catalogue: ETH primary) |
| Side | long and short | long only |
| Inputs | §8 | `Gate`, `ExitMode`, `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream`, `NoEntryMinutesBeforeFlat` |
| Cost floor | `optionalCostFloor(1)` | `widen()` calls `optionalCostFloor(1)` (2026-12-20 rule) |
| Sizing | #159 ThreeCap | `sizerNeeds(...)` in `StartCalc`, `proposeSize` through `sized()` |

## 3. Engines
- **M-DVP** (`_DvpEngine`, created by the host only when `DvpConfig.enabled` is true; `protected DvpConfig DvpConfig` on `_CustomSignal`). Set `DvpConfig.enabled = true` in `Create()`. Engine settings are protected `DvpConfig` fields, never `[Input]`s (m-dvp DV-0.2). Defaults stay as in m-dvp §2: `winLen` 240, `degMode` `EDvpDegMode.SelfCalibrate`, `useFib` true, `confTol` 0.30.
- **Host API used (verified on `679d4a1`, all `protected` on `_CustomSignal`):**
  - `DvpSnapshot dvpSnapshot(int ds)` — the as-of t−1 fit for bar t, or null (engine off, warm-up, or a skipped roll window). Fields used: `sigmaAtr`, `atr`, `warming`, `degChanged`, `crossesRoll`.
  - `IReadOnlyList<LevelRef> dvpRails(int ds)` — current rails (`DvpPoc`, `DvpVah`, `DvpVal`, `DvpHvn`, `DvpLvn`, `DvpSigma`, `DvpFib`); the list and its `LevelRef` objects are reused by the next call, so copy what must survive. `LevelRef.quality` = families.
  - `double dvpRailPrice(int ds, ELevelKind kind, double z)`.
  - `bool dvpTriggered(int ds, LevelRef rl, int dir)` — DV-8.2 trigger; false on a degree-change bar (the engine logs `DVP skip degChange …` at Info).
  - `bool dvpAccepted(int ds, LevelRef rl, int dir, int N, bool countTrigger, double deltaAtr)` — true on the completing bar; throws for N outside 1..6.
  - `bool dvpBackInside(int ds, LevelRef rl, int dir)`, `int dvpRunBeyond(int ds, LevelRef rl, int dir, double deltaAtr)`.
  - `bool dvpTradeable(int ds)` — false when the engine is off, ds is not a DVP stream, or the stream is warming.
  - `double dvpZ(int ds, double price)`.
  - `void dvpFamiliesAt(int ds, double price, double tolAtr, out int families, out int nRanges)` — used only by the KD-09 gate (spec 08).
  - `rl` must be a `LevelRef` from the current `dvpRails(ds)` call; lattice (`DvpFib`) and `DvpConf` levels have no rail history, so acceptance is only on manifold and sigma rails.
- **`NextRail` (m-dvp §10) has no host wrapper on `_CustomSignal`.** `DvpRails.NextRail(double fromZ, int dir)` is internal to the engine. For the `NextRail` target cell the strategy walks `dvpRails(1)` itself: the rail with the smallest `dir × (price − fromPrice)` that is strictly beyond the event rail in the trade direction, among `DvpPoc`, `DvpVah`, `DvpVal`, `DvpHvn`, `DvpLvn`, `DvpSigma` (lattice levels are not targets). Adding a host wrapper would be an engine change and is not proposed here.
- **PRICEACTION** for the EX-05 trail: `PriceActionConfig.enabled = true` in `Create()`, layer-0 confirmed pivots (`PriceActionEngine`, `NewPivotLow` / `LastLow(0)`, `NewPivotHigh` / `LastHigh(0)`, `EPivotLabel.HL` / `EPivotLabel.LH`), as PS-01 does.
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes` (Prog §7.6). **M-INSTR** profile for the cost floor and margin rows.
- **Generic exit.** Embedded `_GenericExit` (`GxConfig`, `exitPlan`, `exitBar`) for the stop, trail, time stop and session exit. `_GenericExit` is not changed.
- Engines run only when used (Prog §3 rule 4). The PriceAction library is not changed.

## 4. Entry rules (long shown; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).
1. **Event rail.** `EventRail = VahVal` (primary): the `DvpVah` rail for longs. `EventRail = Poc`: the `DvpPoc` rail. Take the rail's `LevelRef` from `dvpRails(1)`.
2. **Engine gates.** Skip (Info) when `dvpSnapshot(1)` is null (no fit, warm-up or skipped roll window), when `dvpTradeable(1)` is false (`warming`), or on a roll-window day (`IsRollWindow`, G0-c).
3. **Filter.** `dvpSnapshot(1).sigmaAtr ≤ MaxSigmaAtr` (4). **No R² filter** (Cat. PS-25).
4. **Trigger (DV-8.2).** Bar t closes > rail_t + δ, δ = `DeltaAtr` × ATR (0.10); bar t−1 closed ≤ rail_{t−1}. Read through `dvpTriggered(1, rail, +1)`.
5. **Acceptance (Q1 DECIDED, Ettienne Hugo, 2026-10-23).** The trigger close plus **N = 2** further closes, each beyond **its own** rail (each re-read from that bar's t−1 fit), with no close back inside by more than δ: `dvpAccepted(1, rail, +1, AcceptN, true, 0.0)` and `!dvpBackInside(1, rail, +1)`. `AcceptN` ∈ {2, 3, 5} is the sweep axis. [GAP: the scan's entry-relevant persistence `m` is unpublished, loc 4414; N is the pre-registered substitute.]
6. **KD-09 gate (spec 08).** Evaluated only after acceptance, on the event rail. Default `Kd09Arm = Off`: the gate is journaled but never blocks, so PS-25's primary is unfiltered (hidden-trial item 4).
7. **Entry.** Buy-stop `PS25LE` 1 tick above the **high of the N-th acceptance bar** (the bar on which `dvpAccepted` is true), valid for `EntryValidBars` = 2 bars (Cat. PS-25). Re-sent on every closed Data1 bar while pending, with `proposeSize` on every pending bar (Prog §7.5).
8. **Not on:** a roll-window day, during `EventBlackout`, inside the `NoEntryMinutesBeforeFlat` window, or while a position is open (no reversal; an opposite setup is ignored and logged).
9. **One attempt per setup instance:** a trigger starts one setup; after its entry fills, expires or is cancelled, the same trigger is not re-armed (**PROPOSED**, Prog §7.7 default).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | `StopMode = CatalogueMax` (**PROPOSED primary**, §14 item 2): stop = **max**(lowest low of the acceptance bars − 1 tick, rail − `StopRailAtr` × ATR), `StopRailAtr` 0.5. The acceptance bars are the trigger bar through the N-th acceptance bar. "rail" = the event rail's price on the acceptance bar (the t−1 fit for that bar). Widened to `optionalCostFloor(1)` ticks. `StopMode = PortMin` keeps the existing port's `Min` reading as a registered comparison. | Cat. PS-25; m-dvp DV-7.3 (ATR = `Gate0Atr(20)`) |
| **Cost floor / no-cost row** | `optionalCostFloor(1)`, resolved once per run. A symbol with no row in `InstrumentConfig.costs` (`floor(Unknown src=no-cost)`) logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor (ES 14 ticks); any other unknown floor still goes through `requireCostFloor` (Error + throw). | Ettienne 2026-12-20; Prog §4 rev 1.15/1.16 |
| **Exit (primary cell)** | **EX-05 trail + 41-bar time stop**, whole position, no fixed target and no partial. EX-05 = stop at the last confirmed pivot low labelled `EPivotLabel.HL` after entry − 1 tick, one-way (Prog §7.3), passed to GX through `GxTrailLow` with `GxConfig.TrailMode = ETrailMode.BarExtreme` and `GxConfig.TrailStart = ETrailStart.Immediately` (the PS-01 `TrailEx05` wiring). Time stop `GxConfig.TimeStopBars = TimeStopBars` (41). | Cat. PS-25 primary cell, CONFIRMED, DECIDED (Ettienne Hugo, 2026-10-23); m-dvp §10.4, §14.1 |
| **Exit (sweep cells)** | `ExitMode = NextRail`: limit at the next rail above the event rail in residual order (§3), from the fit frozen at entry; the catalogue's partial 50% at the first rail with the remainder trailed by EX-05 applies to this cell only (**PROPOSED** reading, §14 item 3). `ExitMode = Sigma2Rail`: limit at the +2σ rail (`DvpSigma`, z = +2) frozen at entry. `ExitMode = TrailEx05` (primary): as above. | Cat. PS-25 sweep |
| **Break-even** | None in the catalogue rule. If a later registration adds one, it uses shared `_GenericExit` `EBreakEven.AtTrigger`, which fires on the closed bar's **close**; `_GenericExit` stays unchanged. | Standing rule |
| **Invalidation** | A close back below rail − δ (δ = 0.10 ATR) → `PS25LX` market next bar, reason `INVALIDATION` (`GxInvalidate = true`). Applies from the fill. | Cat. PS-25 |
| **Time stop / max hold** | 41 signal bars. Session flatten: see §7 (open, §14 item 4). | Cat. PS-25 |
| **Adds** | None. | Prog §7.7 |
| **Re-entry** | None on the same setup instance (§4 step 9). | Prog §7.7 |
| **Orders** | Entry buy-stop `PS25LE`; protective stop `PS25LS` re-sent every closed bar; target limit `PS25LT` only in the `NextRail` / `Sigma2Rail` cells; market exits `PS25LX`. Bar Magnifier off by default (Prog §4). | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4: MM force-close → stop → target → news → session flatten → invalidation → time stop. | Prog §7.4 |

### 5a. Short side, rule by rule
The short is the catalogue's mirror ("long; short mirrored"). Short defaults equal the long defaults (§8.2).
| Item | Short rule |
|---|---|
| Event rail | `VahVal`: the `DvpVal` rail. `Poc`: the `DvpPoc` rail. |
| Trigger | `dvpTriggered(1, rail, −1)`: bar t closes < rail_t − δ; bar t−1 closed ≥ rail_{t−1}. |
| Acceptance | `dvpAccepted(1, rail, −1, AcceptN, true, 0.0)` and `!dvpBackInside(1, rail, −1)`. |
| Entry | Sell-stop `PS25SE` 1 tick **below the low of the N-th acceptance bar**, valid 2 bars. |
| Initial stop | `CatalogueMax` mirrored: **min**(highest high of the acceptance bars + 1 tick, rail + `StopRailAtr` × ATR), widened upward by the cost floor. `PS25SS`. |
| Exit | EX-05: last confirmed pivot high labelled `EPivotLabel.LH` after entry + 1 tick, through `GxTrailHigh`; 41-bar time stop. `NextRail`: next rail below in residual order. `Sigma2Rail`: the −2σ rail. |
| Invalidation | A close back above rail + δ → `PS25SX`, `INVALIDATION`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1). Inputs `SizingMode` (`ESizingMode { ThreeCap, FixedContracts }`, default `ThreeCap`), `AllocationPct` (0 = class default: 0.5 futures), `RiskPct` (0.01, range (0, 1]), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set). Passed with `sizerNeeds(SizerInputs.Of(...))` at the top of `StartCalc`.
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` = min(qA allocation from the account, qR 1% risk at the stop including the point value, qV volume cap). qR is measured on the cost-floor-widened stop (D-10 decision D13). ADV20 comes from the separate 1-day series named by `AdvDataStream`; `ThreeCap` stops at StartCalc with a `SIZE Error` if it is unset, missing, not 1-day, or Data1.
- **Skipped entries** are logged at `Info` with the reason, the risk in dollars and the binding cap (`SIZE Info: … skipped … bind(<cap>) risk$/ct(<…>)`, Prog §7.8.1 item 3). Size is never forced to 1.
- **Portfolio Trader (M-PORT).** The entry arms through `portfolioArm` on every bar the stop is pending. `_PortfolioRiskManager` inputs: `TotalRiskCapPct` 0.1, `TieBreakSeed` 1 (same-bar tie-break), `AddPolicy` (default `Refuse`; PS-25 never adds), `ClusterCapPct`. Default sizing `MinOfProposed` = min(armed q, book size, book allocation), which may lower but never raise q (#226, Ettienne 2026-12-17).

## 7. Session, news, holiday and roll handling
- **ETH primary** (Cat. PS-25; m-dvp DV-7.6): entries are evaluated on all bars, not only RTH. Whether the shared 09:30–09:45 ET block and the 15:30 entry cut-off (Prog §7.6) apply to ETH bars is **open** (§14 item 4). The existing port trades only RTH (`!IsRth()`), which contradicts "ETH primary".
- **Session flatten.** The catalogue gives PS-25 a 41-bar time stop and does not say whether the position is flat by 15:55 ET. **Open** (§14 item 4). The existing port uses `ESessionExit.FlatBy`.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries; `NewsExitMinutes` (default 0 = off) as Prog §7.6.
- **Holidays.** Early closes from `_CmeHolidays`; the entry cut-off follows `NoEntryMinutesBeforeFlat` (default 25).
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollDates` from the profile (Prog §7.6). No entry on a roll-window day (`IsRollWindow`, G0-c mandatory). DVP roll truncation as §2. A stream whose skip share is > 30% is diagnostic-only (run-level verdict, m-dvp DV-7.4).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only; no input structs or classes. Header §17 describes each input's purpose, default, units, constraints and behaviour. `TraceLevel` stays the base input. Multi-value choices are typed C# enums nested in the class; defaults are set in the constructor.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | enum | Fixed | Direction filter |
| `EventRail` | enum `EPs25EventRail { VahVal, Poc }` | VahVal | — | enum | Sweep axis | Event rail (VAH long / VAL short, or POC) |
| `AcceptN` | int | 2 | further closes | {2, 3, 5} | Sweep axis | N further closes after the trigger (countTrigger = true) |
| `ExitMode` | enum `EPs25Exit { TrailEx05, NextRail, Sigma2Rail }` | TrailEx05 | — | enum | Sweep axis | Primary = EX-05 trail + 41-bar time stop |
| `StopMode` | enum `EPs25Stop { CatalogueMax, PortMin }` | CatalogueMax (**PROPOSED**) | — | enum | Fixed per registration | Catalogue "max" reading vs the port's `Min` |
| `DeltaAtr` | double | 0.10 | × ATR | fixed | Fixed (DV-1.4) | Trigger buffer δ |
| `StopRailAtr` | double | 0.5 | × ATR | fixed | Fixed (Cat. PS-25) | Rail-based stop distance |
| `MaxSigmaAtr` | double | 4 | σ/ATR | fixed | Fixed (Cat. PS-25) | `sigmaAtr` filter |
| `EntryValidBars` | int | 2 | bars | fixed | Fixed (Cat. PS-25) | Life of the entry stop |
| `TimeStopBars` | int | 41 | signal bars | fixed | Fixed (Cat. PS-25) | Time stop |
| `Kd09Arm` | enum `EKd09Arm` (spec 08) | Off | — | enum | Fixed (ablation) | KD-09 gate arm; Off = unfiltered primary |
| `SingleLotMode` | enum `ESingleLotMode` | ExitAtT1 | — | enum | Fixed | Only for the `NextRail` partial cell |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit (0 = off) |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |
| `ControlArm` | enum `EControlArm` | None | — | enum | Fixed | Controls (§10) |
| `AcceptancePolicy` | enum `EAcceptancePolicy` | CatalogueDefault | — | enum | Fixed | Offline evaluator setting |

```csharp
public enum EPs25EventRail { VahVal, Poc }                 // default VahVal
public enum EPs25Exit { TrailEx05, NextRail, Sigma2Rail }   // default TrailEx05
public enum EPs25Stop { CatalogueMax, PortMin }            // default CatalogueMax (PROPOSED)
```

Registered sweep = 3 × 2 × 3 = 18 cells (Cat. PS-25). **Primary cell CONFIRMED, DECIDED (Ettienne Hugo, 2026-10-23):** N = 2, event rail VAH/VAL, EX-05 trail + 41-bar time stop; frozen before any dev read; the other 17 cells are sensitivity cells. The separate σ2/node robustness block (6 cells: rail {σ2 (KD-06), node (KD-10)} × N {2, 3, 5} × EX-05 trail + 41-bar time stop) is journaled as trials, never the primary, and is not part of this build unless registered later.

### 8.2 Long / Short input pairs
Following the batch-1 rule (Prog §7.9 item 12), `DeltaAtr`, `StopRailAtr` and `TimeStopBars` may be split into `…Long` / `…Short` pairs with equal defaults. **PROPOSED** for Batch 2 (§14 item 6).

## 9. Logging
Prog §8, prefix `PS-25`. Per-line `File.AppendAllText` through the base trace (never `StreamWriter`).
- `PS-25 CFG …` at the first `CalcBar` (Prog §8), including `degMode`, `floorTicks`, `roll(Table)`.
- `PS-25 SETUP side() railKind() rail() z() deg() sigmaAtr() triggerTime()` on each trigger; `logSignal("PS25", …)` for every accepted setup, traded or skipped.
- `PS-25 ACCEPT side() N() acceptBar() high() low()` on acceptance; `PS-25 ARM side() entry() stop() widenedStop() target() qty() R$()`.
- `PS-25 SKIP <reason>: <detail>` at Info for every skipped entry, with reason, risk$ and cap/rule: `warming`, `p2`, `degChange`, `no-fit`, `roll-window`, `sigma-atr`, `back-inside`, `kd09-<arm>`, `expired`, `news`, `cutoff`, `size-0`.
- `PS-25 TRAIL …`, `PS-25 EXIT reason() px() R() mfe() mae()` plus the planned/actual risk fields (Prog §8).
- DVP engine lines (`DVP FIT`, `DVP RAIL`, `DVP RUN`) stay at Verbose as in the current port.

## 10. Test plan
- **Gates.** **PR-D9** (degree calibration): rev 6 replaced the frozen d\* with online self-calibration (`degMode = SelfCalibrate`, DECIDED 2026-11-01); the catalogue's "waits on PR-D9 freezes d\*" is superseded by that decision, but the PR-D9a dev-window report on the PROBE calib defaults (Q17) should be in hand before PS-25 is read. **G0-d:** PS-25 is not read until A2-33 returns |t| ≥ 2 for the event rail type (`DvpVah/DvpVal/DvpPoc`) (Cat. PS-25). G0-a on every result; G0-b canaries (incl. KD-02) stay ≤ PF 1.0; G0-c roll-window exclusion mandatory.
- **Windows.** W-M (Prog §5.2): development to 31 Dec 2022, validation 2023–2024, fixed holdout cut 2025-01-01. Chart start 2016-01-01 (Q21).
- **Test (Cat. PS-25).** (1) Population version of the book's open experiment: every first close beyond a VA/POC rail on ES, median MFE/MAE (40 bars) entering at the trigger close vs after N-bar acceptance; held vs accepted on a symmetric 41-bar clock (`verdict41v0`, journal-only). (2) Controls: K-RT random-time entries matched by direction and vol; K-FL/ShiftLevels (rails shifted ±0.5σ); flat-profile twin (F-COMP flat profile of the same 240 bars); degree-1 twin (`Fixed1`, report-only).
- **Off-MC tests.** Trigger + 2 further closes accepted on the 2nd further close; trigger + 1 not accepted; back-inside cancels; degree-change bar suppresses the trigger; stop per `StopMode`; 2-bar expiry; short mirror; no-cost-row Warning once.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC on a clean @ES 15-minute chart plus the daily series.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-25 kill: population accepted-entry median MFE/MAE < 3 (the book's own falsifier) **or** no lift over ShiftLevels **or** no lift over the flat-profile twin **or** net expectancy ≤ 0 under G0-a. `catalogue-default`. Per-side reporting and the losing-side rule (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS` in place (keep the file name and class so `_MT_07_HtfDetrendedRail` and `_KD_05_HTFDetrendedRail` still compile), or agree a rename with Coder (§14 item 1). Sandbox files are not in `PLStudies.csproj`; any new root `.CS` file would need a `Compile Include`.
- [ ] `DvpConfig.enabled = true`, `PriceActionConfig.enabled = true` in `Create()`; `sizerNeeds` first in `StartCalc`.
- [ ] Event rail selection, trigger, acceptance with `countTrigger = true`, `deltaAtr = 0`, `!BackInside`; `sigmaAtr` filter; `dvpTradeable`; roll window.
- [ ] Entry stop 1 tick beyond the N-th acceptance bar, valid 2 bars, re-sent every closed bar with `proposeSize`.
- [ ] Stop per `StopMode`, widened by `optionalCostFloor(1)`.
- [ ] EX-05 trail through `GxTrailLow` / `GxTrailHigh`, `TimeStopBars` 41; `NextRail` and `Sigma2Rail` cells; invalidation.
- [ ] Short side; KD-09 hook (spec 08) default Off.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Trigger: a close beyond the VAH (short: VAL) rail by 0.10 ATR after the prior close was at or inside it. Acceptance: the trigger close plus 2 further closes beyond their own rails, none back inside by more than δ. Entry: buy-stop 1 tick above the high of the 2nd further close, valid 2 bars. Stop: max(lowest acceptance low − 1 tick, rail − 0.5 ATR), cost-floored. Exit: EX-05 trail under confirmed HLs, 41-bar time stop, or a close back below rail − δ.

## 14. Open questions for Ettienne
1. **File name.** The task brief names `sandbox/_PS_25_DvpRailContinuation.Strategy.CS`, but `main` has `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, and MT-07 / KD-05 derive from its class. This spec keeps the existing file (rebuild in place). Rename, or keep?
2. **Stop "max".** Cat. PS-25 says stop = max(1 tick below the lowest low of the acceptance bars, rail − 0.5 ATR). For a long, the larger price is the tighter stop. The existing port uses `Min` (the farther stop). Confirm the `max` reading (`CatalogueMax`).
3. **Partial in the `NextRail` cell.** The rules text says partial 50% at the first rail, remainder trailed; the sweep lists target ∈ {next rail, +2σ rail, trail EX-05}. Is the partial only in the `NextRail` cell?
4. **Session.** ETH primary vs the port's RTH-only trading; do the 09:30–09:45 block and the 15:30 cut-off apply; is the position flat by 15:55 ET or held across sessions up to the 41-bar time stop?
5. **Rail for the stop.** Is "rail_t" the event rail at the trigger bar or at the acceptance bar? This spec uses the acceptance bar.
6. **Long/Short input pairs** for Batch 2 (batch-1 rule extended?).
7. **Attempt scope.** One attempt per setup instance (proposed) vs one per session (existing port).

## 15. Sources
Cat. PS-25 (§3.1), §3.16, §5.3, A2-33 (§3.0), §2.1–2.3; `specs/m-dvp-spec.md` rev 6.4 §1, §2, §7, §8, §10, §10.4, §14.1; `specs/strategies/00-programme-overview.md` rev 1.21 §3–§8; `specs/keller-b5-catalogue-additions.md` rev 3.1; code on `origin/main` @ `679d4a1`: `_DvpEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PortMM.Function.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`.
