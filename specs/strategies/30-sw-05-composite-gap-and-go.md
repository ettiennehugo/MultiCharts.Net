# SW-05 · Composite gap-and-go (out of a 20-day composite) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `GapAtrLong` / `GapAtrShort` (0.25) are ATR20d multiples, not percentages.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 10 spec for SW-05 (build-order row 30 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after PS-03), written for Coder's technical review and Ettienne's §14 decisions. The Batch 10 scope (SW-05, VW-06, PS-21, rows 30–32) follows Ettienne's "Yes" of 2026-12-27 to drafting the Batch 10 strategy specs; it is not yet confirmed as a scope. Checked against `origin/main` @ `734dac8` (after PR #269 merged the locked Batch 9 Rev 1.2 specs and PR #270 merged the TS-06 rebuild): `specs/trading-idea-catalogue.md` (SW-05; §2.1 units; §2.3 K-FL, K-RT), `specs/strategies/00-programme-overview.md` rev 1.49, `specs/strategies/22-sw-01-weekly-balance-break.md` (overnight hold, RTH-only entries, `DailyConfig.dataStream = 3`, GX `RollExit`), `specs/strategies/25-a2-46-volume-gap-commitment.md` (`Composite` count and `crossesRoll` checks, `MaxHoldDays = 1`), `specs/strategies/23-a2-13-gap-avwap-from-open.md` (AVWAP from the RTH open), `/workspace/educator-notes/sandbox-studies/batch-03.md` (SW-05 port review), and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_SW_05_CompositeGapAnd.Strategy.CS`, `sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS`, `sandbox/_A2_46_VolumeGapCommitment.Strategy.CS`, `sandbox/_A2_13_GapAvwapOpen.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–9 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; the intra-bar order day reset → `exitBar()` → `!IsExist(2)` guard → setup; multi-bar state reset at the day change; `DailyConfig.dataStream` stated explicitly; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; `profileCrossesRoll(e)` for roll exclusion of Own profiles; the event calendar enabled in `Create()` with `newsWindow()`; once-per-run `ensureFloor()`; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). SW-05 enters at market, so no HTF pivot stop entry and no `trigger-passed` guard apply. Rules the sources did not settle are marked **PROPOSED** and listed in §14. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** An overnight gap that opens outside the 20-day composite VA and is accepted in the first hour is a multi-week repricing. The composite's responsive traders are offside for days (Cat. SW-05, "Why it might work").
- **Source.** Author idea (K3 gap tree in ATR units) (Cat. SW-05).
- **Evidence.** **H** · Lit: Author (Cat. SW-05).
- **Question this host answers:** does buying the 10:30 ET close after an RTH open ≥ 0.25 × ATR20d above the 20-day composite VAH, with the first hour still closing above the VAH, beat random-time entries with the same bracket and hold? **Kill:** ≤ K-RT (Cat. SW-05 "Test").
- **Frequency (est.):** 1–2 per month (Cat. SW-05).

## 2. Instruments and timeframes
- **Markets.** ES/NQ, CL, GC; daily + 60m (Cat. SW-05). ES first; NQ, CL and GC as replication, each with its own RTH clock from the M-INSTR row (Prog §6 item 8). MiniPC dxFeed has no 2024 1-minute `@CL` or `@GC` history (0 bars, checked 2026-12-06), so CL / GC replication on EttienneMiniPC needs another data source or window.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 60-minute** (same symbol, same template; declared by the port header, `:42`), dxFeed continuous unadjusted, plus a separate **1-day** series as **Data3** for `ThreeCap` and M-DAILY (ATR20d), so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The port never reads Data2 but keeps the `if (!IsExist(2)) { logMissingData("Data2"); return; }` guard (`:181`); the rebuild keeps the guard after `exitBar()` and reads the first-hour close from Data1 (§4 step 3), because 60-minute bars on a 24-hour chart are aligned to the clock hour, not to 09:30 (**PROPOSED**, §14 item 3).
- **Signal stream.** The decision is taken once per day on the closed Data1 bar whose ET close equals the RTH start + 60 minutes (10:30 ET on ES/NQ). GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373`). `Session.rthOpen` is the open of the first RTH value bar (`_VolumeProfileFuturesBase.Strategy.CS:457–461`), i.e. the 09:30 ET open on ES/NQ. The port gates on `IsRth()` (`:183`).
- **Data.** 1m · W-M; multi-day levels reset at rolls (Cat. SW-05 "Data").

## Current code on `main` (checked on `origin/main` @ `734dac8`)
`sandbox/_SW_05_CompositeGapAnd.Strategy.CS` (class `_SW_05_CompositeGapAnd`, base `_VolumeProfileFuturesBase`, 271 lines) is a 2026-11-15 sandbox port with later shared fixes (the #159 sizer; the 2026-12-20 no-cost-row rule in `widen()`; the owner 2026-11-22 overnight-hold ruling in its header). It is **not** a full-spec build. Educator review status: **minor gaps** ("20-day gap-and-go at +60m; no price target", `batch-03.md`). No file derives from it or names the class outside its own file and the `tests/SandboxCompile/Program.cs` batch lists. No slot result for it was found in `results/sandbox/slot-results.csv`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Composite | Last `CompositeSessions` (20; K-FL cell 10) completed Own RTH profiles, used only when 20 exist and `comp.crossesRoll` is false (§14 item 1) | `Composite(1, 20)` (`:186`), which merges whatever exists; no count or roll check |
| ATR20d | `DailyContext.Atr20d`, `NeedsDaily = true`, `DailyConfig.dataStream = 3` | `DailyContext.Atr20d` (`:186`); `NeedsDaily = true`, `DailyConfig.dataStream` left at 0 (Data1 aggregation) (`:175`) |
| Gap filter | `Session.rthOpen >= comp.vah + GapAtrLong × ATR20d` (0.25, inclusive) (§14 item 2) | `Session.rthOpen > comp.vah + 0.25 * atr` (`:188`) |
| First-hour acceptance | Close of the Data1 bar with ET close = RTH start + 60 min strictly beyond the edge (§14 item 3) | `Bars.Close[0] > comp.vah` on a bar with `tod` in [RTH start + 60, + 61] (`:185`, `:188`) |
| Entry | Market next bar at that close | market next bar (`:195`) |
| Stop | Composite edge (VAH long / VAL short), widened to the cost floor | same, `widen` (`:192`) |
| Exit | `HoldOvernight`, `MaxHoldDays = HoldSessions` (1 primary; sweep {1, 2}) (§14 item 4); `ExitMode = AvwapTrail` variant (§14 item 5) | `HoldOvernight`, `MaxHoldDays = 1` (`:210`, `:218–219`); target = entry so `TargetMode = None` (`:211`); trail not sent |
| Short side | Mirror below the composite VAL, `Side` default `Both` | both sides (`:188–189`) |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); composite across a splice gives no setup; GX flattens a held position before a splice | `rollSkip()` (`:183`) |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| Entry cut-off | `entryOpen()` with `NoEntryMinutesBeforeFlat` (25) | `hostGate` / `entryCutoff()`, which exempts `HoldOvernight` (`:235`); no `NoEntryMinutesBeforeFlat` input |
| PortfolioFamily | `"SW"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (§14 item 9)
- Keep the file and class name `sandbox/_SW_05_CompositeGapAnd.Strategy.CS` / `_SW_05_CompositeGapAnd` and rebuild it in place. No derived class depends on it.
- Replace `hostGate(bool buy)` / `entryCutoff()` with the own-entry `entryOpen()` pattern; drop `sandboxBook()` / `RestingEntry` (market entries only; the port never sets `m_resting.On = true`), `Gate` (`EEntryGate`, `entryGateNeeds`) and `ExitMode` (`EGxPreset`, `honorExit()`).
- Keep the header §13 sentence "MaxHoldDays 1 closes it at the next trading session's flat-by cutoff (session end minus 5 minutes, early-close aware; an evening entry belongs to the next trading date)" and the citation "owner decision 2026-11-22: keep holding overnight" (`tests/SandboxCompile/Program.cs:1048–1056`), adding that `HoldSessions = 2` exits one session later.

## 3. Engines
- **F-COMP (20-session composite).** `VpExtra Composite(int stream, int n)` (`_VolumeProfileBase.Strategy.CS:1288`) merges the last `n` completed profiles from `migrationProfiles`; on `_VolumeProfileFuturesBase` with `OwnProfileWindow = Rth` and `DevelopingSource = Own` those are the completed Own RTH profiles, partial sessions removed (`_VolumeProfileFuturesBase.Strategy.CS:539–547`). `Composite` merges whatever completed profiles exist and returns `null` only when there are none (`:1288–1311`), so the composite is used only when `OwnCompletedProfiles(CompositeSessions)` (`_VolumeProfileBase.Strategy.CS:984`), without `isPartial` profiles, holds `CompositeSessions` profiles; otherwise skip `warmup`. `Composite` sets `e.crossesRoll` when any merged profile crosses a roll splice (`:1302–1303`); skip `composite-crosses-roll` when true. `DevelopingSource` and `OwnProfileWindow` are `[Input]`s, so `Create()` sets `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` and `StartCalc` re-applies both **before** `base.StartCalc()` (as the port `:169`, `:175`). `migrationProfiles` is `protected` and callable from the strategy.
- **M-DAILY (ATR20d).** `NeedsDaily = true` and **`DailyConfig.dataStream = 3`**, set in `Create()` and re-applied in `StartCalc` **before** `base.StartCalc()` (read inside `base.StartCalc()`, `_CustomSignal.Strategy.CS:1507–1509`), `DailyConfig.atrLength = 20`, `DailyConfig.atrRestartOnRoll = false` (owner 2026-11-16; the port sets it, `:175`). `DailyContext.Atr20d` (`_DailyContext.Function.CS:131`) is `NaN` until 20 daily true ranges exist; skip `warmup` while `!(atr > 0)`.
- **F-SESS.** `SessionStats Session` (`_VolumeProfileFuturesBase.Strategy.CS:387–405`): `rthOpen`. `sessionClock`, `tradingDayKey`, `GlobexDate`, `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`). `IsRth()` is not used (§2).
- **AVWAP from the RTH open (`ExitMode = AvwapTrail` only).** A local accumulator in the strategy, as A2-13 (spec 23 §3): Σ(p × v) / Σ v from the entry day's first Data1 bar with ET close strictly after the RTH start, p = (H + L + C) / 3, v = `max(1, Volume)`, continued through the overnight and later sessions until the exit (**PROPOSED**, §14 item 5). The `EAvwapAnchor` set (`_AvwapManager.Function.CS:15–28`) has no RTH-open anchor.
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650` (`EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;`). `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`; `minutesToNews()` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:783`), `ensureFloor()` (`:767`) and `barMinutes(int ds)` (`:798`) are strategy-private helpers copied into the file, not base APIs.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION, `_TodNormaliser`, `_DvpEngine` and weekly profiles are not used.

## 4. Entry rules (long shown, gap up; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar; Batch 7 review B2, matching `sandbox/_PS_19_PoorHighRun.Strategy.CS:503–517`).** (0) First the day reset (step 1). (1) For `ExitMode = AvwapTrail`, update the gap AVWAP and evaluate the trail exit (sets `GxInvalidate` for this bar's `exitBar()`, §5). (2) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (3) Then the Data2 guard: `if (!IsExist(2)) { logMissingData("Data2"); return; }`. (4) Then the unfilled-entry check (a market entry sent on the previous bar that did not fill: `exitDisarm()` when `GxArmed` while flat, as `sandbox/_PS_19_PoorHighRun.Strategy.CS:513–514`). (5) Then the setup and entry on the decision bar.

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`, which changes at 18:00 ET), clear the day's attempt flag and the decision-done flag. A position held overnight is not touched.
2. **Composite and ATR.** On the decision bar (step 3), read the composite: if fewer than `CompositeSessions` completed non-partial Own RTH profiles exist, skip `warmup`; `comp = Composite(1, CompositeSessions)`; if `comp == null` or `comp.crossesRoll`, skip `no-composite` / `composite-crosses-roll`. `atr = DailyContext.Atr20d`; skip `warmup` if `!(atr > 0)`.
3. **Decision bar.** The closed Data1 bar whose ET close time equals `m_rthStart + FirstHourMinutes` (60; 10:30 ET on ES/NQ) is the decision bar (Cat. SW-05 "the 10:30 bar close"). If no such bar exists (missing data), no decision today (`no-decision-bar`, once). The decision is made once per day.
4. **Gap and acceptance (long).** `Session.rthOpen >= comp.vah + GapAtrLong × atr` (0.25, inclusive "≥", Cat. SW-05) **and** the decision bar's close `c > comp.vah` (strictly outside). Otherwise no setup (`no-gap` / `not-accepted`, Info once per day).
5. **Entry.** Planned entry = `c`. Compute the stop (§5), check every gate of step 6, the sizer (q ≥ 1) and `stop-beyond-entry`, then `exitPlan` and send market `SW05LE` (`m_le`) through `(entryOpen() ? m_le : null)?.Send(m_q)` on the decision bar; it fills at the next bar's open.
6. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), when `entryOpen()` is false, while a position is open (including one held from an earlier day), when the day's attempt is used, or when `Side` blocks the side (`side-off`).
7. **Attempts.** One attempt per trading day, both sides together. Consumed when the entry is sent, or by a `size-0` / `stop-beyond-entry` / `side-off` / gate skip at the entry.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = `comp.vah` (the composite edge), frozen at the decision bar; widened to `m_floorTicks` ticks from the planned entry when the distance is shorter. `SW05LS`. If the stop is not at least 1 tick below the planned entry, skip `stop-beyond-entry`. | Cat. SW-05 "the composite edge, floored" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()`; the widening uses the stored `m_floorTicks`, never `optionalCostFloor(1)` on every `widen()` as the port does (`:198–205`). A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | None. `GxConfig.TargetMode = ETargetMode.None`. | Cat. SW-05 (time exit) |
| **Time exit (`ExitMode = Time`, primary)** | `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays = HoldSessions` (1): exit at the flat-by cutoff (session end − 5 min, early-close aware) of the `HoldSessions`-th open trading date after the entry session (`_GenericExit.Strategy.CS:1238–1241`). `HoldSessions = 1` is the next session's close. **PROPOSED** (§14 item 4). | Cat. SW-05 "close of day 2"; sweep hold ∈ {1, 2} |
| **Trail (`ExitMode = AvwapTrail`, variant)** | No target; exit at market on the first closed Data1 bar, after the fill bar, whose close is strictly below the gap AVWAP (long), through `GxInvalidate = true` before `exitBar()`. The same `MaxHoldDays = HoldSessions` stays as the backstop. `GxConfig.TrailMode = ETrailMode.None`. **PROPOSED** (§14 item 5). | Cat. SW-05 "variant: trail EX-04 on the gap AVWAP" |
| **Roll while held** | GX default `RollExit = ERollExit.FlattenBeforeSplice` (`_GenericExit.Strategy.CS:79`) closes a held position before a contract splice. | GX default; SW-01 §5 |
| **Break-even** | None. `GxConfig.BreakEven = EBreakEven.Off`. | Cat. SW-05 |
| **Time stop** | Only the hold exit. `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`. | Cat. SW-05 |
| **Session flatten** | None on the entry day: held overnight (owner 2026-11-22, "keep holding overnight"). `GxConfig.FlatByHHMM = -1` (used by the hold deadline). | owner 2026-11-22 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = HoldSessions`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "SW05"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. `exitPlan` on the decision bar with planned entry = `c`. | Prog §7.1 |
| **Orders** | Entry: market `SW05LE` (`m_le`) / `SW05SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557–7572`): `SW05LS` / `SW05SS`, `SW05LT1` / `SW05ST1` (unused), `SW05LT` / `SW05ST` (unused), `SW05LX` / `SW05SX`, `SW05LF` / `SW05SF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (gap down; mirror)
| Item | Short rule |
|---|---|
| Gap | `Session.rthOpen <= comp.val − GapAtrShort × atr` (inclusive). |
| Acceptance | Decision-bar close `c < comp.val` (strictly outside). |
| Entry | Market `SW05SE` (`m_se`) on the decision bar. |
| Stop | `comp.val`, cost-floored. `SW05SS`. |
| Exit | As §5; `AvwapTrail`: exit on the first closed Data1 close strictly above the gap AVWAP. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 3`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) on the decision bar.
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "SW"; } }`. SW-05 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** One decision per day at the RTH start + 60 minutes. The 09:30–09:45 block (Prog §7.6a) is always met.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`. The decision bar is at 10:30 ET, far from the cut-off; the input is declared for the shared rule.
- **Overnight entry policy (PROPOSED, §14 item 8).** The entry is sent only on the RTH decision bar, so no Globex entry is possible.
- **Hold.** Overnight across `HoldSessions` sessions (§5). Early closes move the hold deadline (GX, early-close aware).
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks the entry; `NewsExitMinutes` (default 0 = off) through `newsWindow()` and `GxConfig.NewsExitMinutes`.
- **Holidays.** A no-RTH day has no RTH open; no decision.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol); no entry on a roll-window day; a composite across a splice gives no setup (`comp.crossesRoll`); a held position is flattened before a splice by GX.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `ExitMode` | enum `ESw05ExitMode { Time, AvwapTrail }` | Time | — | Time, AvwapTrail | Sweep axis (Cat. SW-05) | Hold exit or gap-AVWAP trail |
| `CompositeSessions` | int | 20 | sessions | 2–60; K-FL cell 10 | Fixed (Cat. SW-05) | Sessions in the composite |
| `FirstHourMinutes` | int | 60 | minutes | 30–120 | Fixed (Cat. SW-05) | Decision time after the RTH start |
| `GapAtrLong` / `GapAtrShort` | double | 0.25 | × ATR20d | ≥ 0 | Fixed (Cat. SW-05) | Minimum open distance beyond the composite edge |
| `HoldSessions` | int | 1 | trading sessions | 1–5; sweep {1, 2} | Sweep axis (Cat. SW-05) | GX `MaxHoldDays` |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
public enum ESw05ExitMode { Time, AvwapTrail }                  // default Time
```

Registered sweep = `HoldSessions` ∈ {1, 2} × `ExitMode` ∈ {Time, AvwapTrail} → 4 cells (Cat. SW-05), per side (Prog §7.9 item 12). `CompositeSessions = 10` is the K-FL control, not a sweep cell.

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `ExitMode`, `CompositeSessions`, `FirstHourMinutes`, `HoldSessions` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `SW-05`. Per-line `File.AppendAllText` through the base trace.
- `SW-05 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `CompositeSessions`, `GapAtr`, `HoldSessions`, `ExitMode`, `Side`.
- `SW-05 LEVEL day() compVah() compVal() compPoc() sessions() crossesRoll() atr20d() rthOpen()` once per session on the decision bar.
- `SW-05 SIGNAL side() time() entry() stop() hold() exitMode()` and `journalArm` / `logSignal("SW-05", …)` for every entry, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `no-composite`, `composite-crosses-roll`, `no-decision-bar`, `no-gap`, `not-accepted`, `stop-beyond-entry`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `position-open`, `unfilled`, `entry-cutoff`.
- `SW-05 EXIT reason() px() R() mfe() mae() sessionsHeld()`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. SW-05).** K-FL (10-day composite instead of 20), K-RT (random-time entries, same side, same stop and hold). **Kill:** ≤ K-RT. Report longs and shorts separately (K-DR).
- **Off-MC tests** (new `tests/Sw05Tests`, PS-25 / PS-07 layout): pure `internal static class _Sw05Rules` outside `#if !SW05_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: composite with 19 sessions → `warmup`; `crossesRoll` skip; open exactly VAH + 0.25 × ATR20d accepted; decision bar at exactly RTH start + 60; close equal to VAH not accepted; stop at the edge and floor widening; `stop-beyond-entry`; `HoldSessions` 1 and 2 deadlines; trail exit on a close strictly through the AVWAP, not on equality; unfilled market entry disarms GX; one attempt per day; no entry while a position is held from the prior day; short mirror. Source checks in `tests/SandboxCompile/Program.cs`: `PortfolioFamily`, no-cost-row Warning once, order names.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 60-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. SW-05 kill (≤ K-RT). `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_SW_05_CompositeGapAnd.Strategy.CS` in place (§14 item 9); keep `[IOGMode(IOGMode.Disabled)]`; drop `Gate`, `entryGateNeeds`, `ExitMode` (`EGxPreset`), `honorExit()`, `RestingEntry` / `sandboxBook()`, `hostGate`, `entryCutoff()`. Never add the file to `PLStudies.csproj`.
- [ ] `DevelopingSource = Own`, `OwnProfileWindow = Rth` in `Create()` and re-applied in `StartCalc` before `base.StartCalc()`; `NeedsDaily = true`, `DailyConfig.dataStream = 3`, `atrLength = 20`, `atrRestartOnRoll = false` in both; composite count and `crossesRoll` checks; `IsExist(2)` guard after `exitBar()`; RTH test by ET close time, not `IsRth()`; once-per-run `ensureFloor()`; event calendar in `Create()`; `newsWindow()`.
- [ ] Decision bar at RTH start + 60; gap and acceptance tests; market entry; stop at the edge; hold exit; trail variant with `GxInvalidate`; unfilled-entry disarm; short mirror (§4, §5, §5a).
- [ ] `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays = HoldSessions`, `GxConfig.TargetMode = ETargetMode.None`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxConfig.FlatByHHMM = -1`.
- [ ] `Side` (nested `ESide`); Long/Short pairs; `PortfolioFamily` = `"SW"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; `proposeSize` on the entry path; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Add `NoEntryMinutesBeforeFlat` (input, constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`. SW-05 moves from `cutHosts` to `cutOwn` at `:381`. `SW_05` is in `holdWindowExempt` (`tests/SandboxCompile/Program.cs:348`), which applies only to `hostGate` hosts; as an own-entry study it is not in `ownWindowExempt` (`:349`), so it must pass `NoEntryMinutesBeforeFlat`.
- [ ] `SandboxCompile` counts on `main` @ `734dac8` (counting run, 6039 checks passed): `:203` gate hosts found 79 (`>= 79`), `:233` gate hosts wired 86 (`>= 86`), `:256` resting-book `books` 33 (`>= 33`), `:381` `cutHosts` / `cutOwn` 73 / 42 (`>= 70` / `>= 35`), `:445` `sandboxBook` windows 81 (`>= 81`), `flatBy` / `gx` == 138, `:1058` `maxHold1 == 3` (A2-46, SW-05, YV-10), `:1061` `holds == 35 && byHeader == 11`, `:1317` `gateHosts` 86 (`>= 86`), `cutHosts` 73 (`>= 73`), `d2Hosts` 103 (`>= 100`). Recompute at PR time. Dropping `Gate` / `hostGate` / `entryCutoff()` removes SW-05 from `:203`, `:233`, `:1317` `gateHosts` and `cutHosts`, and moves it from `cutHosts` to `cutOwn` at `:381`. Dropping `sandboxBook()` removes it from `:445`; `:256` is unchanged (the port never sets `m_resting.On = true`). `flatBy` / `gx`: the port's `arm()` contains the literal `ESessionExit.FlatBy` in its ternary (`:218`), so it is counted; if the rebuild writes only `HoldOvernight`, both counts fall by 1 and the equality thresholds must be lowered, naming SW-05. `holds` unchanged (still HoldOvernight). Keep the header "MaxHoldDays 1 closes it …" sentence so `maxHold1` stays 3. **Threshold arithmetic:** `:445` and `:1317` `cutHosts` are exactly at threshold; the PR that takes a count below its threshold lowers it, naming the strategy. The Batch 6 rebuilds change these counts too.
- [ ] Add a dedicated SW-05 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, `DailyConfig.dataStream = 3`, composite count check, `crossesRoll`, no host exit orders, event calendar enabled, RTH test not `IsRth()`, `IsExist(2)` guard after `exitBar()`, `ensureFloor` once, `HoldOvernight`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: RTH open ≥ 0.25 × ATR20d above the 20-session Own RTH composite VAH; the first-hour close (10:30 ET) still above the VAH. Entry: market at the 10:30 bar close. Stop: composite VAH, ≥ floor. Exit: flat-by of the next session (`HoldSessions = 1`; sweep 2), variant gap-AVWAP trail. Held overnight. Short mirror below the composite VAL.

## 14. Open decisions (recommended defaults for Ettienne)

**9 open questions.** The Batch 10 scope (SW-05, VW-06, PS-21, rows 30–32) is also to be confirmed.
1. **Composite — PROPOSED: the last 20 completed Own RTH profiles (`Composite(1, 20)`), used only when 20 exist and `comp.crossesRoll` is false.** Alternative: the chart's MC session profiles. (§3, §4 step 2.)
2. **Gap threshold — PROPOSED: `Session.rthOpen >= comp.vah + 0.25 × ATR20d` (inclusive, as the catalogue's "≥"); acceptance `c > comp.vah` (strict).** Alternative: strict gap test as the port (`>`). (§4 step 4.)
3. **Decision bar — PROPOSED: the Data1 bar whose ET close equals the RTH start + 60 minutes; Data2 = 60-minute stays on the chart but is not read.** Alternative: the close of a 60-minute Data2 bar (clock-hour aligned). (§2, §4 step 3.)
4. **Hold — PROPOSED: `HoldSessions = 1` (exit at the next session's flat-by, as the port and the owner 2026-11-22 ruling), reading "close of day 2" as the close of the day after the entry day; sweep {1, 2}.** Alternative: `HoldSessions = 2` as the primary. (§5.)
5. **Trail variant — PROPOSED: `ExitMode = AvwapTrail`: exit on the first closed Data1 close strictly through the AVWAP anchored at the entry day's RTH open and continued through overnight bars, with `MaxHoldDays = HoldSessions` as backstop.** Alternative: 5-minute closes; RTH-only AVWAP. (§3, §5.)
6. **Stop — PROPOSED: the composite edge exactly (VAH long / VAL short), widened to the cost floor.** (§5.)
7. **Short side — PROPOSED: mirror below the composite VAL, `Side` default `Both`** (as the port). (§5a.)
8. **Overnight entry policy — PROPOSED: RTH decision bar only**, so no Globex entry is possible. (§7.)
9. **File — PROPOSED: rebuild in place**, keeping `sandbox/_SW_05_CompositeGapAnd.Strategy.CS` and the class name. (Current code.)

## 15. Sources
Cat. SW-05, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.49 §3–§8, §7.6a, §7.9; `specs/strategies/22-sw-01-weekly-balance-break.md`; `specs/strategies/25-a2-46-volume-gap-commitment.md`; `specs/strategies/23-a2-13-gap-avwap-from-open.md`; `/workspace/educator-notes/sandbox-studies/batch-03.md` (SW-05); the *Strategy-planning phase* Page queue row 30; code on `origin/main` @ `734dac8`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_SW_05_CompositeGapAnd.Strategy.CS`, `sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS`, `sandbox/_A2_46_VolumeGapCommitment.Strategy.CS`, `sandbox/_A2_13_GapAvwapOpen.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| RTH open ≥ 0.25 × ATR20d outside the 20-day composite VA | §4 step 4; §14 item 2 |
| First hour closes outside | §4 steps 3–4; §14 item 3 |
| Entry at the 10:30 bar close | §4 step 5 |
| Stop at the composite edge, floored | §5; §14 item 6 |
| Exit close of day 2; sweep hold {1, 2}; trail EX-04 variant | §5; §14 items 4–5 |
| K-FL (10-day composite), K-RT, kill ≤ K-RT | §10; §11 |
| GX configuration, `SandboxCompile` counts | §5; §12 |
