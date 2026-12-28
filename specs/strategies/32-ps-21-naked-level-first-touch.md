# PS-21 · Naked POC / naked VAH–VAL first touch, with a confirming trigger — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `DeltaAtrLong` / `DeltaAtrShort` (0.10) are ATR5 multiples and `TargetRLong` / `TargetRShort` (1.0) are R multiples, not percentages.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 10 spec for PS-21 (build-order row 32 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after VW-06), written for Coder's technical review and Ettienne's §14 decisions. The Batch 10 scope (SW-05, VW-06, PS-21, rows 30–32) follows Ettienne's "Yes" of 2026-12-27 to drafting the Batch 10 strategy specs; it is not yet confirmed as a scope. Checked against `origin/main` @ `734dac8` (after PR #269 merged the locked Batch 9 Rev 1.2 specs and PR #270 merged the TS-06 rebuild): `specs/trading-idea-catalogue.md` (PS-21; §2.1 units, δ), `specs/strategies/00-programme-overview.md` rev 1.49, `specs/strategies/28-ps-16-lvn-slow-approach-bounce.md` (market entry after a 5-minute rejection, ATR5 loop), `specs/strategies/29-ps-03-confirmed-failed-break-rotation.md` (`profileCrossesRoll` for Own profiles), `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-21 port review), and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_21_NakedLevelReaction.Strategy.CS`, `sandbox/_PS_16_LVNSlowApproach.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–9 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; closed-bar HTF ATR loops returning `NaN` in warm-up, with the halt / missing-bar guard; the intra-bar order day reset → `exitBar()` → `!IsExist(2)` guard → new-bar detection → setup; multi-bar state reset at the day change; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; `profileCrossesRoll(e)` for roll exclusion of Own profiles; the event calendar enabled in `Create()` with `newsWindow()`; once-per-run `ensureFloor()`; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). PS-21 enters at market, so no HTF pivot stop entry and no `trigger-passed` guard apply. Rules the sources did not settle are marked **PROPOSED** and listed in §14. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** Keller says nPOCs are ranked *targets* only. This entry tests whether *reaction* at the first touch (not the fill) has value when combined with a trigger (Cat. PS-21, "Why it might work").
- **Source.** Keller B1 card 3.4 (nPOCs as ranked targets only); Dale OF #5 (unfinished business); base `IsNakedVah/Val` (Cat. PS-21).
- **Evidence.** **B (0).** K4 nPOC filled 85.9%, but in ES at the same rate as distance-matched controls (EV LABS); Perfiltrade magnets = controls. Lit: Indep (null) (Cat. PS-21).
- **Catalogue role.** Kept as a *control* for EX-02 (Cat. PS-21 "Kill").
- **Question this host answers:** does a first touch ± δ of the nearest naked POC / VAH / VAL ≤ 20 sessions old, confirmed by a 5-minute rejection close, beat distance-matched fake levels? **Kill:** expected; kept as a control for EX-02.
- **Frequency (est.):** 6–12 per month (Cat. PS-21). **Fails when:** null as reported (Cat. PS-21).

## 2. Instruments and timeframes
- **Markets.** ES/NQ, GC, CL; 5m (Cat. PS-21). ES first; NQ, GC and CL as replication. MiniPC dxFeed has no 2024 1-minute `@CL` or `@GC` history (0 bars, checked 2026-12-06).
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 5-minute**, dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The port header (`:149`) requires the MultiCharts Volume Profile ON (session profiles) because it reads `RecentCompletedProfiles(1, …)` (`:256`). The rebuild reads completed **Own RTH** profiles (`OwnCompletedProfiles`), so MC's Volume Profile is not needed (**PROPOSED**, §14 item 1). The port sets `HtfStreams = new[] { 2 }` (`:213`), which throws at startup when Data2 is missing; the rebuild omits it and keeps `if (!IsExist(2)) { logMissingData("Data2"); return; }` after `exitBar()` (the port checks it before `exitBar()`, `:228`, and has no `exitBar()`).
- **Signal stream.** Touches are detected on Data1 bars; the rejection is the first closed Data2 5-minute bar at or after the touch. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time.
- **RTH bars (Batch 6 B1 lesson).** Touch detection uses Data1 bars with ET close strictly after 09:30 and at or before the RTH value end, never `IsRth()`.
- **Data.** 1m · W-M; naked levels ≤ 20 sessions, multi-day levels reset at rolls (Cat. PS-21 "Data").

## Current code on `main` (checked on `origin/main` @ `734dac8`)
`sandbox/_PS_21_NakedLevelReaction.Strategy.CS` (class `_PS_21_NakedLevelReaction`, base `_VolumeProfileFuturesBase`, 316 lines) is a worked-example port with later shared fixes (Coder 2026-11-22 flat-by entry cut-off and `NoEntryMinutesBeforeFlat`; the #159 sizer). It is **not** a full-spec build and does **not** use GX: it sends its own stop, limit and market exits (`:200–205`, `:237–245`). Educator review status: **minor gaps** ("Close naked-POC first-touch port; 4-tick stop buffer is an example assumption", `batch-02.md`). No file derives from it or names the class outside its own file and the `tests/SandboxCompile/Program.cs` batch lists. No slot result for it was found in `results/sandbox/slot-results.csv`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Levels | Naked POC (or VAH / VAL) of the last `MaxAgeSessions` (20; sweep {5, 20}) completed Own RTH profiles, skipping `isPartial` and `profileCrossesRoll(e)` (§14 items 1, 7) | `RecentCompletedProfiles(1, Cfg.maxAgeSessions, barNo − 1)` (MC session profiles, `:256`); skips `e.crossesRoll \|\| e.startBar <= m_lastRollBar` (`:258`) |
| Naked test | `IsLevelNaked(e, level, barNo − 1)` for POC, VAH and VAL, as of the previous bar (§3) | `e.IsNakedPoc(barNo − 1)`, `IsNakedVah`, `IsNakedVal` (`:260–261`) |
| Nearest | Nearest naked level to the previous Data1 close, side from the approach | same (`:262–268`) |
| Touch | First touch within δ = max(2 ticks, 0.10 × ATR5) (§14 item 3) | ± `touchTicks` 1 (`:271`) |
| Rejection | First closed 5m bar at or after the touch closes back on the approach side (strict) | same (`:282`) |
| Entry | Market next bar `PS21LE` / `PS21SE` through GX | market next bar, own exits (`:303`) |
| Stop | Level ∓ `StopBufferTicks` (1) × tick, widened to the cost floor (§14 item 4) | level ∓ 4 ticks, floored (`:290–292`) |
| Target | `TargetR` × R (1.0) from the planned entry | 1R (`:300`) |
| Window | Touches on bars with ET close in [09:45, entry cut-off] (§14 item 5) | 09:30–15:30 ET (`:167`, `:252`) |
| Level use | A touched level is used up for good, confirmed or not (§14 item 6) | same (`:273`, `:279`) |
| Session flatten | 15:55 ET (GX `FlatBy`) | own `flatAt` exits (`:240`, `:308–314`) |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"PS"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (§14 item 9)
- Keep the file and class name `sandbox/_PS_21_NakedLevelReaction.Strategy.CS` / `_PS_21_NakedLevelReaction` and rebuild it in place. No derived class depends on it.
- Replace the `Ps21Config` class with native `[Input]`s; move exits to embedded GX (`createGxOrders`, `exitPlan`, `exitBar()`); drop the host exit orders `m_lx`, `m_sx`, `m_lxStp`, `m_sxStp`, `m_lxLmt`, `m_sxLmt` and `HtfStreams = { 2 }`. The port already uses `entryOpen()`.

## 3. Engines
- **F-NPOC / F-PROF (Own RTH profiles).** `List<VpExtra> OwnCompletedProfiles(int count)` (`_VolumeProfileBase.Strategy.CS:984–989`) returns completed Own profiles, newest first; with `OwnProfileWindow = Rth` they are RTH sessions. `DevelopingSource` and `OwnProfileWindow` are `[Input]`s, so `Create()` sets `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` and `StartCalc` re-applies both **before** `base.StartCalc()`. Skip profiles with `isPartial` (`_VolumeProfileBase.Strategy.CS:145`).
- **Naked test.** `IsLevelNaked(VpExtra e, double level, int asOfBar)` (`_VolumeProfileBase.Strategy.CS:1175–1193`) is public and scans the stream's bars after `e.endBar` for a range overlap within `NakedPocTickTolerance` (default 1 tick, `:505`); it requires only a completed profile (`isCompleted`, `:1094–1099`), so it works on Own profiles. `IsNakedPoc` needs `nakedTracked`, which Own profiles never set (`buildOwnExtra`, `:944`), so the POC uses `IsLevelNaked(e, e.poc, asOfBar)`. `IsNakedVah` / `IsNakedVal` (`:1194–1195`) call `IsLevelNaked`. `asOfBar = Bars.FullSymbolData.Current − 1` (1-based Status Bar #, not `Bars.CurrentBar`).
- **Roll check (engine quirk).** Own completed profiles never assign `crossesRoll` (only `Composite()` and `NakedPocs()` stamp it, `_VolumeProfileBase.Strategy.CS:1302`, `:1658`), so the rebuild calls the protected `profileCrossesRoll(e)` (`_VolumeProfileFuturesBase.Strategy.CS:619–626`) directly, which is true when a roll or late-splice bar falls after the profile's first bar and at or before the calc bar. Skip such profiles (`e.crossesRoll || profileCrossesRoll(e)`).
- **ATR5 (closed bars).** PS-19's closed-bar `atr5()` loop over `HtfClosedBar(2, k)` / `(2, k + 1)` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:558–572`), simple mean of 14 closed 5-minute true ranges, `NaN` in warm-up; a true range whose bars are not exactly 5 minutes apart uses high − low (halt / missing-bar guard).
- **M-MTF.** `HtfClosedBar(2, 0, …)` (`_CustomSignal.Strategy.CS:4037`); new 5-minute bar detected by a change of `t`.
- **M-EVENT**: calendar enabled in `Create()` as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`; `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`; `minutesToNews()`, `ensureFloor()`, `barMinutes(int ds)` copied from `sandbox/_PS_19_PoorHighRun.Strategy.CS:783,767,798`.
- **M-DAILY.** Not used; Data3 serves `ThreeCap`. **M-INSTR** for the cost floor. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. `TrackNakedPoc` is not required by the rebuild.

## 4. Entry rules (long shown, level approached from above; the short side is in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order.** (0) Day reset (step 1). (1) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (2) Unfilled market-entry check (`exitDisarm()` when `GxArmed` while flat, as `sandbox/_PS_19_PoorHighRun.Strategy.CS:513–514`). (3) `if (!IsExist(2)) { logMissingData("Data2"); return; }`. (4) Detect a new closed 5-minute Data2 bar. (5) Pending-touch rejection check, then touch detection.

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), clear any pending touch. Used levels persist across days (first touch ever) but are dropped when their profile is excluded by the roll check.
2. **Window.** Touches are detected only on Data1 bars with ET close time **at or after 09:45** (`TouchStartHHMM`) and before the entry cut-off (`entryOpen()` true) (§14 item 5).
3. **Nearest naked level.** While no touch is pending and flat: collect candidate levels from the newest `MaxAgeSessions` completed non-partial Own RTH profiles not excluded by the roll check (§3), naked as of the previous bar: `LevelSet = Poc` → `e.poc` when `IsLevelNaked(e, e.poc, barNo − 1)`; `LevelSet = ValueEdges` → `e.vah` / `e.val` when `IsNakedVah` / `IsNakedVal` (`barNo − 1`). Skip used levels. Side: `Bars.Close[1] > lv` → long (support); `Bars.Close[1] < lv` → short (resistance); equal → skip that level. Choose the candidate nearest to `Bars.Close[1]`.
4. **Touch.** Long: `Bars.Low[0] <= lv + δ`, δ = max(`DeltaMinTicksLong` × tick, `DeltaAtrLong` × ATR5) = max(2 ticks, 0.10 × ATR5) (Cat. §2.1). If ATR5 is `NaN`, skip `warmup` (the level is not used up). Mark the level used at the touch, record `touchTime = Bars.Time[0]`.
5. **Rejection.** On the first closed 5-minute Data2 bar whose time is ≥ `touchTime` (including the 5-minute bar that the touch bar closes), long: rejection when `c5 > lv` (strict). Otherwise the touch is discarded (`no-rejection`, Info) and the level stays used. A rejection after the entry cut-off is discarded (`entry-cutoff`).
6. **Entry.** Planned entry = `Bars.Close[0]` on the rejection bar. Compute stop and target (§5), check gates (step 7), the sizer (q ≥ 1) and `stop-beyond-entry`, then `exitPlan` and send market `PS21LE` (`m_le`) through `(entryOpen() ? m_le : null)?.Send(m_q)`.
7. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), when `entryOpen()` is false, or when `Side` blocks the side (`side-off`).
8. **Attempts.** No daily cap: each level trades at most once (its first touch); several levels may trade on one day, one position at a time (**PROPOSED**, §14 item 6).
9. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = `lv − StopBufferTicksLong × tick` (1), widened to `m_floorTicks` ticks from the planned entry when shorter. `PS21LS`. If not at least 1 tick below the planned entry, skip `stop-beyond-entry`. **PROPOSED** (§14 item 4). | Cat. PS-21 "level + floor" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()`. A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Limit `PS21LT` at planned entry + `TargetRLong` × R, R = planned entry − widened stop. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = TargetRLong × R`. | Cat. PS-21 "1 R" |
| **Break-even** | None. `GxConfig.BreakEven = EBreakEven.Off`. | Cat. PS-21 |
| **Time stop** | None beyond the session flatten. `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`. | Cat. PS-21 |
| **Session flatten** | 15:55 ET (GX `FlatBy`, `GxConfig.FlatByHHMM = -1`, early-close aware). | Prog §7.6 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "PS21"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. `exitPlan` on the signal bar with planned entry = `Bars.Close[0]`. | Prog §7.1 |
| **Orders** | Entry: market `PS21LE` (`m_le`) / `PS21SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557–7572`): `PS21LS` / `PS21SS`, `PS21LT1` / `PS21ST1` (unused), `PS21LT` / `PS21ST`, `PS21LX` / `PS21SX`, `PS21LF` / `PS21SF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (level approached from below)
| Item | Short rule |
|---|---|
| Side | `Bars.Close[1] < lv` → short (resistance). |
| Touch | `Bars.High[0] >= lv − δ`, δ from `DeltaMinTicksShort` / `DeltaAtrShort`. |
| Rejection | First closed 5m bar at or after the touch with `c5 < lv`. |
| Entry | Market `PS21SE` (`m_se`). |
| Stop | `lv + StopBufferTicksShort × tick`, cost-floored. `PS21SS`. |
| Target | Planned entry − `TargetRShort` × R. `PS21ST`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; research chart `AdvDataStream = 3`). `sizerNeeds(SizerInputs.Of(...))` first in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50.
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-21 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Touches from 09:45 ET (Prog §7.6a block kept) until the entry cut-off.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`_CustomSignal.Strategy.CS:7939`), entries through `(entryOpen() ? m_x : null)?.Send(`.
- **Flatten.** 15:55 ET; early closes from `_CmeHolidays`.
- **News.** Tier-1 `EventBlackout` −2/+10 min; `NewsExitMinutes` (default 0 = off) through `newsWindow()`.
- **Holidays.** A no-RTH day completes no Own RTH profile; existing naked levels remain.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day; profiles excluded by `profileCrossesRoll(e)` give no level (multi-day levels reset at rolls).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `LevelSet` | enum `EPs21LevelSet { Poc, ValueEdges }` | Poc | — | Poc, ValueEdges | Sweep axis (Cat. PS-21) | Naked POC, or naked VAH / VAL |
| `MaxAgeSessions` | int | 20 | sessions | 1–60; sweep {5, 20} | Sweep axis (Cat. PS-21) | Oldest profile whose levels count |
| `TouchStartHHMM` | int | 0945 | ET HHMM | 0930–1530; invalid HHMM throws `ArgumentException` | Fixed | First ET close time for touch detection |
| `DeltaAtrLong` / `DeltaAtrShort` | double | 0.10 | × ATR5 | ≥ 0 | Fixed (Cat. §2.1) | Touch δ, ATR part |
| `DeltaMinTicksLong` / `DeltaMinTicksShort` | int | 2 | ticks | ≥ 0 | Fixed (Cat. §2.1) | Touch δ, minimum |
| `StopBufferTicksLong` / `StopBufferTicksShort` | int | 1 | ticks | ≥ 0 | Fixed | Stop beyond the level |
| `TargetRLong` / `TargetRShort` | double | 1.0 | × R | > 0 | Fixed (Cat. PS-21) | Target distance |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }              // default Both
public enum EPs21LevelSet { Poc, ValueEdges }                // default Poc
```

Registered sweep = `MaxAgeSessions` ∈ {5, 20} × `LevelSet` ∈ {Poc, ValueEdges} → 4 cells (Cat. PS-21), per side.

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults. `Side`, `LevelSet`, `MaxAgeSessions`, `TouchStartHHMM` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `PS-21`. Per-line `File.AppendAllText` through the base trace.
- `PS-21 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `LevelSet`, `MaxAgeSessions`, `Side`.
- `PS-21 TOUCH time() level() side() age() delta() atr5()` at each touch; `PS-21 SIGNAL side() time() entry() stop() target()` and `journalArm` / `logSignal("PS-21", …)` for every entry, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `no-level`, `no-rejection`, `stop-beyond-entry`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `unfilled`, `entry-cutoff`.
- `PS-21 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** ET `HH:mm`, invariant.
- Journal-level lines guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-21).** **K-FL with distance matching is mandatory.** Kill: expected; kept as a control for EX-02.
- **Off-MC tests** (new `tests/Ps21Tests`): pure `internal static class _Ps21Rules` outside `#if !PS21_OFFMC`. Cases: age limit 5 / 20; `isPartial` skipped; `profileCrossesRoll` exclusion; naked as of previous bar; nearest level and tie; approach side; δ = max(2 ticks, 0.10 × ATR5) boundary; touch at exactly lv + δ; level used up by a failed rejection; rejection close equal to the level not a rejection; touch bar closing the 5m bar; 09:45 boundary; stop buffer and floor; 1R target; unfilled entry disarm; short mirror.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 5-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-21 kill (expected null; control for EX-02). `catalogue-default`. Per-side reporting.

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_21_NakedLevelReaction.Strategy.CS` in place; keep `[IOGMode(IOGMode.Disabled)]`; replace `Ps21Config` with `[Input]`s; move to GX; drop host exit orders and `HtfStreams = { 2 }`. Never add the file to `PLStudies.csproj`.
- [ ] `DevelopingSource = Own`, `OwnProfileWindow = Rth` in `Create()` and re-applied before `base.StartCalc()`; `OwnCompletedProfiles`; `IsLevelNaked`; `profileCrossesRoll(e)`; ATR5 closed-bar loop; `IsExist(2)` guard after `exitBar()`; once-per-run `ensureFloor()`; event calendar; `newsWindow()`.
- [ ] Window, nearest level, touch, rejection, market entry, stop, 1R target, short mirror (§4, §5, §5a).
- [ ] Explicit GX fields; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()`; `GxConfig.FlatByHHMM = -1`.
- [ ] `Side`; Long/Short pairs; `PortfolioFamily` = `"PS"`; roll gate.
- [ ] Sizer-batch requirements kept; keep `entryOpen()` exactly as `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`.
- [ ] `SandboxCompile` counts on `main` @ `734dac8`: `:203` 79, `:233` 86, `:256` 33, `:381` `cutHosts` / `cutOwn` 73 / 42, `:445` 81, `flatBy` / `gx` == 138, `:1317` `gateHosts` 86, `cutHosts` 73, `d2Hosts` 103. PS-21 is already an own-entry study (`cutOwn`) with no `Gate`, `hostGate`, `entryCutoff()` or `sandboxBook()`, so those counts are unchanged. It does not select `ESessionExit.FlatBy` today, so moving to GX `FlatBy` with `exitBar()` raises `flatBy` / `gx` by 1 and the equality thresholds must be raised, naming PS-21. `d2Hosts` unchanged (guard stays). Recompute at PR time.
- [ ] Add a dedicated PS-21 block to `tests/SandboxCompile/Program.cs`.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Level: nearest naked POC (sweep VAH / VAL) ≤ 20 sessions old (sweep 5), Own RTH profiles, reset at rolls. Entry: first touch ± δ = max(2 ticks, 0.10 × ATR5), then a 5m rejection close; market next bar. Stop: level ∓ 1 tick, ≥ floor. Target: 1 R. Flat by 15:55 ET. Both sides.

## 14. Open decisions (recommended defaults for Ettienne)

**9 open questions.**
1. **Level source — PROPOSED: completed Own RTH profiles (`OwnCompletedProfiles`), naked tested with `IsLevelNaked`**, so MC's Volume Profile is not needed. Alternative: the port's MC session profiles (`RecentCompletedProfiles`). (§3.)
2. **Nearest level — PROPOSED: the naked level nearest to the previous Data1 close, side from the approach** (as the port). (§4 step 3.)
3. **Touch δ — PROPOSED: δ = max(2 ticks, 0.10 × ATR5)** (catalogue §2.1 δ). Alternative: the port's 1 tick. (§4 step 4.)
4. **Stop — PROPOSED: 1 tick beyond the level, widened to the cost floor.** Alternatives: the port's 4 ticks; the cost-floor distance beyond the level. (§5.)
5. **Window — PROPOSED: touches from 09:45 ET until the entry cut-off (15:30 ET)**, keeping the 09:30–09:45 block. Alternative: the port's 09:30 start. (§4 step 2.)
6. **Level use and attempts — PROPOSED: a touched level is used up for good, confirmed or not (as the port); no daily attempt cap.** (§4 steps 4, 8.)
7. **Rolls — PROPOSED: skip profiles with `e.crossesRoll || profileCrossesRoll(e)`; no entry on a roll-window day.** (§3, §7.)
8. **Rejection — PROPOSED: the first closed 5-minute bar at or after the touch must close strictly back on the approach side; market next bar.** (§4 steps 5–6.)
9. **File — PROPOSED: rebuild in place**, keeping `sandbox/_PS_21_NakedLevelReaction.Strategy.CS` and the class name. (Current code.)

## 15. Sources
Cat. PS-21, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.49 §3–§8, §7.6a, §7.9; `specs/strategies/28-ps-16-lvn-slow-approach-bounce.md`; `specs/strategies/29-ps-03-confirmed-failed-break-rotation.md`; `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-21); the *Strategy-planning phase* Page queue row 32; code on `origin/main` @ `734dac8`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Nearest naked POC/VAH/VAL ≤ 20 sessions old | §4 step 3; §14 items 1–2 |
| First touch ± δ, then a 5m rejection close | §4 steps 4–5; §14 items 3, 8 |
| Stop level + floor | §5; §14 item 4 |
| Target 1 R | §5 |
| Sweep age {≤5, ≤20}; level type {POC, VAH/VAL} | §8.1 |
| K-FL distance matching; control for EX-02 | §10; §11 |
