# PS-25 (= KD-01) · Accept-beyond-rail continuation on detrended rails (DVP rail continuation) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. ATR multiples (`DeltaAtr`, `StopRailAtr`, `MaxSigmaAtr`) are multiples of ATR, not percentages.

**Rev 1.1 (draft), Saturday 26 Dec 2026 (CT).** Rev 1.1 answers Coder's read-only technical review of Draft PR #249 (`f96cf29`): the rebuild-in-place recommendation, blockers B1–B6, important gaps 1–16 and minor nits that concern PS-25. The main changes: every DVP, ATR, PriceAction, GX bar-minute and time-stop read goes through `ds = signalDs()` (B1); the derived-class hooks carry direction and MT-07 stays long-only in code (B2); the `SandboxCompile` string checks are updated in the same PR (B3); EX-05 follows the PS-02 `GxTrailLow` / `GxTrailHigh` wiring (B5); `NextRail` / `Sigma2Rail` targets must be strictly beyond the entry (B6); in-position invalidation, ATR source, roll-window timing, controls, GX config, sizing, skip logging and `[IOGMode(IOGMode.Disabled)]` are specified. §16 maps every finding to where it is resolved. **Rev 1.0 (draft), Saturday 26 Dec 2026 (CT).** First Batch 2 spec for PS-25, written for Coder's spec review. Checked against `origin/main` @ `679d4a1` (after PR #248 merged): `specs/m-dvp-spec.md` rev 6.4, `specs/trading-idea-catalogue.md` (PS-25 §3.1, §3.16, §5.3), `specs/strategies/00-programme-overview.md` rev 1.21, and the live code (`_DvpEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PortMM.Function.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`). Every class, method, property and enum named below was read on that commit. Rules the sources do not settle are marked **PROPOSED** or **[GAP]** and listed in §14. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A close beyond a trend-relative value rail that *stays* beyond it means the trend has re-rated and the manifold is out of date; responsive traders who faded the rail are offside, and continuation runs to the next rail (Cat. PS-25, "Why it might work"). Keller B5 8.3 rule 5: "every rail a destination, every acceptance the entry" (a **hypothesis**, not census).
- **Source.** Keller B5 Ch 5.1 (loc 2684–2726), 5.4 #20/#21 (loc 3264), 5.2 #17 (loc 2753), 8.1 (loc 6058–6125), 8.3 rule 5 (loc 6186–6213); continuity with Keller B4 §8.4 / PS-01, PS-02, DV-02 (Cat. PS-25).
- **Evidence.** **C (+) family, FX/crypto, exhibit-level**; **setup untested**; **E for the geometry**. Accepted-rail exhibits: MFE/MAE 6.3/0.45 ATR FX, 6.2/0.3 crypto (loc 2684); #20/#21 ratios 19.6/24.0 FX, 47.0/undefined crypto (loc 6058). The book's own caveat: MAE is measured *after* acceptance was visible, and the population comparison of first-close vs after-acceptance entry was **not done**. **FX/crypto only · no true delta · ES prior 0** (Cat. PS-25, §3.16 evidence rule).
- **Question this host answers:** on ES, does entering after N-bar acceptance beyond a detrended VA rail beat entering at the first close beyond it, and beat shifted rails and a flat-profile twin (Cat. PS-25 Test · Kill)?
- **Holm.** PS-25 (KD-01's primary core only) is a member of the Holm family {PS-01, PS-02, DV-02, A2-31, PS-25}, **m = 5, family-wise α = 0.05**, fixed before any dev read; m stays 5 even if the A2-31/PS-25 tie-break drops one (Cat. PS-25, §3.16; m-dvp DV-1.9). The A2-31 vs PS-25 tie-break (> 70% trade overlap) uses dev data only, net expectancy after A2-40/A2-59, and is the only declared P&L choice.

## 2. Instruments and timeframes
- **Markets.** ES (MES for live sizing) (Cat. PS-25). NQ and other roots only as later replications; ES and NQ count as correlated replication (Prog §6 item 8).
- **Signal stream.** M-DVP streams 15m (Data1), 60m and 240m (Cat. PS-25). The primary reads the **15m Data1** stream. 240m is diagnostic only (m-dvp DV-7.5, Q4 DECIDED 2026-10-23). The 60m stream is MT-07's layer, not PS-25's primary.
- **Signal stream `ds` (rev 1.1, B1).** In code the signal stream is `int ds = signalDs();`: 1 (Data1) for PS-25, overridden to 2 (the 15-minute Data2) by `_MT_07_HtfDetrendedRail`, which KD-05 inherits. MT-07's chart is Data1 = 1-minute, Data2 = 15-minute, Data3 = 60-minute, and MT-07 sets `DvpConfig.streams = new[] { 2, 3 }` (`sandbox/_MT_07_HtfDetrendedRail.Strategy.CS:189`), so on that chart stream 1 is not a DVP stream: `dvpTradeable(1)` is false (`_DvpEngine.Function.CS:2100`) and `dvpSnapshot(1)` / `dvpRails(1)` return null / empty. **Every** DVP call (`dvpSnapshot`, `dvpRails`, `dvpRailPrice`, `dvpTriggered`, `dvpAccepted`, `dvpTradeable`, `dvpFamiliesAt`), the ATR (`dvpSnapshot(ds).atr`), `PriceActionConfig.dataStream`, the GX `ExitMarket.BarMinutes` and the time stop are therefore routed through `ds`, never hard-coded to 1. The rebuild keeps `if (ds > 1 && !newSignalBar(ds)) return;` (`_PS_25:236`), so the rule runs once per new closed signal bar: `DvpHtf.EndAgo` switches between 1 and 0 on the HTF bar close (`_DvpEngine.Function.CS:2873`), and reading on every Data1 bar would mix closed and forming HTF states.
- **Data.** 1m-built bars, unadjusted `@ES`; a fit window may not cross a roll (Cat. PS-25; m-dvp DV-1.7, DV-7.1: a window with a roll bar inside is truncated to start on the newest roll bar and fitted once `RollMinBars` = 60 post-roll bars have accrued, otherwise skipped). **ETH primary** (all bars); RTH-only is the sensitivity arm (m-dvp DV-7.6). RTH share of fit-window volume is journaled and results are split {< 50%, ≥ 50%}, report-only.
- **Chart start.** 2016-01-01 for dev and holdout evaluation runs, because the online degree path depends on the first bar the engine is fed (m-dvp Q21 DECIDED 2026-11-01; DV-3.10.8, DV-3.10.9). A holdout chart must start on the same first bar as the dev chart.
- **Layout for `ThreeCap`.** Data1 = @ES 15-minute, plus a separate **1-day** series named by `AdvDataStream` (§6).

## Current code on `main` (checked on `origin/main` @ `679d4a1`)
The file on `main` is `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS` (class `_PS_25_AcceptBeyondRail`, base `_VolumeProfileFuturesBase`). It is the 2026-11-15 sandbox port with later shared fixes (#159 sizer, T-C3 floor migration, the 2026-12-20 no-cost-row rule), **not** a full-spec build of this spec. `sandbox/_MT_07_HtfDetrendedRail.Strategy.CS` derives from `_PS_25_AcceptBeyondRail`, and `sandbox/_KD_05_HTFDetrendedRail.Strategy.CS` derives from `_MT_07_HtfDetrendedRail`, so any rebuild must keep those two derived files compiling.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Event rail | VAH/VAL (primary cell), POC as sweep axis | `dvpRailPrice(ds, ELevelKind.DvpVah, 0)` only; long only |
| Trigger / acceptance | `dvpAccepted(ds, rail, dir, N, true, 0)`, each bar against its own rail; `dvpTriggered` for the SETUP log only; no `!dvpBackInside` (rev 1.1) | `m_hold` counts consecutive closes > VAH + 0.10 × `averageTrueRange(…, 14)` against the **current** VAH; no trigger test, no per-bar rail, no `BackInside` |
| Entry | buy-stop 1 tick above the high of the N-th acceptance bar, valid 2 bars | buy-stop `Math.Max(h0, h1) + tickSize()`, re-sent by `sandboxBook()` |
| Stop | max(lowest low of the acceptance bars − 1 tick, rail − 0.5 ATR) — reading **PROPOSED**, §14 item 2 | `Math.Min(Math.Min(l0, l1), vah − 0.5 × atr)` (the farther of the two) |
| Exit | primary: EX-05 trail + 41-bar time stop | fixed +2σ target (`ETargetMode.SingleTarget`), `TimeStopBars` 41, no trail |
| Filters | `sigmaAtr` ≤ 4 from `dvpSnapshot`; `dvpTradeable`; roll window | ATR(14) only; `rollSkip()`; `!IsRth()` blocks non-RTH bars (catalogue: ETH primary) |
| Side | long and short | long only |
| Inputs | §8 | `Gate`, `ExitMode`, `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream`, `NoEntryMinutesBeforeFlat` |
| Cost floor | `optionalCostFloor(1)` | `widen()` calls `optionalCostFloor(1)` (2026-12-20 rule) |
| Sizing | #159 ThreeCap | `sizerNeeds(...)` in `StartCalc`, `proposeSize` through `sized()` |
| Derived classes | MT-07 / KD-05 keep compiling and keep their behaviour | `_MT_07_HtfDetrendedRail : _PS_25_AcceptBeyondRail` overrides `signalDs()` (returns 2), `htfStep()`, `htfAccepted()` (60m close > 60m VAH for ≥ 2 HTF bars, long-only) and `targetBlock(double)` (upward only, `dvpHtfNextRailDistAtr(HtfDs, 1)`); `_KD_05_HTFDetrendedRail : _MT_07_HtfDetrendedRail` overrides only `CalcBar` (missing Data2 / Data3 check) |
| Inputs used by derived classes | Keep compiling | `Gate` (`EEntryGate`) and `ExitMode` (`EGxPreset`, applied by `honorExit()` → `GxConfig.ApplyPreset(ExitMode)`) are public `[Input]`s of the base class |
| Related no-order layer | Unchanged | `sandbox/_KD_01_AcceptBeyondRail.Strategy.CS` (KD-01 = PS-25's entry as a non-trading layer, header "Non-trading signal: Same entry as PS-25. This file does not send a second order.", "Size: none"); it does not derive from PS-25 |

### Rebuild in place (rev 1.1, Coder's recommendation, adopted)
- **Keep the file and class name** `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS` / `_PS_25_AcceptBeyondRail` and rebuild it in place. Renaming to `_PS_25_DvpRailContinuation` gains nothing and breaks `SandboxCompile` (the `_PS_25_` prefix keying at `tests/SandboxCompile/Program.cs:266–270`, MT-07's header string check at `:571`, `SizerInheritors2` at `:539`, `SizerBatch2` at `:484`), `results/sandbox/slot-results.csv` and `specs/sandbox-coding-plan.md`.
- **Preserve the virtual hooks** `signalDs()`, `htfStep()`, `htfAccepted(...)` and `targetBlock(...)`, adding direction where needed (§3a). `htfStep();` and `protected virtual int signalDs() { return 1; }` stay verbatim.
- **MT-07 gets minimal updates** in the same PR (long-only kept in code, or mirrored VAL; pinned exit mode; §3a). **KD-05 is left untouched** (it inherits MT-07 and overrides none of the hooks).
- **`SandboxCompile` checks are updated in the same PR** (§12).
- **MT-07 and KD-05 need native re-validation** on EttienneMiniPC after the rebuild, because their entries, stops and targets come from the rebuilt base class.

## 3. Engines
- **M-DVP** (`_DvpEngine`, created by the host only when `DvpConfig.enabled` is true; `protected DvpConfig DvpConfig` on `_CustomSignal`). Set `DvpConfig.enabled = true` in `Create()`. Engine settings are protected `DvpConfig` fields, never `[Input]`s (m-dvp DV-0.2). Defaults stay as in m-dvp §2: `winLen` 240, `degMode` `EDvpDegMode.SelfCalibrate`, `useFib` true, `confTol` 0.30.
- **Host API used (verified on `679d4a1`, all `protected` on `_CustomSignal`):**
  - `DvpSnapshot dvpSnapshot(int ds)` — the as-of t−1 fit for bar t, or null (engine off, warm-up, or a skipped roll window). Fields used: `sigmaAtr`, `atr`, `warming`, `degChanged`. `dvpSnapshot` returns only valid snapshots (`_DvpEngine.Function.CS:2155–2160`: `x != null && x.valid ? x : null`), so a host never sees `crossesRoll` set; a skipped roll window shows up as a null snapshot. **ATR source (rev 1.1, gap 2):** every ATR in this spec (δ, the rail stop, KD-09 tolerances) is `dvpSnapshot(ds).atr` (the engine's ATR(t−1) of stream `ds`). `Gate0Atr` is a class (`_Gate0.Function.CS:245`), not a host method. Note that the engine's δ test uses each history bar's own ATR `a[k]` (`DvpAccept.Beyond`, `_DvpEngine.Function.CS:2532–2535`), i.e. the ATR of the fit that ended before bar k.
  - `IReadOnlyList<LevelRef> dvpRails(int ds)` — current rails (`DvpPoc`, `DvpVah`, `DvpVal`, `DvpHvn`, `DvpLvn`, `DvpSigma`, `DvpFib`); the list and its `LevelRef` objects are reused by the next call, so copy what must survive. `dvpRails` rebuilds the lattice and confluence on every call (`_CustomSignal.Strategy.CS:540–555`), so call it **once per closed signal bar** and copy the needed prices, kinds and tags into host fields (rev 1.1, gap 12). `LevelRef.quality` = families.
  - `double dvpRailPrice(int ds, ELevelKind kind, double z)`.
  - `bool dvpTriggered(int ds, LevelRef rl, int dir)` — DV-8.2 trigger; false on a degree-change bar; the base wrapper `dvpTriggered` (not the engine) then logs `DVP skip degChange …` at Info (`_CustomSignal.Strategy.CS:639–640`). `dvpTriggered` is used only for the SETUP log: `dvpAccepted` already checks the trigger at k = N (`_DvpEngine.Function.CS:2593`).
  - `bool dvpAccepted(int ds, LevelRef rl, int dir, int N, bool countTrigger, double deltaAtr)` — true on the completing bar; throws for N outside 1..6.
  - `bool dvpBackInside(int ds, LevelRef rl, int dir)`, `int dvpRunBeyond(int ds, LevelRef rl, int dir, double deltaAtr)`. `dvpBackInside` is **not** used on the acceptance bar (rev 1.1, gap 1): `DvpAccept.Accepted` with `deltaAtr = 0` already requires every counted close strictly beyond its own rail (`Beyond`: `dir × (c[k] − p[k]) > 0`), so no counted close can be back inside. `dvpBackInside` is not used for in-position invalidation either (§5).
  - `bool dvpTradeable(int ds)` — false when the engine is off, ds is not a DVP stream, or the stream is warming.
  - `double dvpZ(int ds, double price)`.
  - `void dvpFamiliesAt(int ds, double price, double tolAtr, out int families, out int nRanges)` — used only by the KD-09 gate (spec 08).
  - `rl` must be a `LevelRef` from the current `dvpRails(ds)` call; lattice (`DvpFib`) and `DvpConf` levels have no rail history, so acceptance is only on manifold and sigma rails.
- **`NextRail` (m-dvp §10) has no host wrapper on `_CustomSignal`.** `NextRail` is `public int NextRail(double fromZ, int dir)` on the public class `DvpRails` (`_DvpEngine.Function.CS:993`); it is simply not exposed by a `_CustomSignal` wrapper, and `dvpHtfNextRailDistAtr` (`_CustomSignal.Strategy.CS:715`) works for `ds >= 2` only. For the `NextRail` target cell the strategy walks `dvpRails(ds)` itself (once per closed signal bar, values copied): the rail with the smallest `dir × (price − fromPrice)` that is strictly beyond the event rail in the trade direction, among `DvpPoc`, `DvpVah`, `DvpVal`, `DvpHvn`, `DvpLvn`, `DvpSigma` (lattice levels are not targets). Adding a host wrapper would be an engine change and is not proposed here.
- **PRICEACTION** for the EX-05 trail: `PriceActionConfig.enabled = true` and `PriceActionConfig.dataStream = ds` (default 1, `_PriceActionEngine.Function.CS:52`; set after `ds` is known, or in `StartCalc`) so MT-07's pivots come from its 15-minute stream, layer-0 confirmed pivots (`PriceActionEngine`, `NewPivotLow` / `LastLow(0)`, `NewPivotHigh` / `LastHigh(0)`, `EPivotLabel.HL` / `EPivotLabel.LH`), as PS-01 does.
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes` (Prog §7.6). **M-INSTR** profile for the cost floor and margin rows.
- **Generic exit.** Embedded `_GenericExit` (`GxConfig`, `exitPlan`, `exitBar`) for the stop, trail, time stop and session exit. `_GenericExit` is not changed.
- **IOG (rev 1.1, gap 16).** The class keeps `[IOGMode(IOGMode.Disabled)]` (`SandboxCompile` checks `IOGMode.Disabled`, `tests/SandboxCompile/Program.cs:61`); `UpdateOnEveryTick` is for indicators only. Orders are sent on closed bars only.
- Engines run only when used (Prog §3 rule 4). The PriceAction library is not changed.

### 3a. Derived classes MT-07 and KD-05 (rev 1.1, B1, B2, gap 8)
- **Hooks.** The base keeps `protected virtual int signalDs() { return 1; }`, `protected virtual void htfStep() { }`, and adds direction to the other two hooks:
  - `protected virtual bool htfAccepted(int dir) { return true; }` — MT-07 overrides it and returns its long-only 60m acceptance (`m_htf >= 2`) for `dir > 0`, and `false` for `dir < 0` unless MT-07 is later given a mirrored VAL rule.
  - `protected virtual string targetBlock(int dir, double target) { return null; }` — MT-07 overrides it; for `dir > 0` it keeps today's upward test (`dvpHtfNextRailDistAtr(HtfDs, 1)`, target must lie at or below the 60m next rail); for `dir < 0` it returns a skip reason while MT-07 is long-only.
  - The old signatures `htfAccepted()` and `targetBlock(double)` are replaced, and MT-07's overrides are updated to the new signatures in the same PR. `SandboxCompile` pins MT-07's `targetBlock(double target)` override (`tests/SandboxCompile/Program.cs:417`), so that check is updated too (§12).
- **MT-07 stays long-only in code, not by an input default.** The rebuilt base trades `Side = Both` by default, and a saved chart input would override a constructor default. MT-07 therefore forces long-only through a virtual, e.g. `protected virtual bool allowShort() { return true; }` overridden `false` in MT-07 (or MT-07 ignores short setups in its overrides). Shorts on MT-07 are skipped with `side-off`.
- **MT-07 exit mode.** The base's default `ExitMode = TrailEx05` has no target, so `targetBlock` would never run for MT-07. MT-07 pins the `Sigma2Rail` exit in code (a virtual such as `protected virtual EPs25Exit exitMode() { return ExitMode; }` overridden to return `EPs25Exit.Sigma2Rail`, or an equivalent forced setting), so its +2σ target and the 60m next-rail test keep working as today. A constructor default alone is not reliable because saved chart inputs override it.
- **Base inputs.** Changing `ExitMode` from `EGxPreset` to `EPs25Exit` and removing `Gate` changes the public inputs MT-07 and KD-05 inherit. The same PR checks that MT-07 / KD-05 still compile, that no saved MT-07 / KD-05 chart input depends on the old names, and that `honorExit()` is replaced by the `EPs25Exit` mapping. `private bool hostGate(bool buy)` and `private bool entryCutoff()` (with `noteSkip("entry window (flat-by)")`) stay in the base: `SandboxCompile` requires ≥ 89 `hostGate` hosts and ≥ 76 `entryCutoff` hosts (`tests/SandboxCompile/Program.cs:1309`; 90 and 77 on `main`). Without `Gate`, `hostGate` is the flat-by cut-off only, as in PS-02.
- **KD-05** is not edited. It needs native re-validation with MT-07 after the rebuild.

## 4. Entry rules (long shown; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`), and when `ds > 1` only on a new closed signal bar (`if (ds > 1 && !newSignalBar(ds)) return;`). Every DVP read below uses `ds = signalDs()`.
1. **Event rail.** `EventRail = VahVal` (primary): the `DvpVah` rail for longs. `EventRail = Poc`: the `DvpPoc` rail. Take the rail's `LevelRef` from `dvpRails(ds)` (called once per closed signal bar; copy the rail).
2. **Engine gates.** Skip (Info) when `dvpSnapshot(ds)` is null (no fit, warm-up or skipped roll window), when `dvpTradeable(ds)` is false (`warming`; for `ds > 1` also before P2, logged as `p2`), or on a roll-window day (`IsRollWindow(tradingDayKey(Bars.Time[0]))`, G0-c; §7).
3. **Filter.** `dvpSnapshot(ds).sigmaAtr ≤ MaxSigmaAtr` (4). **No R² filter** (Cat. PS-25).
4. **Trigger (DV-8.2).** Bar t closes > rail_t + δ, δ = `DeltaAtr` × ATR (0.10); bar t−1 closed ≤ rail_{t−1}. Read through `dvpTriggered(ds, rail, +1)` (SETUP logging only; `dvpAccepted` re-checks the trigger).
5. **Acceptance (Q1 DECIDED, Ettienne Hugo, 2026-10-23).** The trigger close plus **N = 2** further closes, each beyond **its own** rail (each re-read from that bar's t−1 fit), with no close back inside by more than δ: `dvpAccepted(ds, rail, +1, AcceptN, true, 0.0)`. No separate `!dvpBackInside` test: with `deltaAtr = 0`, `Accepted` already requires every counted close strictly beyond its own rail (rev 1.1, gap 1). `AcceptN` is validated in `StartCalc`: it must be in 1..6 (`dvpAccepted` throws outside 1..6), and ≥ 2 when `ds > 1` (`dvpHtfAccepted` needs N ≥ 2); an invalid value logs Error and the run takes no trades. `AcceptN` ∈ {2, 3, 5} is the sweep axis. [GAP: the scan's entry-relevant persistence `m` is unpublished, loc 4414; N is the pre-registered substitute.]
6. **KD-09 gate (spec 08).** Evaluated only after acceptance, on the event rail. Default `Kd09Arm = Off`: the gate is journaled but never blocks, so PS-25's primary is unfiltered (hidden-trial item 4).
7. **Entry.** Buy-stop `PS25LE` 1 tick above the **high of the N-th acceptance bar** (the bar on which `dvpAccepted` is true), valid for `EntryValidBars` = 2 bars (Cat. PS-25). Re-sent on every closed bar while pending, with `proposeSize` on every pending bar (Prog §7.5). `exitPlan` is called in the **same `CalcBar`** as each entry `Send`, on the arming bar and on every re-send bar (rev 1.1, gap 10). Each `Send` sits directly behind `if (hostGate(true))` (short: `if (hostGate(false))`), as `SandboxCompile` requires (`tests/SandboxCompile/Program.cs:207–230`).
8. **Not on:** a roll-window day, during `EventBlackout`, inside the `NoEntryMinutesBeforeFlat` window, or while a position is open (no reversal; an opposite setup is ignored and logged).
9. **One attempt per setup instance:** a trigger starts one setup; after its entry fills, expires or is cancelled, the same trigger is not re-armed (**PROPOSED**, Prog §7.7 default). The rebuild drops `RestingEntry` / `sandboxBook()` and its once-per-trading-day reset (`_PS_25:169, 187, 317–335`). It is replaced by a setup record keyed by the trigger (side, event-rail kind, trigger bar time on stream `ds`): the record is marked spent when its entry fills, expires after `EntryValidBars`, or is cancelled, and a later acceptance that belongs to the same trigger (same trigger bar time) is not armed again. A new trigger on a later bar starts a new setup. The record is not reset by a new trading day.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | `StopMode = CatalogueMax` (**PROPOSED primary**, §14 item 2): stop = **max**(lowest low of the acceptance bars − 1 tick, rail − `StopRailAtr` × ATR), `StopRailAtr` 0.5. The acceptance bars are the trigger bar through the N-th acceptance bar. "rail" = the event rail's price on the acceptance bar (the t−1 fit for that bar). Widened to `optionalCostFloor(1)` ticks. `StopMode = PortMin` keeps the existing port's `Min` reading as a registered comparison. | Cat. PS-25; m-dvp DV-7.3 (ATR = `dvpSnapshot(ds).atr`, the engine's ATR(t−1)) |
| **Cost floor / no-cost row** | `optionalCostFloor(1)`, resolved once per run. A symbol with no row in `InstrumentConfig.costs` (`floor(Unknown src=no-cost)`) logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor (ES 14 ticks); any other unknown floor still goes through `requireCostFloor` (Error + throw). | Ettienne 2026-12-20; Prog §4 rev 1.15/1.16 |
| **Exit (primary cell)** | **EX-05 trail + 41-bar time stop**, whole position, no fixed target and no partial. EX-05 = stop at the last confirmed pivot low labelled `EPivotLabel.HL` after entry − 1 tick, one-way (Prog §7.3), passed to GX through `GxTrailLow` with `GxConfig.TrailMode = ETrailMode.BarExtreme` and `GxConfig.TrailStart = ETrailStart.Immediately`. **Wiring follows PS-02, not PS-01 (rev 1.1, B5):** `GxTrailLow = NaN` tells `_CustomSignal` to use the bar low (`_CustomSignal.Strategy.CS:7538–7542, :8209`), and `_GenericExit` `BarExtreme` already subtracts 1 tick (`_GenericExit.Strategy.CS:1329–1330`). So on the fill set `GxTrailLow = double.NegativeInfinity` and `GxTrailHigh = double.PositiveInfinity` (no trail move until a pivot exists; PS-02 `:1077, :1194`), and on a newly confirmed HL whose extreme is after entry set `GxTrailLow = pivot.price` (the raw pivot price, **no** `− 1 tick`; PS-02 `:1238`). PS-01 resets `GxTrailLow = double.NaN` (`sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:1325`), which would trail every bar's low; do not copy that. Time stop `GxConfig.TimeStopBars = TimeStopBars` (41). | Cat. PS-25 primary cell, CONFIRMED, DECIDED (Ettienne Hugo, 2026-10-23); m-dvp §10.4, §14.1 |
| **Exit (sweep cells)** | `ExitMode = NextRail`: limit at the next rail above the event rail in residual order (§3), from the fit frozen at entry. **The target must be strictly beyond the entry (rev 1.1, B6):** the first candidate rail must satisfy `target > entry` (short: `target < entry`) and be at least 1 tick beyond it; otherwise the setup is skipped with `no-target`. This matches the existing port's `if (!(up2 > entry))` (`_PS_25:205`). `Math.Abs(target − entry)` alone is not enough, because a rail on the wrong side of the entry would become a target behind the trade. The same rule applies to `Sigma2Rail`. The catalogue's partial 50% at the first rail with the remainder trailed by EX-05 applies to this cell only (**PROPOSED** reading, §14 item 3). `ExitMode = Sigma2Rail`: limit at the +2σ rail (`DvpSigma`, z = +2) frozen at entry. `ExitMode = TrailEx05` (primary): as above. | Cat. PS-25 sweep |
| **Break-even** | None in the catalogue rule. If a later registration adds one, it uses shared `_GenericExit` `EBreakEven.AtTrigger`, which fires on the closed bar's **close**; `_GenericExit` stays unchanged. | Standing rule |
| **Invalidation** | A close back below rail − δ (δ = 0.10 ATR) → `PS25LX` market next bar, reason `INVALIDATION` (`GxInvalidate = true`). Applies from the fill. **Computed by the host each closed signal bar while in position (rev 1.1, gap 1):** `rail` = `dvpRailPrice(ds, kind, 0)` for the event-rail kind of the trade, δ = `DeltaAtr` × `dvpSnapshot(ds).atr`; long invalid when `close < rail − δ`. If the rail is `NaN` or `dvpSnapshot(ds)` is null while in position (no fit, warm-up, skipped roll window), the invalidation check is skipped on that bar and the position is held under its stop, trail and time stop. | Cat. PS-25 |
| **Time stop / max hold** | 41 signal bars. The existing clock is kept (rev 1.1, B1): `GxConfig.TimeStopBars = ds == 1 ? TimeStopBars : 0; m_timeStop = ds == 1 ? 0 : TimeStopBars × sigMin;` with `sigMin = ds == 1 ? 1 : barMinutes(ds)` and `GxConfig.TimeStopMinutes = m_timeStop`, so for `ds > 1` on a 1-minute Data1 the stop is 41 × signal-bar minutes (615 min for MT-07 / KD-05). Session flatten: see §7 (open, §14 item 4). | Cat. PS-25 |
| **Adds** | None. | Prog §7.7 |
| **Re-entry** | None on the same setup instance (§4 step 9). | Prog §7.7 |
| **GX configuration (rev 1.1, gap 9)** | `ExitMarket mkt`: `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes` = the signal stream's bar minutes (`ds == 1` ? Data1 minutes : `barMinutes(ds)`), replacing the hard-coded `mkt.BarMinutes = 1` (`_PS_25:289`). Primary cell `TrailEx05`: `GxConfig.TargetMode = ETargetMode.None`, `GxConfig.T1Value = 0`, `GxConfig.FinalTargetValue = 0`, `TrailMode = BarExtreme`, `TrailStart = Immediately` (as PS-01 `:1206–1211`). `NextRail` cell with the partial: `TargetMode = ETargetMode.ScaleOutThenRunner`, `T1ScalePct = 0.5`, `T1Value` = distance from entry to the first rail, `FinalTargetValue = 0`, `TrailStart = ETrailStart.AfterT1`; when `q == 1` the `SingleLotMode` rule applies (`ExitAtT1`: the lot exits at T1; `RunnerOnly`: no T1, trail from entry, `TrailStart = Immediately`), as PS-02 `:1100`. `Sigma2Rail` (and `NextRail` without a partial): `TargetMode = SingleTarget`, `FinalTargetValue` = distance to the target. The GX T1 order names are `PS25LT1` (long) and `PS25ST1` (short), created from `GxOrderPrefix = "PS25"`. | Cat. PS-25; Prog §7.2a |
| **Orders** | Entry buy-stop `PS25LE`; protective stop `PS25LS` re-sent every closed bar; target limit `PS25LT` only in the `NextRail` / `Sigma2Rail` cells; market exits `PS25LX`. Bar Magnifier off by default (Prog §4). | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4: MM force-close → stop → target → news → session flatten → invalidation → time stop. | Prog §7.4 |

### 5a. Short side, rule by rule
The short is the catalogue's mirror ("long; short mirrored"). Short defaults equal the long defaults (§8.2).
| Item | Short rule |
|---|---|
| Event rail | `VahVal`: the `DvpVal` rail. `Poc`: the `DvpPoc` rail. |
| Trigger | `dvpTriggered(ds, rail, −1)`: bar t closes < rail_t − δ; bar t−1 closed ≥ rail_{t−1}. |
| Acceptance | `dvpAccepted(ds, rail, −1, AcceptN, true, 0.0)` (no separate `!dvpBackInside`; see §4 step 5). |
| Entry | Sell-stop `PS25SE` 1 tick **below the low of the N-th acceptance bar**, valid 2 bars. |
| Initial stop | `CatalogueMax` mirrored: **min**(highest high of the acceptance bars + 1 tick, rail + `StopRailAtr` × ATR), widened upward by the cost floor. `PS25SS`. |
| Exit | EX-05: last confirmed pivot high labelled `EPivotLabel.LH` after entry + 1 tick, through `GxTrailHigh`; 41-bar time stop. PS-02 wiring: on the fill `GxTrailHigh = double.PositiveInfinity` (and `GxTrailLow = double.NegativeInfinity`); on a newly confirmed LH after entry `GxTrailHigh = pivot.price` (raw price, GX adds the tick). `NextRail`: next rail below in residual order, strictly below the entry, else skip `no-target`. `Sigma2Rail`: the −2σ rail, strictly below the entry, else skip `no-target`. T1 order `PS25ST1`. MT-07 / KD-05 never take shorts (§3a). |
| Invalidation | A close back above rail + δ → `PS25SX`, `INVALIDATION`; host-computed each closed signal bar from `dvpRailPrice(ds, kind, 0)` and `dvpSnapshot(ds).atr`; skipped (hold) on a bar where the rail is `NaN`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1). Inputs `SizingMode` (`ESizingMode { ThreeCap, FixedContracts }`, default `ThreeCap`), `AllocationPct` (0 = class default: 0.5 futures), `RiskPct` (0.01, range (0, 1]), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set). Passed with `sizerNeeds(SizerInputs.Of(...))` at the top of `StartCalc`.
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` = min(qA allocation from the account, qR 1% risk at the stop including the point value, qV volume cap). qR is measured on the cost-floor-widened stop (D-10 decision D13). ADV20 comes from the separate 1-day series named by `AdvDataStream`; `ThreeCap` stops at StartCalc with a `SIZE Error` if it is unset, missing, not 1-day, or Data1.
- **Skipped entries** are logged at `Info` with the reason, the risk in dollars and the binding cap (`SIZE Info: … skipped … bind(<cap>) risk$/ct(<…>)`, Prog §7.8.1 item 3). Size is never forced to 1.
- **Stop passed to the sizer (rev 1.1, gap 10).** Call the 4-argument form `proposeSize(side, entry, structuralStop, widenedStop)` with the cost-floor-widened stop, so qR uses the stop actually sent. **Do not call `portfolioArm` separately:** in Portfolio Trader `proposeSize` already arms the M-PORT publish (`_CustomSignal.Strategy.CS:6510–6516, :6543`), and a second arm would double-arm.
- **Portfolio Trader (M-PORT).** The entry arms through `proposeSize` on every bar the stop is pending. `_PortfolioRiskManager` inputs: `TotalRiskCapPct` 0.1, `TieBreakSeed` 1 (same-bar tie-break), `AddPolicy` (default `Refuse`; PS-25 never adds), `ClusterCapPct`. Default sizing `MinOfProposed` = min(armed q, book size, book allocation), which may lower but never raise q (#226, Ettienne 2026-12-17).

## 7. Session, news, holiday and roll handling
- **ETH primary** (Cat. PS-25; m-dvp DV-7.6): entries are evaluated on all bars, not only RTH. Whether the shared 09:30–09:45 ET block and the 15:30 entry cut-off (Prog §7.6) apply to ETH bars is **open** (§14 item 4). The existing port trades only RTH (`!IsRth()`), which contradicts "ETH primary".
- **Session flatten.** The catalogue gives PS-25 a 41-bar time stop and does not say whether the position is flat by 15:55 ET. **Open** (§14 item 4). The existing port uses `ESessionExit.FlatBy`.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries; `NewsExitMinutes` (default 0 = off) as Prog §7.6.
- **Holidays.** Early closes from `_CmeHolidays`; the entry cut-off follows `NoEntryMinutesBeforeFlat` (default 25).
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollDates` from the profile (Prog §7.6). No entry on a roll-window day, tested as `IsRollWindow(tradingDayKey(Bars.Time[0]))` (G0-c mandatory; rev 1.1, gap 3). `_RollWindow` learns a day only when it observes it (`_LevelRef.Function.CS:66–75, :81`; `_CustomSignal.Strategy.CS:3672–3677`), so live the check excludes the roll day and the trading day after it, **not** the day before the roll (the pre-roll day is known only in hindsight). `rollSkip()` (`_CustomSignal.Strategy.CS:6202`, roll day only, used by the existing port) is **not** used; the window test replaces it. DVP roll truncation as §2. A stream whose skip share is > 30% is diagnostic-only (run-level verdict, m-dvp DV-7.4).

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
| `ControlArm` | enum `EControlArm { None, RandomTime, ShiftLevels, FlatProfile, Fixed1 }` (nested in the class) | None | — | enum | Fixed | Controls (§10). `ShiftLevels` and `FlatProfile` are offline-only |
| `AcceptancePolicy` | enum `EAcceptancePolicy` | CatalogueDefault | — | enum | Fixed | Offline evaluator setting |

```csharp
public enum EPs25EventRail { VahVal, Poc }                 // default VahVal
public enum EPs25Exit { TrailEx05, NextRail, Sigma2Rail }   // default TrailEx05
public enum EPs25Stop { CatalogueMax, PortMin }            // default CatalogueMax (PROPOSED)
```

Registered sweep = 3 × 2 × 3 = 18 cells (Cat. PS-25). **Primary cell CONFIRMED, DECIDED (Ettienne Hugo, 2026-10-23):** N = 2, event rail VAH/VAL, EX-05 trail + 41-bar time stop; frozen before any dev read; the other 17 cells are sensitivity cells. The separate σ2/node robustness block (6 cells: rail {σ2 (KD-06), node (KD-10)} × N {2, 3, 5} × EX-05 trail + 41-bar time stop) is journaled as trials, never the primary, and is not part of this build unless registered later.

### 8.2 Long / Short input pairs
The batch-1 rule already leans this way: Overview rev 1.8 item 4 (Ettienne 2026-11-11, "Get their own values.") and Prog §7.9 item 12 say every numeric input that shapes an entry, stop or target is a Long/Short pair. So this is a **confirmation**, not a new proposal (rev 1.1, gap 15): `DeltaAtr`, `StopRailAtr` and `TimeStopBars` become `…Long` / `…Short` pairs with equal defaults (§14 item 6).

## 9. Logging
Prog §8, prefix `PS-25`. Per-line `File.AppendAllText` through the base trace (never `StreamWriter`).
- `PS-25 CFG …` at the first `CalcBar` (Prog §8), including `degMode`, `floorTicks`, `roll(Table)`.
- `PS-25 SETUP side() railKind() rail() z() deg() sigmaAtr() triggerTime()` on each trigger; `logSignal("PS25", …)` for every accepted setup, traded or skipped.
- `PS-25 ACCEPT side() N() acceptBar() high() low()` on acceptance; `PS-25 ARM side() entry() stop() widenedStop() target() qty() R$()`.
- Skipped entries are logged with `logSkip(reason, detail)` (`_CustomSignal.Strategy.CS:6140`; Info, rate-limited to one line per reason per trading day, counted in the daily and run skip summaries) with fixed reason keys (rev 1.1, gap 11): `warming`, `p2`, `degChange`, `no-fit`, `roll-window`, `sigma-atr`, `no-target`, `kd09-<arm>`, `side-off`, `expired`, `news`, `cutoff`, `size-0`, `opposite-open`. The detail carries the values, including risk$ and the cap/rule when they exist. Engine skips (`warming`, `p2`, `no-fit`, `roll-window`) happen before a stop and size exist, so their detail has no risk$; `p2` applies only when `ds > 1`. `back-inside` is dropped as an entry skip (§4 step 5).
- `PS-25 TRAIL …`, `PS-25 EXIT reason() px() R() mfe() mae()` plus the planned/actual risk fields (Prog §8).
- DVP engine lines (`DVP FIT`, `DVP RAIL`, `DVP RUN`) stay at Verbose as in the current port.

## 10. Test plan
- **Gates.** **PR-D9** (degree calibration): rev 6 replaced the frozen d\* with online self-calibration (`degMode = SelfCalibrate`, DECIDED 2026-11-01); the catalogue's "waits on PR-D9 freezes d\*" is superseded by that decision, but the PR-D9a dev-window report on the PROBE calib defaults (Q17) should be in hand before PS-25 is read. **G0-d:** PS-25 is not read until A2-33 returns |t| ≥ 2 for the event rail type (`DvpVah/DvpVal/DvpPoc`) (Cat. PS-25). G0-a on every result; G0-b canaries (incl. KD-02) stay ≤ PF 1.0; G0-c roll-window exclusion mandatory.
- **Windows.** W-M (Prog §5.2): development to 31 Dec 2022, validation 2023–2024, fixed holdout cut 2025-01-01. Chart start 2016-01-01 (Q21).
- **Test (Cat. PS-25).** (1) Population version of the book's open experiment: every first close beyond a VA/POC rail on ES, median MFE/MAE (40 bars) entering at the trigger close vs after N-bar acceptance; held vs accepted on a symmetric 41-bar clock (`verdict41v0`, journal-only). (2) Controls: K-RT random-time entries matched by direction and vol; K-FL/ShiftLevels (rails shifted ±0.5σ); flat-profile twin (F-COMP flat profile of the same 240 bars); degree-1 twin (`EDvpDegMode.Fixed1`, report-only). **Rev 1.1 (gap 4):** the base `EControlMode.ShiftLevels` shifts a level by `ControlShiftTicks` ticks (`_CustomSignal.Strategy.CS:5880, :6012`), not by ±0.5σ, and `DvpConfig` has no flat-profile mode, so `ControlArm = ShiftLevels` and `ControlArm = FlatProfile` are **offline-only** controls evaluated outside MultiCharts (or need later engine work, not proposed here). `RandomTime` and `Fixed1` can run in the strategy.
- **Off-MC tests** (`tests/Ps25Tests`, §12). Trigger + 2 further closes accepted on the 2nd further close; trigger + 1 not accepted; a close back inside during acceptance prevents `dvpAccepted` (no separate `BackInside` test); in-position invalidation, including a `NaN` rail holding the position; degree-change bar suppresses the trigger; stop per `StopMode`; 2-bar expiry; short mirror; no-cost-row Warning once.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC on a clean @ES 15-minute chart plus the daily series.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-25 kill: population accepted-entry median MFE/MAE < 3 (the book's own falsifier) **or** no lift over ShiftLevels **or** no lift over the flat-profile twin **or** net expectancy ≤ 0 under G0-a. `catalogue-default`. Per-side reporting and the losing-side rule (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS` in place; keep the file name and class so `_MT_07_HtfDetrendedRail` and `_KD_05_HTFDetrendedRail` still compile (rev 1.1 decision, §14 item 1). Keep `[IOGMode(IOGMode.Disabled)]`.
- [ ] Route every DVP call, `dvpSnapshot(ds).atr`, `PriceActionConfig.dataStream`, `mkt.BarMinutes` and the time stop through `int ds = signalDs()`; keep `if (ds > 1 && !newSignalBar(ds)) return;`, `htfStep();` and `protected virtual int signalDs() { return 1; }` verbatim; keep `GxConfig.TimeStopBars = ds == 1 ? … : 0; m_timeStop = ds == 1 ? 0 : … × sigMin;`.
- [ ] Hooks with direction: `htfAccepted(int dir)`, `targetBlock(int dir, double)`; MT-07 updated to the new signatures, kept long-only by a virtual (not an input default), and pinned to `Sigma2Rail` in code; KD-05 untouched.
- [ ] Update `tests/SandboxCompile/Program.cs` in the same PR: the PS-25 string checks at `:413–416` and `:423` (e.g. `dvpRailPrice(ds, ELevelKind.DvpVah, 0)`, `double atr = ds == 1 ? averageTrueRange(Bars, 14) : sigAtr(ds, 14);`, `GxConfig.FinalTargetValue = has ? Math.Abs(target - entry) : 0;`, `arm(true, entry, stop, up2, "PS25LE", 0)`, `GxConfig.TimeStopBars = ds == 1 ? 41 : 0; m_timeStop = ds == 1 ? 0 : 41 * sigMin;`, the plan-line text) and the MT-07 `targetBlock(double target)` check at `:417` if the signature changes; add a dedicated PS-25 block like the PS-02 / OF-01 checks at `:1347–1355`, including the nested-`ESide` `side-off` check. Keep `htfStep();` (`:410`) and `protected virtual int signalDs() { return 1; }` (`:412`) so the MT-07 / KD-05 checks pass.
- [ ] `internal static class` rules (KD-09 gate `_Kd09Gate`, spec 08) placed outside `#if !PS25_OFFMC`, with the strategy class inside `#if !PS25_OFFMC` (as PS-02); new `tests/Ps25Tests` with a `gen.sh` that copies the sandbox file into `Generated/` (as `tests/Ps02Tests/gen.sh`), because `RepoLint` forbids a `<Compile Include>` that points into `sandbox/` (`tests/RepoLintTests/Program.cs:305`).
- [ ] Keep `private bool hostGate(bool buy)` and `private bool entryCutoff()` with `noteSkip("entry window (flat-by)")`; validate `AcceptN` in `StartCalc` (1..6; ≥ 2 when `ds > 1`).
- [ ] After the rebuild, update the stale records `results/sandbox/slot-results.csv:11, :13` (PS-25 `_Test10`, KD-05 `_Test12`) and `specs/sandbox-coding-plan.md:549`; native re-validation of MT-07 and KD-05.
- [ ] Slot copies: header §22 says a slot copy renames the public class; also rename the internal rules class(es) (`_Kd09Gate`, any `_Ps25Rules`) in slot copies if they are compiled together. Sandbox files are not in `PLStudies.csproj`; any new root `.CS` file would need a `Compile Include`.
- [ ] `DvpConfig.enabled = true`, `PriceActionConfig.enabled = true` in `Create()`; `sizerNeeds` first in `StartCalc`.
- [ ] Event rail selection, trigger, acceptance with `countTrigger = true`, `deltaAtr = 0` (no `!BackInside` on the acceptance bar); `sigmaAtr` filter; `dvpTradeable`; roll window `IsRollWindow(tradingDayKey(Bars.Time[0]))`; `dvpRails(ds)` once per closed signal bar.
- [ ] Entry stop 1 tick beyond the N-th acceptance bar, valid 2 bars, re-sent every closed bar with the 4-argument `proposeSize` and `exitPlan` in the same `CalcBar`; no separate `portfolioArm`; one attempt per setup record.
- [ ] Stop per `StopMode`, widened by `optionalCostFloor(1)`.
- [ ] EX-05 trail through `GxTrailLow` / `GxTrailHigh` with the PS-02 wiring (±Infinity on the fill, raw pivot price); GX config per cell (§5); `NextRail` and `Sigma2Rail` targets strictly beyond the entry, else `no-target`; host-computed invalidation.
- [ ] Short side; KD-09 hook (spec 08) default Off.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Trigger: a close beyond the VAH (short: VAL) rail by 0.10 ATR after the prior close was at or inside it. Acceptance: the trigger close plus 2 further closes beyond their own rails, none back inside by more than δ. Entry: buy-stop 1 tick above the high of the 2nd further close, valid 2 bars. Stop: max(lowest acceptance low − 1 tick, rail − 0.5 ATR), cost-floored. Exit: EX-05 trail under confirmed HLs, 41-bar time stop, or a close back below rail − δ.

## 14. Open questions for Ettienne
1. **File name.** The task brief names `sandbox/_PS_25_DvpRailContinuation.Strategy.CS`, but `main` has `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, and MT-07 / KD-05 derive from its class. **Rev 1.1 adopts Coder's recommendation: rebuild in place and keep the file and class name** (renaming breaks `SandboxCompile`, `slot-results.csv` and `sandbox-coding-plan.md`). Ettienne can still overrule.
2. **Stop "max".** Cat. PS-25 says stop = max(1 tick below the lowest low of the acceptance bars, rail − 0.5 ATR). For a long, the larger price is the tighter stop. The existing port uses `Min` (the farther stop). Confirm the `max` reading (`CatalogueMax`).
3. **Partial in the `NextRail` cell.** The rules text says partial 50% at the first rail, remainder trailed; the sweep lists target ∈ {next rail, +2σ rail, trail EX-05}. Is the partial only in the `NextRail` cell?
4. **Session.** ETH primary vs the port's RTH-only trading; do the 09:30–09:45 block and the 15:30 cut-off apply; is the position flat by 15:55 ET or held across sessions up to the 41-bar time stop?
5. **Rail for the stop.** Is "rail_t" the event rail at the trigger bar or at the acceptance bar? This spec uses the acceptance bar (rev 1.1 default: acceptance-bar rail).
6. **Long/Short input pairs** for Batch 2: confirmation of the existing batch-1 rule (Overview rev 1.8 item 4, Prog §7.9 item 12), not a new proposal (§8.2).
7. **Attempt scope.** One attempt per setup instance (proposed) vs one per session (existing port).

## 15. Sources
Cat. PS-25 (§3.1), §3.16, §5.3, A2-33 (§3.0), §2.1–2.3; `specs/m-dvp-spec.md` rev 6.4 §1, §2, §7, §8, §10, §10.4, §14.1; `specs/strategies/00-programme-overview.md` rev 1.21 §3–§8; `specs/keller-b5-catalogue-additions.md` rev 3.1; code on `origin/main` @ `679d4a1`: `_DvpEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PortMM.Function.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `sandbox/_MT_07_HtfDetrendedRail.Strategy.CS`, `sandbox/_KD_05_HTFDetrendedRail.Strategy.CS`, `sandbox/_KD_01_AcceptBeyondRail.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Coder review of PR #249 (rev 1.1) — where each finding is resolved
| Finding | Where resolved |
|---|---|
| Rebuild in place | "Rebuild in place" under Current code; §12; §14 item 1 |
| B1 `ds = signalDs()` | §2 signal stream `ds`; §3a; §4; §5 time stop; §12 |
| B2 shorts vs MT-07 hooks | §3a; §5a |
| B3 `SandboxCompile` strings | §12 |
| B4 `_Kd09Gate` internal + off-MC tests | §12; spec 08 §3, §12 |
| B5 EX-05 wiring (PS-02) | §5 exit row; §5a |
| B6 target strictly beyond entry | §5 sweep cells; §5a; §9 `no-target` |
| 1 `!dvpBackInside` redundant; invalidation | §3 API list; §4 step 5; §5 invalidation; §5a |
| 2 ATR source | §3 snapshot bullet; §5 stop |
| 3 roll-window timing | §4 step 2; §7 |
| 4 controls | §8.1 `ControlArm`; §10 |
| 8 base inputs, `hostGate` counts, `AcceptN` | §3a; §4 step 5; §12 |
| 9 GX config | §5 GX configuration row |
| 10 entry re-send and sizing | §4 steps 7, 9; §6 |
| 11 skip logging | §9 |
| 12 pooled `LevelRef`s | §3 `dvpRails` bullet |
| 13 stale records | §12 |
| 14 KD-01 / KD-09 diagnostic | Current code table; spec 08 §3 |
| 15 Long/Short pairs | §8.2; §14 item 6 |
| 16 IOG | §3 IOG bullet; §12 |
| Nits: `NextRail` public; `DVP skip degChange` logger; `crossesRoll`; `dvpTriggered` only for SETUP; slot-copy rename | §3; §12 |
