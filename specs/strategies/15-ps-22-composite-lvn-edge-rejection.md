# PS-22 · Composite LVN-edge rejection vs HVN-ceiling veto — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, `CloseHalfFracLong` / `CloseHalfFracShort` 0.5 (the rejection close must sit in the outer half of the 5-minute bar). No 0–100 values and no /100 formulas. `TargetRLong` / `TargetRShort` is an R multiple, not a percentage.

**Rev 1.2 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.2 locks the Batch 5 scope and all seven §14 recommended defaults with Ettienne's confirmation of 2026-12-27 ("Yes this looks good"): every §14 item is marked **Locked (Ettienne, 2026-12-27)** with the confirmed default, and the body's locked markers for those items now read locked; **0 open questions remain.** Docs only.

**Rev 1.1 (draft), Sunday 27 Dec 2026 (CT).** Rev 1.1 folds in Coder's read-only technical review of Draft PR #255 (`cursor/batch5-specs` @ `8f1c644`), checked against the live code on `origin/main` @ `a3cd555`. **B1:** PS-22 declares `[Input] public ETradeSide Side` today (`sandbox/_PS_22_LvnEdgeRejection.Strategy.CS:187`), and the live `:1350` Side check sits at its exact threshold (`sideWired` 12 / `sideHosts` 14 against `>= 12` / `>= 14`), so the nested `ESide` takes it below the threshold: the PS-22 PR lowers `:1350` to `>= 11` / `>= 13`, and the dedicated PS-22 block gets nested `ESide` side-off source checks like `PS-02:1356–1358` (§12). **I1:** `EventBlackout` is `false` while `EventConfig.enabled == false` (`_CustomSignal.Strategy.CS:1672,1700`), so `Create()` enables the event calendar as `PS-24:650` does, and the `NewsExitMinutes` window is tested with a `newsWindow()` helper as `PS-25:1069–1074` (§3, §4 step 7, §7). **I2:** `Composite()` merges whatever completed profiles exist and returns `null` only when there are none (`_VolumeProfileBase.Strategy.CS:1288–1311`), so the composite is used only when at least `CompositeSessions` completed profiles exist, else skip `warmup` (§4 step 1). **I3:** every gate, including `entryOpen()`, is checked before `exitPlan`, so GX is never left armed while flat (§4 step 8). **Nits:** the §5 order list names `LT1`, `ST1`, `LF` and `SF`; the stop formula uses `StopBufferTicksLong` / `StopBufferTicksShort`; the HVN veto text says `TargetR × R`; the current-code table says what replaces `FlatBy = Cfg.flat` and `MaxTradesPerDay = 1`. The §14 recommended defaults are unchanged. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 5 spec for PS-22 (build-order row 15 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `a3cd555` (after PR #253 merged the Batch 4 specs and PR #254 merged the PS-24 rebuild): `specs/trading-idea-catalogue.md` (PS-22, PS-16, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.34, `specs/strategies/13-ps-19-poor-high-low-run-through.md` rev 1.2 (format and the profile-level break shape), `docs/engines-manual-v4.md` §3.28 (example 29), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_22_LvnEdgeRejection.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3 and Batch 4 review lessons (explicit `FinalTargetUnit`, `BreakEven = Off`, `GxMinutesToNews = minutesToNews()`, `barMinutes(1)`, `XLong` / `XShort` pairs, explicit GX fields, the own-entry `entryOpen()` pattern, `IsRollWindow(day) || rollOn(1)`, dropping legacy host exit orders, and `SandboxCompile` counts read from the live file) are built in. Rules the sources did not settle were marked **PROPOSED** and listed in §14; Rev 1.2 locks them (Ettienne, 2026-12-27). Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** At a composite LVN edge, price is entering a zone the longer-term market rejected. Short-term momentum traders have no longer-term counterparties there, so a rejection at the edge tends to hold (Cat. PS-22, "Why it might work").
- **Source.** Keller B1 windows: "session rejection at a composite LVN edge = high-quality fade; composite HVN = ceiling, veto" (Cat. PS-22).
- **Evidence.** **D** · untested · Lit: Book (Cat. PS-22).
- **Question this host answers:** does a 5-minute rejection close at a 20-session composite LVN edge have positive net expectancy, and does the HVN-ceiling veto remove losers faster than winners?
- **Frequency (est.):** 4–10 per month (Cat. PS-22). **Fails when:** composite levels are too stale (K-ST should catch it).
- **Veto scope.** The catalogue tests the veto as a **layer on PS-01 / MT-01 events** (does it remove losers?). This spec builds the veto as a switchable layer on PS-22's own entries (as engines-manual example 29 does) and leaves the PS-01 / MT-01 layer test to those hosts (§10).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 5m signal, 20-session composite (Cat. PS-22). ES first; NQ as correlated replication (Prog §6 item 8).
- **Chart layout (as the sandbox port).** Data1 = @ES 1-minute, Data2 = @ES 5-minute (same symbol, 24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series named by `AdvDataStream` for `ThreeCap` (§6). Signal bars are the closed 5-minute Data2 bars, which the port reads through `takeNative()` (`BarsOfData(2).Status == EBarState.Close` and a new `CurrentBar`, `sandbox/_PS_22_LvnEdgeRejection.Strategy.CS:218–226`); the rebuild may read the same closed bar with `HtfClosedBar(2, ago, …)` (`_CustomSignal.Strategy.CS:4037`), as spec 09 does. Data2 is required and read, so the `IsExist(2)` / `logMissingData("Data2")` check (`:221`) stays and `d2Hosts` does not change.
- **Signal stream `ds`.** `ds = 2`. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)` (`barMinutes(int ds)` is a private helper copied into each strategy, like `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1099`, not a base-class member).
- **Bar time.** MultiCharts stamps a minute bar with its **end** time, so the 5-minute bar stamped 09:45 covers 09:40–09:45. The window (§4 step 2) is tested on the 5-minute bar's ET close time.
- **Data.** 1m · W-M; 10/20-session composites are multi-day levels that reset at rolls. On ES about one-third of each quarter has no full 20-session composite unless individual-contract history seeds it (Cat. PS-22), so sessions whose composite crosses a splice are skipped (§4 step 1).

## Current code on `main` (checked on `origin/main` @ `a3cd555`)
`sandbox/_PS_22_LvnEdgeRejection.Strategy.CS` (class `_PS_22_LvnEdgeRejection`, base `_VolumeProfileFuturesBase`, 317 lines) is the 2026-11-15 port of engines-manual example 29 with later shared fixes (#159 sizer, the flat-by entry cut-off, the 2026-12-20 no-cost-row rule). It is **not** a full-spec build. No file derives from it or names the class outside its own file (`tests/SandboxCompile/Program.cs` lists it only in `SizerBatch2`, `:489`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Levels | LVN edges of the composite of the last `CompositeSessions` (20) completed RTH Own profiles, `Composite(1, n).lvns`; composite across a splice skipped | same, `Cfg.n = 20`; `m_comp.crossesRoll` skips the day |
| Rejection (long) | 5m bar trades into the LVN from above (`low <= lvn.high`, previous 5m close `> lvn.high`), closes `> lvn.high + δ` and in the upper part of its range | same, `c >= mid` (upper half) |
| δ | `DeltaTicksLong` = 1 tick (example 29) | `Cfg.deltaTicks = 1` |
| Window | 5-minute close time in [09:45, 15:00] ET | Data1 `tod` in [`Cfg.from` 09:45, `Cfg.to` 15:00] |
| Signal | First qualifying rejection of the day | first qualifying rejection, `m_done = true` |
| Several LVNs on one bar | Nearest LVN edge to the close (locked, §14 item 5) | first match in `m_comp.lvns` list order |
| Entry | Market next bar | `PS22LE` / `PS22SE` through `hostGate(bool)` |
| Stop | Rejection-bar extreme ∓ 1 tick, cost-floored | `Math.Min(l − tick, c − optionalCostFloor(1) × tick)` |
| Target | 1.0 R | `target = c + side × r` |
| HVN veto | `HvnVeto` input, default off; long and short (locked mirror, §14 item 3) | `Cfg.hvnVeto = false`, long only (`hvnCeilingBelow`) |
| Exits | Embedded `_GenericExit` | GX already used (`takeGx`, `exitBar()`, `ESessionExit.FlatBy`) |
| Attempts | One trade per day, both sides together | `m_done` |
| Side | Long and short, `Side` input (nested `ESide`) | long and short, `ETradeSide Side` |
| Inputs | Typed nested enums; no `Gate` / `ExitMode` preset inputs; no `Cfg` class | `Gate` (`EEntryGate`), `ExitMode` (`EGxPreset`), `Cfg` class |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); composite across a splice skipped | `rollOn(1)`; `m_comp.crossesRoll` |
| Legacy flat-by and trade cap | GX `GxConfig.SessionExit = ESessionExit.FlatBy` with `GxConfig.FlatByHHMM = -1` (15:55 ET, resolved by `flatByExchangeHhmm(-1)`) replaces `FlatBy = Cfg.flat`; the single-attempt-per-day state (`m_done`, set when the day's first qualifying rejection is used) replaces `MaxTradesPerDay = 1` (both set at `:200`) | `FlatBy = Cfg.flat; MaxTradesPerDay = 1;` (`:200`) |
| PortfolioFamily | `"PS"` | no override (publishes `""`) |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (locked, §14 item 7)
- Keep the file and class name `sandbox/_PS_22_LvnEdgeRejection.Strategy.CS` / `_PS_22_LvnEdgeRejection` and rebuild it in place. No derived class depends on it.
- Replace the `hostGate(bool buy)` / `entryCutoff()` entry path with the own-entry `entryOpen()` pattern used by the Batch 3 and Batch 4 rebuilds (§7, §12), drop the `Cfg` class in favour of native inputs, and keep the GX exits.

## 3. Engines
- **F-COMP / F-HVN.** `VpExtra Composite(int stream, int n)` (`_VolumeProfileBase.Strategy.CS:1288`) merges the last `n` completed profiles from `migrationProfiles`; on `_VolumeProfileFuturesBase` with `OwnProfileWindow = Rth` and `DevelopingSource = Own` those are the completed Own RTH profiles, partial sessions removed (`_VolumeProfileFuturesBase.Strategy.CS:539–547`). `Composite` sets `e.crossesRoll` when any merged profile crosses a roll splice (`_VolumeProfileBase.Strategy.CS:1302–1303`). `e.lvns` and `e.hvns` are `List<Node>` with `low`, `high`, `peak` (`_VolumeProfileBase.Strategy.CS:83–90,196–197`). Keep `DevelopingSource = EDevelopingSource.Own` and `OwnProfileWindow = EOwnProfileWindow.Rth` in `Create()` and again in `StartCalc` (saved chart inputs replace `Create()` values), as the port does.
- **F-SESS.** `IsRth()`, `ToEastern`, `GlobexDate`, `tradingDayKey`.
- **M-MTF.** Closed 5-minute Data2 bars (§2).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `EventBlackout` is `false` while `EventConfig.enabled == false` (`_CustomSignal.Strategy.CS:1672,1700`), so `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`: `EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;` (Prog §7.6). The `NewsExitMinutes` entry window is tested with a private `newsWindow()` helper as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069–1074`: `private bool newsWindow() { if (NewsExitMinutes <= 0) return false; double m = minutesToNews(); return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1); }`. **M-INSTR** for the cost floor and margin rows.
- **Generic exit:** embedded `_GenericExit`. `_GenericExit` is not changed.
- **IOG:** keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown; the short side is written out in §5a)
All checks run on a closed Data1 bar; the signal logic runs once per new closed 5-minute Data2 bar.
1. **Levels.** At the first bar of each trading day, first check that enough completed profiles exist: `Composite()` merges whatever completed profiles it finds and returns `null` only when there are none (`_VolumeProfileBase.Strategy.CS:1288–1311`), so a "20-session" composite would otherwise be built from 2–19 sessions early in the data. On the futures base with `OwnProfileWindow = Rth` and `DevelopingSource = Own`, `Composite(1, n)` merges `OwnCompletedProfiles(n)` with partial sessions removed (`_VolumeProfileFuturesBase.Strategy.CS:541–545`). If that list has fewer than `CompositeSessions` profiles (partial sessions removed), there is no level today: skip `warmup` once and do not use `Composite()`. Otherwise read `comp = Composite(1, CompositeSessions)`. If `comp` is null or `comp.crossesRoll`, there is no level today (skip `no-composite` or `composite-crosses-roll` once). Otherwise the long levels are the upper edges `z.high` of every `z` in `comp.lvns`.
2. **Window.** The 5-minute bar's ET close time is in [`WindowStartHHMM` 09:45, `WindowEndHHMM` 15:00], inclusive (example 29 "Window 09:45–15:00 ET"; locked 5-minute close time, §14 item 4). The port tests the Data1 bar's `tod`. The 09:45 start already satisfies the shared 09:30–09:45 block.
3. **Rejection close (long).** For an LVN `z`: the 5-minute low `<= z.high`, the previous closed 5-minute close `> z.high` (approach from above), the 5-minute close `c > z.high + δ`, and `c >= h − CloseHalfFracLong × (h − l)` (close in the upper half; the port's `c >= mid`), where `h`, `l` are the 5-minute high and low (example 29; PS-16 "wick into the LVN, close back out", without the slowness filter).
4. **δ.** δ = `DeltaTicksLong` × tick = 1 tick (example 29).
5. **Several LVNs on one bar (locked, §14 item 5).** If more than one LVN qualifies on the same bar, take the one whose `z.high` is nearest to `c`. The port takes the first match in `comp.lvns` list order.
6. **HVN-ceiling veto (`HvnVeto`, default off).** When on, skip a long whose `TargetRLong` × R target lies beyond the low of the nearest composite HVN above the entry: `best` = min `n.low` over `comp.hvns` with `n.low > c`; veto when `best < target` (example 29 `hvnCeilingBelow`). A vetoed signal is logged (`hvn-veto`) and uses the day's attempt (locked, §14 item 6).
7. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `day` = `tradingDayKey(Bars.Time[0])`, as `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:893`; `IsRollWindow` returns `false` when no roll window is built, `_CustomSignal.Strategy.CS:3502`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`, §3), or inside the `NoEntryMinutesBeforeFlat` window (`!entryOpen()`); while a position is open; when the day's attempt is used; or when `Side` blocks the side (`side-off`). A qualifying rejection that a gate blocks still uses the day's "first" signal (locked, as PS-19 locked, §14 item 6); the skip is logged with the gate's key.
8. **Entry.** Market next bar `PS22LE` (`m_le`) at the close `c` of the qualifying 5-minute bar. Check every gate of step 7, including `entryOpen()`, the sizer (q > 0) and that `m_le` exists, **before** calling `exitPlan`; only then call `exitPlan`, in the same `CalcBar` as the entry `Send`, with the 5-minute close `c` as the planned entry (the port passes the Data1 close, `takeGx(side > 0, Bars.Close[0], …)`), and send through `(entryOpen() ? m_le : null)?.Send(q)`. If the order is not sent after `exitPlan` was called, call `exitDisarm()` (`_CustomSignal.Strategy.CS:8119`), so GX is never left armed while flat (an armed GX while flat keeps sending the fill-bar stop). The attempt is consumed when the order is sent, or when the sizer returns q = 0.
9. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = rejection-bar low − `StopBufferTicksLong` × tick (1), widened to `optionalCostFloor(1)` ticks from the entry when shorter: `Math.Min(l − StopBufferTicksLong × tick, c − floor × tick)`, as the port (whose buffer is the literal 1 tick). `PS22LS`. | Example 29 |
| **Cost floor / no-cost row** | `optionalCostFloor(1)`, resolved once per run. A symbol with no row in `InstrumentConfig.costs` logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Limit `PS22LT` at entry + `TargetRLong` × R, R = entry − stop; primary 1.0 (example 29). Whole position. | Example 29 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off` (the default `AfterT1`, `_GenericExit.Strategy.CS:58`, with no T1 falls back to `AtTrigger` at +1 R, `:610–611`). `GxConfig.TrailMode = ETrailMode.None`. | Coder Batch 3 review B3 |
| **Time exit** | Flat by **15:55 ET** (`GxConfig.SessionExit = ESessionExit.FlatBy`), early close RTH close − 5 min. | Cat. §2.1; port |
| **Signal exit** | None. `GxInvalidate` is not used by PS-22; it stays `false`. | — |
| **Attempts** | One trade per day, both sides together (port `m_done`). | Port |
| **Pending entries** | None: the entry is a market order, so there is no pending stop-entry lifecycle. | — |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | The exit settings are `protected ExitConfig GxConfig` (`_CustomSignal.Strategy.CS:7526`). `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)` on the `ExitMarket mkt` passed to `exitPlan`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple` (the default, `_GenericExit.Strategy.CS:53`, set explicitly), `GxConfig.FinalTargetValue = TargetRLong` (short `TargetRShort`): GX measures R from the planned entry to the widened stop (`PlannedRPrice`, `_GenericExit.Strategy.CS:835`) and places the final target from `plannedEntry` (`:861`), so the value is the plain multiple. The port sets `FinalTargetUnit = Points` with `Math.Abs(target − entry)`, which gives the same target. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (the default flat-by, 15:55 ET; as the port), `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. Order prefix `GxOrderPrefix = "PS22"`. Before every `exitBar()`, set `GxMinutesToNews = minutesToNews()`, with a private helper matching `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:706,1062` and `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:859,1173`: `minutesToNews()` returns `double.NaN` when `NewsExitMinutes <= 0` or no event calendar is available, otherwise `EventCalendar.MinutesTo(EEventTier.T1)`. `NaN` means no news exit (`_CustomSignal.Strategy.CS:7531–7532`), right only while `NewsExitMinutes` is 0. `exitBar()` runs on every closed Data1 bar before any entry decision. A fill that gaps past the final target: GX skips the target and turns the trail on (`_GenericExit.Strategy.CS:862–866`); with `TrailMode = None` the position is then managed by the stop and the 15:55 flat-by; log such a close with GX's reason. | Prog §7.1; Coder Batch 3 review B2, B3; Batch 4 N6 |
| **Orders** | Entry: `PS22LE` (`m_le`) / `PS22SE` (`m_se`), market next bar. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7561–7570`): `PS22LS` / `PS22SS` stop, `PS22LT1` / `PS22ST1` first-target limits, `PS22LT` / `PS22ST` final-target limits, `PS22LX` / `PS22SX` market exits, and the `PS22LF` / `PS22SF` protective stops (`Contracts.Default`, `OrderExit.FromAll`); `createGxOrders` creates `LT1`, `ST1`, `LF` and `SF` as well (`_CustomSignal.Strategy.CS:7563–7570`), and with `SingleTarget` the `LT1` / `ST1` orders are not used. The host creates no exit orders; the port's own `PS22LX` / `PS22SX` market exits and `PS22LS` / `PS22SS` / `PS22LT` / `PS22ST` stop and limit exits (`:171–172,203–208`), which are created but never sent, are dropped, to avoid the `LX` / `LS` / `LT` name clashes with GX's orders. Every entry order is `Contracts.UserSpecified` and its `Send` carries the quantity (`tests/SandboxCompile/Program.cs:609–621`). Bar Magnifier off by default. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule
| Item | Short rule |
|---|---|
| Level | Lower edges `z.low` of every `z` in `comp.lvns`. |
| Rejection | 5-minute high `>= z.low`, previous closed 5-minute close `< z.low` (approach from below), close `c < z.low − δ` (δ = `DeltaTicksShort` × tick), and `c <= l + CloseHalfFracShort × (h − l)` (close in the lower half). |
| Several LVNs | Nearest `z.low` to `c` (locked, §14 item 5). |
| HVN veto | When `HvnVeto` is on, skip a short whose `TargetRShort` × R target lies beyond the high of the nearest composite HVN below the entry: `best` = max `n.high` over `comp.hvns` with `n.high < c`; veto when `best > target` (locked mirror; the port checks longs only). |
| Entry | Market next bar `PS22SE` (`m_se`). |
| Stop | Rejection-bar high + `StopBufferTicksShort` × tick, widened upward by the cost floor. `PS22SS`. |
| Target | `PS22ST` at entry − `TargetRShort` × R. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set). `sizerNeeds(SizerInputs.Of(...))` first in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)`. No separate `portfolioArm`.
- **Skipped entries** logged at Info with reason, risk$ and binding cap; never forced to 1.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-22 never adds.

## 7. Session, news, holiday and roll handling
- **Window.** 5-minute bars closing in [09:45, 15:00] ET (§4 step 2). No new entries after the 15:30 ET cut-off (`NoEntryMinutesBeforeFlat` 25), which ends entries before the 15:00 window end matters on early closes. The rebuild uses the own-entry pattern `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and sends every entry through `(entryOpen() ? m_x : null)?.Send(`, replacing the port's `hostGate(bool)` / `entryCutoff()` path (§12).
- **Flatten.** 15:55 ET, early close RTH close − 5 min.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries, with the calendar enabled in `Create()` (`EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;`, `PS-24:650`); the `NewsExitMinutes` window is `newsWindow()` (`PS-25:1069–1074`) (§3). `NewsExitMinutes` (default 0 = off) as §5.
- **Holidays.** Early closes from `_CmeHolidays`.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), replacing the port's roll-day-only `rollOn(1)`; a composite across a splice gives no level (§4 step 1).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with the seven fields Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `CompositeSessions` | int | 20 | sessions | 2–60; sweep {10, 20} | Sweep axis (Cat. PS-22) | Sessions in the composite |
| `HvnVeto` | bool | false | — | true, false | Sweep axis on/off (Cat. PS-22) | HVN-ceiling veto layer (§4 step 6) |
| `DeltaTicksLong` / `DeltaTicksShort` | int | 1 | ticks | ≥ 0 | Fixed (example 29) | Close beyond the LVN edge |
| `CloseHalfFracLong` / `CloseHalfFracShort` | double | 0.5 | fraction of the 5m range | (0, 1] | Fixed (example 29) | Close in the outer part of the bar |
| `StopBufferTicksLong` / `StopBufferTicksShort` | int | 1 | ticks | ≥ 0 | Fixed (example 29) | Stop beyond the rejection-bar extreme |
| `TargetRLong` / `TargetRShort` | double | 1.0 | × R | > 0 | Fixed (example 29) | Target multiple |
| `WindowStartHHMM` | int | 0945 | ET HHMM | valid HHMM, 0930 ≤ value < 1500 | Fixed (example 29) | Window start |
| `WindowEndHHMM` | int | 1500 | ET HHMM | valid HHMM, 0945 < value ≤ 1530 | Fixed (example 29) | Window end (inclusive) |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }   // default Both
```

Registered sweep = `CompositeSessions` ∈ {10, 20} × `HvnVeto` ∈ {off, on} → 4 cells (Cat. PS-22).

### 8.2 Long / Short input pairs
Every numeric input that shapes a level, entry, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12; naming as `PS-25:552–559` and `PS-02:667–706`): `DeltaTicksLong` / `DeltaTicksShort`, `CloseHalfFracLong` / `CloseHalfFracShort`, `StopBufferTicksLong` / `StopBufferTicksShort`, `TargetRLong` / `TargetRShort`. The enum input `Side`, `CompositeSessions`, `HvnVeto`, the HHMM window inputs and the session inputs are shared by both sides.

## 9. Logging
Prog §8, prefix `PS-22`. Per-line append through the base trace.
- `PS-22 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `CompositeSessions`, `HvnVeto`, `Side`.
- `PS-22 LEVEL day() compositeSessions() lvns() hvns() crossesRoll()` once per session.
- `PS-22 SIGNAL side() lvnLow() lvnHigh() close() delta() stop() target()`; `journalArm` / `logSignal("PS-22", …)` for every qualifying signal, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `no-composite`, `composite-crosses-roll`, `hvn-veto`, `roll-window`, `news`, `event-blackout`, `cutoff`, `side-off`, `size-0`, `attempt-used`, `warmup`.
- `PS-22 EXIT reason() px() R() mfe() mae()`.

## 10. Test plan
- **Gates.** G0-d for composite levels where applicable (Cat. §5.1).
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-22).** Sweep `CompositeSessions` {10, 20} and `HvnVeto` on/off (4 cells). The veto is also meant as a layer on PS-01 / MT-01 events (does it remove losers?); that layer test is not part of this host. **Kill:** the veto removes winners and losers at the same rate. K-ST for stale composite levels.
- **Off-MC tests** (new `tests/Ps22Tests`, PS-25 layout): the sandbox file holds a pure `internal static class _Ps22Rules` outside `#if !PS22_OFFMC` and the strategy class inside it (`PS-25:525`); `tests/Ps22Tests/gen.sh` copies the sandbox file into `Generated/`, so no csproj `Compile Include` points at `sandbox/` (`tests/RepoLintTests/Program.cs:305`). Cases: composite warm-up (fewer than `CompositeSessions` completed profiles skips `warmup`); LVN edge selection and splice skip; long and short rejection conditions (approach side, δ, outer-half close); nearest-LVN tie; window edges 09:45 and 15:00 on the 5-minute close time; stop and cost floor; 1 R target; HVN veto long and short; vetoed signal uses the day; one trade per day; gate-blocked first signal. The `PortfolioFamily` = PS and no-cost-row Warning-once checks are source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute + 5-minute + daily, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-22 kill: the veto removes winners and losers at the same rate. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_22_LvnEdgeRejection.Strategy.CS` in place (§14 item 7); keep `[IOGMode(IOGMode.Disabled)]`; drop `Cfg`, `Gate` and `ExitMode`.
- [ ] Enable the event calendar in `Create()` as `PS-24:650` (`EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;`) and add the `newsWindow()` helper (`PS-25:1069–1074`).
- [ ] Composite LVN edges (§4 step 1), used only when at least `CompositeSessions` completed non-partial Own profiles exist (else skip `warmup`); window on the 5-minute close time; rejection close; nearest LVN; HVN veto long and short; gates.
- [ ] Market entry `PS22LE` / `PS22SE`; check every gate, including `entryOpen()` and q > 0, before `exitPlan`; `exitPlan` with the 5-minute close `c` as the planned entry; `exitDisarm()` if the entry is not sent; stop at the rejection-bar extreme ∓ 1 tick, `optionalCostFloor(1)`; target through GX with `GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple`, `GxConfig.FinalTargetValue = TargetRLong` / `TargetRShort`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()` and `GxConfig.NewsExitMinutes = NewsExitMinutes`; `mkt.BarMinutes = barMinutes(1)`; flat by 15:55 ET; `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0` set explicitly; `GxInvalidate` unused (stays `false`).
- [ ] `Side` (nested `ESide`); Long/Short pairs named `XLong` / `XShort`; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep `SizerBatch2` requirements (`tests/SandboxCompile/Program.cs`; PS-22 is listed at `:489`): `sizerNeeds(...)` first statement in `StartCalc` (`:594`); all six sizer `[Input]`s with the `_PortSize` defaults (`:596–603`); `proposeSize` on the entry path (`:606`); no `[Obsolete]` or `ESandbox` members (`:607`); every entry order `Contracts.UserSpecified` with the quantity in `Send` (`:613–621`); the DVP `Verbose` line before `base.StartCalc()` (`:389`); `RollDetection = ERollDetection.Table` (`:1232`); `optionalCostFloor(1)` (`:1254`). `McStubs` needs no additions.
- [ ] Replace `hostGate(bool buy)` / `entryCutoff()` with exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`. PS-22 then moves from `cutHosts` to `cutOwn` (`:340–380`): `cutOwn` rises by 1 and `cutHosts` falls by 1; both checks are `>=` (`cutHosts >= 70 && cutOwn >= 35`; 77 and 37 on `main` @ `a3cd555`), so neither fails.
- [ ] `SandboxCompile` gate counts in the PS-22 PR. Dropping PS-22's `Gate` input, `hostGate(bool buy)` and `entryCutoff()` removes PS-22 from the gate-host counts. Counts on `main` @ `a3cd555` (PS-24 rebuilt; PS-07, PS-08 and Batch 4 not yet rebuilt): `:203` "gate hosts found" 83 (`>= 83`), `:232` "gate hosts wired" 90 (`>= 89`), `:1315` `gateHosts` 90 (`>= 89`) and `cutHosts` 77 (`>= 76`). The PS-22 PR lowers `:203` from `>= 83` to `>= 82` if no earlier PR has already lowered it. The Batch 4 specs plan the same thresholds for PS-19 (`:203` → `>= 82`) and DV-23 (`:203` → `>= 81`, `:232` → `>= 88`, `:1315` `gateHosts >= 88`, `cutHosts >= 75`). Rule: the PR that takes a count below its threshold lowers that threshold, with a comment naming the strategy (full-spec rebuild, own-entry `entryOpen()` pattern, no `Gate` input). If PS-22 is built after PS-19 and DV-23, its PR also lowers `:232` `>= 88` → `>= 87` and `:1315` `gateHosts >= 88` → `>= 87` and `cutHosts >= 75` → `>= 74`.
- [ ] `SandboxCompile` counts in the PS-22 PR. PS-22 already selects `ESessionExit.FlatBy` and calls `exitBar()`, so `:981` `flatBy` and `:982` `gx` are **unchanged** (134 on `main` @ `a3cd555`; 137 after the PS-07, PS-08 and A2-12 rebuilds). `:444` `books >= 85` unchanged (PS-22 has no `sandboxBook()`). `d2Hosts` unchanged (Data2 stays required). `:1350` `sideWired` / `sideHosts`: PS-22 declares `[Input] public ETradeSide Side` today (`:187`) and calls `sideAllows(Side, …)`, and the live check sits at its exact threshold (`sideWired` 12 / `sideHosts` 14 against `>= 12` / `>= 14`). The nested `ESide` is not counted there, so both fall by 1 and the check fails: the PS-22 PR lowers `:1350` from `>= 12` / `>= 14` to `>= 11` / `>= 13`, with a comment naming PS-22. If AV-11 (spec 16) is rebuilt first, it lowers `:1350` to `>= 11` / `>= 13`, and the PS-22 PR then lowers it to `>= 10` / `>= 12`.
- [ ] Add a dedicated PS-22 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, `FinalTargetUnit`, no host exit orders), with nested `ESide` source checks like `PS-02:1356–1358`: `[Input] public ESide Side`, `public enum ESide { Both, LongOnly, ShortOnly }`, no `[Input] public ETradeSide Side`, and the `side-off` skip that honours `Side`.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Level: 20-session composite LVN edges. Signal: first 5-minute rejection close at an LVN edge (wick into the LVN from outside, close back beyond the edge + 1 tick in the outer half), 09:45–15:00 ET. Entry: market next bar. Stop: rejection-bar extreme ∓ 1 tick, cost-floored. Target: 1.0 R. Optional HVN-ceiling veto. Flat by 15:55 ET. One trade per day.

## 14. Locked decisions (Ettienne, 2026-12-27)
**0 open questions remain.** All seven items are **Locked (Ettienne, 2026-12-27)** with the recommended default, by Ettienne's confirmation of 2026-12-27 ("Yes this looks good"), which also confirmed the Batch 5 scope (PS-22, AV-11, TS-06, build-order rows 15–17).
1. **Rejection definition — Locked (Ettienne, 2026-12-27): example 29.** Long: 5-minute low `<= lvn.high`, previous 5-minute close `> lvn.high`, close `> lvn.high + 1 tick`, close in the upper half of the bar; short mirror. (§4 step 3.)
2. **Composite length — Locked (Ettienne, 2026-12-27): 20 sessions,** sweep {10, 20} as the catalogue. (§4 step 1, §8.1.)
3. **HVN veto — Locked (Ettienne, 2026-12-27): `HvnVeto` input, default off,** as a separate test arm (example 29), with the short mirror of the veto (nearest HVN below, its high). (§4 step 6, §5a.)
4. **Window — Locked (Ettienne, 2026-12-27): 5-minute close time, [09:45, 15:00] inclusive,** not the port's Data1 `tod`. (§4 step 2.)
5. **Several LVNs on one bar — Locked (Ettienne, 2026-12-27): nearest LVN edge to the close.** (§4 step 5.)
6. **Blocked first signal — Locked (Ettienne, 2026-12-27): uses the day.** A vetoed or gate-blocked first qualifying rejection uses the day's signal (as PS-19 locked). (§4 steps 6–7.)
7. **File — Locked (Ettienne, 2026-12-27): rebuild in place.** Rebuild `sandbox/_PS_22_LvnEdgeRejection.Strategy.CS` in place, keeping the file and class name. (Current code.)

## 15. Sources
Cat. PS-22, PS-16, §2.1–2.3; `docs/engines-manual-v4.md` §3.28 (example 29); `specs/strategies/00-programme-overview.md` rev 1.34 §3–§8; `specs/strategies/13-ps-19-poor-high-low-run-through.md` rev 1.2; `specs/m-port-spec.md`; code on `origin/main` @ `a3cd555`: `_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_22_LvnEdgeRejection.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| 20-session composite LVN edges | §3; §4 step 1; §14 item 2 |
| 5m rejection close | §4 steps 2–4; §14 items 1, 4 |
| HVN-ceiling veto layer | §4 step 6; §5a; §10; §14 item 3 |
| Stop at bar extreme, floored; target 1 R | §5 |
| GX configuration, order names, `SandboxCompile` counts | §5; §12 |
