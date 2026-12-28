# PS-23 · Profile shape at the close → next-session tilt — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `TargetAtrLong` / `TargetAtrShort` (0.5) are multiples of ATR(20, daily), not percentages. The `ProfileMath` shape thresholds (`SHAPE_SKEW_SHARE` 0.50 and the others, `_ProfileMath.Function.CS:22–26`) are engine constants, not strategy inputs.

**Rev 1.0 (draft), Monday 28 Dec 2026 (CT).** First Batch 13 spec for PS-23 (build-order row 39 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after PS-12), written for Coder's technical review and Ettienne's §14 decisions. The Batch 13 scope (PS-23, SP-07, A2-14, rows 39–41) follows Ettienne's "275 is merged, continue with batch 13" of 2026-12-28; its scope confirmation is pending. Checked against `origin/main` @ `f5d56ca` (PR #275 merged the locked Batch 12 specs, overview rev 1.60): `specs/trading-idea-catalogue.md` (PS-23), `specs/strategies/00-programme-overview.md` rev 1.60, `specs/strategies/36-a2-30-rising-entropy-balance-break.md`, `specs/strategies/38-ps-12-trend-cluster-pullback.md` and `specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md` (structure, citation style, `SandboxCompile` checklist, HL definition), `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-23 port review) and `recheck-vs-stack.md`, and the live code (`_ProfileMath.Function.CS`, `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_23_ProfileShapeAt.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–12 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; the intra-bar order day reset → pending-stop lifecycle → `exitBar()` → unfilled-entry disarm → `!IsExist` guard → new-bar detection → setup, with the day reset before `exitBar()` and any pending-stop resend; multi-day state reset in `StartCalc`; `DailyConfig.dataStream` stated explicitly and re-applied with `NeedsDaily` before `base.StartCalc()`; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; roll exclusion through `profileCrossesRoll(prior)` / `ResetBars` with `Bars.FullSymbolData.Current`; the event calendar enabled in `Create()`; once-per-run `ensureFloor()`; an explicit RTH / ≥ 09:45 ET resend gate for a pending stop, because `entryOpen()` turns true again at 18:00 ET; the `trigger-passed` check on the first resend after a pause; closed higher-timeframe bars only; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). Rules the sources do not settle are marked **PROPOSED – owner to confirm** and listed in §14. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A P-shape close (value built high, thin tail below) can be either new buying (continuation) or short covering (exhaustion). Dalton's distinction is whether the next open accepts above the P's POC (Cat. PS-23 "Why it might work").
- **Source.** PS · Levy (P/b shapes); Keller B1; Dalton (short-covering P vs liquidation b) (Cat. PS-23).
- **Evidence.** **E** · untested · Lit: Book (Cat. PS-23).
- **Question this host answers:** do P-shape days, when the next open accepts above the P's POC, tilt the next session up (and b-shape days down)? **Test:** K-RT on next-day; compare P vs D-shape days with the same entry. **Kill:** P-day results ≤ D-day results (Cat. PS-23).
- **Frequency (est.):** 2–4 per month (Cat. PS-23).
- **Sweep (Cat. PS-23):** acceptance periods ∈ {1, 2} → 2. `AcceptPeriods` is the registered sweep axis (§8.1).
- **Needs:** F-PROF (Cat. PS-23). Readiness: buildable now on the merged base.

## 2. Instruments and timeframes
- **Markets.** ES/NQ, CL, GC; daily decision, 5-minute execution (Cat. PS-23). ES first; NQ, CL and GC as replication.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` (ADV20) and M-DAILY (ATR20d) as **Data2**, so the research chart sets `AdvDataStream = 2` (the input default stays 0 = not set, Prog §7.8.1). **PROPOSED – owner to confirm (§14 item 7):** the port's header says "Chart: Data1 = 1-minute. Data2 = 30-minute." (`:42`), but the port never reads Data2: it only checks `IsExist(2)` (`:199`), counts its "30-minute hold" on 1-minute closes at `% 30 == 0` (`:200`) and builds its 5-minute HL from the Data1 ring (`lbBar`, `:177`, `:202–203`). The rebuild builds the RTH 30-minute and 5-minute bars from closed Data1 bars, drops the unused 30-minute Data2 and its `logMissingData("Data2")` guard, and puts the daily series on Data2. Alternative: keep Data2 = 30-minute, read closed Data2 bars with `HtfClosedBar(2, …)`, and put the daily series on Data3 (`AdvDataStream = 3`).
- **Signal stream.** Prior RTH profile shape from the Own RTH profiles on Data1; 30-minute acceptance closes and 5-minute HL / LH bars built from closed Data1 bars. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`, `_VolumeProfileFuturesBase.Strategy.CS:377`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373–378`). The port gates on `IsRth()` (`:191`). A built 30-minute or 5-minute bar counts only when it is made of RTH value bars: its ET start is at or after 09:30 and its ET close is at or before the RTH value end. A bar cut short by an early close is not complete and is not counted.
- **Data.** 1m · W-M (Cat. PS-23).

## Current code on `main` (checked on `origin/main` @ `f5d56ca`)
`sandbox/_PS_23_ProfileShapeAt.Strategy.CS` (class `_PS_23_ProfileShapeAt`, base `_VolumeProfileFuturesBase`, 291 lines) is a sandbox port with later shared fixes (the #159 sizer, the flat-by cut-off, `NoEntryMinutesBeforeFlat`). It uses GX for exits (`GxOrderPrefix = "PS23"; createGxOrders();`, `:175`; `exitBar()`, `:188`) but enters through the old gate path: `Gate` / `ExitMode` inputs (`:160–161`), `hostGate` (`:259–263`), `entryCutoff()` (`:251–258`) and the resting book `sandboxBook()` (`:190`, `:271–289`). Educator review status: **bug** (`batch-02.md`): `Allows(Side, true)` and `m_restBuy = true` on shorts, and the 30-minute hold counted on 1-minute closes; `recheck-vs-stack.md:73` still listed the side bug, and the file on `main` now calls `sideAllows(Side, p)` (`:209`) and sets `m_restBuy = p` (`:212`), so the side bug is fixed, while the 1-minute hold count remains. `tests/SandboxCompile/Program.cs` pins PS-23 at `:295` (`m_restBuy` not always true), `:330–332` (warm-up guard before `arm()` / `hostGate()`) and `:1340` (`sized()` helper and `if (!sized(entry, stop)) { m_done = true; return; }`). PS-23 is in `SizerBatch2` (`:493`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Shape | Prior completed RTH profile `ProfileShape` ∈ {P, b}; D-shape days are the control (§14 item 1) | `ProfileShape(prior)` on `PriorRthProfile()` (`:192–196`) |
| Open test | RTH open strictly above the P's POC (below the b's POC) (§14 item 2) | `Session.rthOpen > prior.poc` / `< prior.poc` (`:195–196`) |
| Acceptance | `AcceptPeriods` (2) consecutive closed RTH 30-minute bars closing strictly beyond the prior POC (§14 item 3) | 1-minute closes at clock marks `:00` / `:30` counted, not consecutive, never reset (`:200–201`) |
| HL | First completed RTH 5-minute bar after acceptance whose low is strictly above the previous RTH 5-minute bar's low and strictly above the POC (§14 item 4) | 5-minute low of the last 5 Data1 bars > low of the 5 before, on `% 5 == 0` (`:201–205`) |
| Entry | Buy-stop 1 tick above the HL bar high, valid until the entry cut-off (§14 item 5) | buy-stop `PS23LE` at `hi + tick` (`:206`, `:212`), resent by `sandboxBook()` |
| Stop | Prior POC − 1 tick, widened to the cost floor (§14 item 6) | `widen(p, entry, prior.poc)` (`:207`), floor from `optionalCostFloor(1)` on the bar (`:217`) |
| Target | Prior high + 0.5 × ATR20d (b: prior low − 0.5 × ATR20d) | `prior.high + 0.5 * atr` (`:208`) |
| Exit | Flat-by 15:55 ET | GX `FlatBy` (`:235`) |
| Short side | Mirror for b, `Side` default `Both` | both sides (`:196`, `:209`) |
| Rolls | No entry on a roll-window day; prior profile across a splice skipped | `rollSkip()` (`:191`), i.e. `rollOn(1)` only |
| News | Tier-1 `EventBlackout`; `NewsExitMinutes` | calendar not enabled |
| Entry cut-off | `entryOpen()` with `NoEntryMinutesBeforeFlat` (25) | `hostGate` / `entryCutoff()` (`:251–263`) |
| PortfolioFamily | `"PS"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present (`:156`) |

### Rebuild in place (§14 item 10)
- Keep the file and class name `sandbox/_PS_23_ProfileShapeAt.Strategy.CS` / `_PS_23_ProfileShapeAt` and rebuild it in place. No derived class depends on it.
- Drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting` and the `sized()` helper; send the entry stop through `(entryOpen() ? m_le : null)?.Send(` and size with the direct 4-argument `proposeSize`. Keep the entry orders as stop orders `PS23LE` / `PS23SE`, `Contracts.UserSpecified` (`:175`).
- The pins at `:295`, `:330–332` and `:1340` name `hostGate`, `m_restBuy` and `sized()`; the rebuild PR updates or removes them, naming PS-23.

## 3. Engines
- **F-PROF (prior RTH profile and shape).** `DevelopingSource = EDevelopingSource.Own`, `OwnProfileWindow = EOwnProfileWindow.Rth` in `Create()` and re-applied in `StartCalc` (port `:175`, `:184`). `PriorRthProfile()` (`_VolumeProfileFuturesBase.Strategy.CS:551–555`) is the last completed RTH Own profile; `ProfileShape(prior)` (`_VolumeProfileBase.Strategy.CS:1164–1168`) returns `ProfileMath.Shape` (`Unknown, D, P, b, Thin, Double`, `_ProfileMath.Function.CS:19`). `ProfileMath.ProfileShape` tests Double before Thin, P and b (`_ProfileMath.Function.CS:174–187`), so a double-distribution profile is `Double`, not P or b, and is not a PS-23 day. `profileCrossesRoll(prior)` (`_VolumeProfileFuturesBase.Strategy.CS:619–626`, `ResetBars`) skips a prior profile that spans a splice.
- **RTH open.** `Session.rthOpen` (`_VolumeProfileFuturesBase.Strategy.CS:392`) is the open of the first RTH value bar (`:461`).
- **M-DAILY (ATR20d, ADV20).** `NeedsDaily = true` (port `:184`) and **`DailyConfig.dataStream = 2`** (the daily series is Data2, §2), `DailyConfig.atrLength = 20` (port `:184`; Cat. PS-23 "ATR20d") and `atrRestartOnRoll = false`, set in `Create()` and re-applied in `StartCalc` **before** `base.StartCalc()`. `DailyContext.Atr20d` (`_DailyContext.Function.CS:131`) is then the Wilder ATR(20, daily). `ThreeCap` reads ADV20 from the same daily series (`AdvDataStream = 2`).
- **30-minute and 5-minute bars.** Built from closed Data1 bars by ET clock buckets (30-minute buckets ending 10:00, 10:30, …; 5-minute buckets), completed when the Data1 bar that ends the bucket closes. Only complete RTH bars are used (§2).
- **F-SESS.** `sessionClock`, `tradingDayKey` (`_VolumeProfileFuturesBase.Strategy.CS:374`), `GlobexDate` (`:273`), `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`), `rollResetOn(1)` (`:4500`), `ResetBars` (`:4518`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`. `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`; `minutesToNews()` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:783`), `ensureFloor()` (`:767`) and `barMinutes(int ds)` (`:798`) are strategy-private helpers copied into the file.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION is not used.

## 4. Entry rules (long shown: prior P shape; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar; matching `sandbox/_PS_19_PoorHighRun.Strategy.CS:503–517`).** (0) Day reset and prior-profile read (step 1), **before** `exitBar()` and before the pending-stop lifecycle, so a stop left pending from the previous trading day is never resent on the new day's first bar. (1) Pending-stop lifecycle (§5): fill check, cancel checks, resend. (2) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (3) Unfilled-entry disarm is not needed for a resting stop; a pending stop whose GX arm is gone while flat is handled by the lifecycle. (4) New completed 30-minute and 5-minute RTH bars built from Data1 (once per Data1 bar). (5) Setup and arm.

1. **Day reset and prior profile.** On the first Data1 bar of a new trading day (`tradingDayKey`), cancel any pending stop left from the previous day (`exitDisarm()` when `GxArmed` while flat; it should not happen, §5), clear the acceptance count, the accepted flag, the HL flag, the day's attempt flag and the built-bar state. On the first closed Data1 bar with ET close strictly after 09:30 (the 09:31 bar), read `prior = PriorRthProfile()`; skip the day once when `prior == null`, `!(prior.poc > 0)` or ATR20d is NaN (`warmup`), or `profileCrossesRoll(prior)` (`prior-crosses-roll`). The prior POC, high, low and shape are frozen for the day. `StartCalc` clears the same state.
2. **Shape and open (§14 items 1, 2).** A P day: `ProfileShape(prior) == ProfileMath.Shape.P` and `Session.rthOpen > prior.poc`. A b day: `Shape.b` and `Session.rthOpen < prior.poc`. Any other day has no setup (`no-shape`, Info once). An open equal to the POC is not above it.
3. **Acceptance (§14 item 3).** On each completed RTH 30-minute bar, count consecutive closes strictly `> prior.poc` (P day); a close `<= prior.poc` resets the count. When the count reaches `AcceptPeriods` (2), acceptance is latched for the day. The 30-minute bar ending 10:00 ET is the first that can count. **PROPOSED – owner to confirm (§14 item 3):** if a completed RTH 30-minute bar closes strictly back through the POC after acceptance and before the entry fills (`c < prior.poc` for a P day), acceptance is lost for the day (`acceptance-lost`), any HL and pending stop are cancelled, and the day's attempt is not consumed unless a stop was already armed.
4. **HL (§14 item 4).** After acceptance is latched, on each completed RTH 5-minute bar that closes after the acceptance bar's close, the first bar whose low is strictly above the previous completed RTH 5-minute bar's low **and** strictly above `prior.poc` is the HL bar; store its high and low (the A2-11 HL definition, spec 35 §4 step 4). The previous 5-minute bar may be the last RTH 5-minute bar of the prior session only if it is from today; the first RTH 5-minute bar of the day has no previous RTH 5-minute bar today and cannot be an HL.
5. **Arm (§14 item 5).** Trigger = HL bar high + 1 tick. If `Bars.Close[0] >= trigger` on the HL bar's close, skip `trigger-passed` (consumes the attempt). Compute the stop and target (§5); check every gate of step 6, the sizer (q ≥ 1), `stop-beyond-entry` and `no-target`; then `exitPlan` and the first `Send` of buy-stop `PS23LE` (`m_le`) through `(entryOpen() ? m_le : null)?.Send(trigger, m_q)` in the same `CalcBar`. The pending-stop lifecycle is in §5.
6. **Gates.** No arm or send on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), before 09:45 ET (Prog §7.6a), after the entry cut-off (`entryOpen()` false), while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`).
7. **Attempts.** One attempt per trading day, both sides together. Consumed when the stop is first armed, or by a `size-0` / `stop-beyond-entry` / `no-target` / `trigger-passed` / `side-off` skip at the arm. An `event-blackout`, `news` or `entry-cutoff` block at the arm does **not** consume the attempt; the HL stays valid and the stop may be armed later while the entry window is open and the HL is not cancelled. A cancelled or expired stop does not give the attempt back.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`), replacing the inherited-style `ETradeSide Side` (`:169`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Pending-stop lifecycle** | Direct lifecycle, no `sandboxBook()`. On each closed Data1 bar while the buy-stop is pending: (a) fill check — position open → filled; (b) cancel if a completed RTH 5-minute bar makes a low strictly below the HL bar's low (`hl-broken`), if acceptance is lost (step 3), on a roll-window day (`roll-window`), or at the entry cut-off (`entry-expired`); (c) while `EventBlackout` or `newsWindow()` holds, do not resend (paused), and on the first resend after the pause cancel `trigger-passed` if `Bars.Close[0] >= trigger`; (d) otherwise resend through `(entryOpen() ? m_le : null)?.Send(trigger, m_q)`; `exitPlan` again whenever `q != m_restQty || !GxArmed`. **PROPOSED – owner to confirm (§14 item 5):** the pending stop is never carried overnight: it is cancelled at the entry cut-off of its own session, so the 18:00 ET reopening of `entryOpen()` cannot resend it. | Batch 11 NB2; PS-12 §5 |
| **Initial stop** | `prior.poc − 1 tick`, widened to `m_floorTicks` ticks from the trigger when shorter. `PS23LS`. If the stop is not at least 1 tick below the trigger, skip `stop-beyond-entry`. | Cat. PS-23 "stop below the P's POC, floored" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()`; the widening uses the stored `m_floorTicks`, never `optionalCostFloor(1)` on every bar as the port does (`:217`). A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | `prior.high + TargetAtrLong × ATR20d` (0.5). `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = target − trigger`. If the target is not strictly above the trigger, skip `no-target`. | Cat. PS-23 "target prior high + 0.5 ATR20d" |
| **Session flatten** | `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (15:55 ET, early-close aware). | Prog §7.6 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Cat. PS-23 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 0`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "PS23"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: buy-stop `PS23LE` (`m_le`) / sell-stop `PS23SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557`): `PS23LS` / `PS23SS`, `PS23LT` / `PS23ST`, `PS23LX` / `PS23SX`, `PS23LF` / `PS23SF`. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (prior b shape; mirror)
| Item | Short rule |
|---|---|
| Shape and open | `ProfileShape(prior) == Shape.b` and `Session.rthOpen < prior.poc`. |
| Acceptance | `AcceptPeriods` consecutive completed RTH 30-minute closes strictly `< prior.poc`; a close `>= prior.poc` resets the count; a later 30-minute close `> prior.poc` loses acceptance. |
| LH | First completed RTH 5-minute bar after acceptance whose high is strictly below the previous RTH 5-minute bar's high and strictly below `prior.poc`. |
| Entry | Sell-stop `PS23SE` 1 tick below the LH bar low; `trigger-passed` if `Bars.Close[0] <= trigger`. |
| Stop | `prior.poc + 1 tick`, cost-floored. `PS23SS`. |
| Target | `prior.low − TargetAtrShort × ATR20d`. `PS23ST`. |
| Pending stop | Cancelled `lh-broken` when a completed RTH 5-minute bar makes a high strictly above the LH bar's high; first resend after a pause cancels `trigger-passed` if `Bars.Close[0] <= trigger`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (`_PortSize.FixedContractsDefault`, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 2`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5). The stop always exists, so `_PortSize.Propose`'s missing-stop rejection (`_PortMM.Function.CS:818`) does not arise.
- **Size** q = `proposeSize(side, trigger, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) at the arm and on each pending bar. PS-23 is in `SizerBatch2` (`tests/SandboxCompile/Program.cs:493`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-23 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Acceptance, HL and entries in RTH; entries from 09:45 ET until the entry cut-off.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks the arm and pauses a pending stop; `NewsExitMinutes` (default 0 = off) through `newsWindow()` and `GxConfig.NewsExitMinutes`.
- **Holidays.** `PriorRthProfile()` is the last completed RTH profile, so after a no-RTH date it is the last RTH session before it. Early closes move the RTH value end, the flat-by and the entry cut-off; a 30-minute or 5-minute bar cut short by an early close is not counted.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol); no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); a prior profile across a splice is skipped (`prior-crosses-roll`, `profileCrossesRoll(prior)`); a pending stop is cancelled on `rollResetOn(1)`.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `AcceptPeriods` | int | 2 | consecutive RTH 30-minute closes | 1–2; sweep {1, 2} | Sweep axis (Cat. PS-23) | Acceptance beyond the prior POC |
| `TargetAtrLong` / `TargetAtrShort` | double | 0.5 | × ATR(20, daily) | > 0 | Fixed (Cat. PS-23) | Target beyond the prior high / low |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
```

The D-shape control runs offline with the same rules (§14 item 9). `Gate` and `ExitMode` are dropped.

### 8.2 Long / Short input pairs
Every numeric input that shapes a stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `AcceptPeriods` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `PS-23`. Per-line `File.AppendAllText` through the base trace.
- `PS-23 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `AcceptPeriods`, `Side`.
- `PS-23 SHAPE day() shape() poc() high() low() rthOpen() setup(P/b/none)` once per trading day.
- `PS-23 ACCEPT time() close() count()` and `PS-23 HL time() low() high() trigger()` (Journal, on change).
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `no-shape`, `prior-crosses-roll`, `acceptance-lost`, `hl-broken`, `trigger-passed`, `stop-beyond-entry`, `no-target`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `position-open`, `entry-cutoff`, `entry-expired`.
- `PS-23 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`). Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()` (port `:184`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-23).** K-RT on next-day; compare P vs D-shape days with the same entry (D-shape day: `Shape.D`, open above the POC, same acceptance, HL, stop and target rules). **Kill:** P-day results ≤ D-day results. Report longs (P) and shorts (b) separately (K-DR).
- **Off-MC tests** (new `tests/PS23Tests`, PS-25 / PS-07 layout): pure `internal static class _Ps23Rules` outside `#if !PS23_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: P with open above POC; open equal to POC → no setup; Double shape → no setup; two consecutive 30-minute closes above POC; non-consecutive reset; close equal to POC resets; 1-minute close at :30 is not a 30-minute close; acceptance lost on a later 30-minute close below POC; HL after acceptance only; HL low equal to prior low → not HL; HL low at or below POC → not HL; buy-stop 1 tick above HL high; close already at trigger → `trigger-passed`; HL broken cancels; stop POC − 1 tick and floor widening; target prior high + 0.5 ATR20d; target not above trigger → `no-target`; pending stop cancelled at the cut-off and not resent at 18:00; pause on blackout and `trigger-passed` on resume; prior profile across a roll; 5-minute bar spanning 09:30 not counted; early-close truncated bar not counted; event-blackout / news block keeps the attempt; day reset and `StartCalc` reset; short mirror.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + daily (Data2, `AdvDataStream = 2`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-23 kill (P-day results ≤ D-day results). `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_23_ProfileShapeAt.Strategy.CS` in place (§14 item 10); keep `[IOGMode(IOGMode.Disabled)]` and the GX exits; drop `Gate`, `ExitMode`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting`, `sized()`. Never add the file to `PLStudies.csproj`.
- [ ] `NeedsDaily = true`, `DailyConfig.dataStream = 2`, `atrLength = 20`, `atrRestartOnRoll = false` in `Create()` and re-applied in `StartCalc` before `base.StartCalc()`; build 30-minute and 5-minute RTH bars from Data1; drop the unused Data2 guard; header §8: "Chart: Data1 = 1-minute. Data2 = 1-day (daily ATR20 and ADV20, AdvDataStream).", replacing "Data2 = 30-minute" (`:42`) and "Further series: Not applicable" (`:45`); RTH test by ET close time, not `IsRth()`; once-per-run `ensureFloor()`; event calendar in `Create()`; `newsWindow()`.
- [ ] Shape and open test, 30-minute acceptance, HL, buy-stop entry, pending-stop lifecycle, stop, target, short mirror (§3–§5a).
- [ ] `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`.
- [ ] `Side` (nested `ESide`); Long/Short pairs; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`; `prior-crosses-roll` via `profileCrossesRoll(prior)`.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; `proposeSize` on the entry path; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Add `NoEntryMinutesBeforeFlat` (input, constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- [ ] `SandboxCompile` counts on `main` @ `f5d56ca` (counting run, 6073 checks passed): `:203` gate hosts found 78 (`>= 78`), `:233` gate hosts wired 85 (`>= 85`), `:256` resting-book `books` 32 (`>= 32`), `:384` `cutHosts` / `cutOwn` 72 / 42 (`>= 70` / `>= 35`), `:448` `sandboxBook` windows 80 (`>= 80`), `:985–986` `flatBy` / `gx` == 138, `:989` `mf` 11 (`>= 11`), `:1058` `maxHold1 == 3`, `:1061` `holds == 35 && byHeader == 11`, `:1321` `gateHosts` 85, `cutHosts` 72, `d2Hosts` 103 (`>= 100`). Recompute at PR time. **PS-23 effect:** the port carries `hostGate` / `entryCutoff()`, `sandboxBook()` (with `m_resting.On = true`, `:212`) and `logMissingData("Data2")` (`:199`). Moving to the own-entry `entryOpen()` pattern lowers `:203`, `:233`, `:384` `cutHosts`, `:1321` `gateHosts` and `cutHosts` by 1 each and raises `cutOwn` by 1 (42 → 43). Dropping `sandboxBook()` lowers `:256` and `:448` by 1 each. Dropping the unused Data2 guard (§14 item 7) lowers `d2Hosts` by 1 (103 → 102). The port already selects `ESessionExit.FlatBy` (`:235`), so `flatBy` / `gx` stay 138; `mf` and `holds` unchanged. **Exactly at their floors on `f5d56ca`:** `:203` (78), `:233` (85), `:256` (32), `:448` (80), `:989` `mf` (11), `:1321` `gateHosts` (85) and `cutHosts` (72). The PS-23 rebuild PR lowers each floor it crosses, naming PS-23. Earlier rebuilds still to land will shift these counts, so recompute on the `main` of the day.
- [ ] Update the PS-23 pins at `tests/SandboxCompile/Program.cs:295`, `:330–332` and `:1340` in the same PR, naming PS-23.
- [ ] Add a dedicated PS-23 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, order names, `DailyConfig.dataStream = 2`, no `hostGate`, no `sandboxBook`, pending stop cancelled at the cut-off, event calendar enabled, RTH test not `IsRth()`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: prior completed RTH profile shape P (b mirror) and RTH open above (below) its POC. Acceptance: 2 consecutive RTH 30-minute closes beyond the prior POC. Entry: first later 5-minute HL; buy-stop 1 tick above the HL bar high. Stop: prior POC − 1 tick, ≥ floor. Target: prior high + 0.5 × ATR20d. Flat 15:55 ET. Short mirror.

## 14. Open decisions (owner to confirm)

**10 open questions.** Each item has a recommended default; none is locked yet.
1. **Shape — PROPOSED – owner to confirm: `ProfileShape(PriorRthProfile())` of the last completed RTH session; P for longs, b for shorts; `Double`, `Thin`, `D` and `Unknown` are no-setup days.** (§3, §4 step 2.)
2. **Open test — PROPOSED – owner to confirm: `Session.rthOpen` strictly above the P's POC (strictly below the b's POC).** (§4 step 2.)
3. **Acceptance — PROPOSED – owner to confirm: `AcceptPeriods` = 2 consecutive completed RTH 30-minute closes strictly beyond the prior POC (sweep {1, 2}); a later 30-minute close strictly back through the POC before the fill loses acceptance for the day without consuming the attempt.** Alternative: the port's count of 1-minute closes at :00 / :30, never reset. (§4 step 3.)
4. **HL — PROPOSED – owner to confirm: the first completed RTH 5-minute bar after acceptance whose low is strictly above the previous RTH 5-minute bar's low and strictly above the POC (A2-11 definition); cancelled when a later 5-minute bar makes a lower low.** (§4 step 4, §5.)
5. **Entry — PROPOSED – owner to confirm: buy-stop 1 tick above the HL bar high (port), valid until the session's entry cut-off, never carried overnight; `trigger-passed` at the arm and on the first resend after a blackout / news pause.** Alternative: market on the HL bar's close. (§4 step 5, §5.)
6. **Stop and target — PROPOSED – owner to confirm: stop prior POC − 1 tick, widened to the cost floor; target prior high + 0.5 × ATR20d.** Alternative: stop exactly at the POC (port). (§5.)
7. **Data layout — PROPOSED – owner to confirm: build the 30-minute and 5-minute bars from Data1, drop the unused 30-minute Data2, daily series on Data2, `AdvDataStream = 2`.** Alternative: keep Data2 = 30-minute and put the daily series on Data3. (§2.)
8. **Short side — PROPOSED – owner to confirm: mechanical mirror for b, `Side` default `Both`.** (§5a.)
9. **Controls — PROPOSED – owner to confirm: D-shape days with the same entry run offline (K-RT and P vs D).** (§10.)
10. **File — PROPOSED – owner to confirm: rebuild in place**, keeping `sandbox/_PS_23_ProfileShapeAt.Strategy.CS` and the class name. (Current code.)

## 15. Sources
Cat. PS-23; `specs/strategies/00-programme-overview.md` rev 1.60 §3–§8, §7.6a, §7.9; `specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md`; `specs/strategies/36-a2-30-rising-entropy-balance-break.md`; `specs/strategies/38-ps-12-trend-cluster-pullback.md`; `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-23); `/workspace/educator-notes/sandbox-studies/recheck-vs-stack.md`; the *Strategy-planning phase* Page queue row 39; code on `origin/main` @ `f5d56ca`: `_ProfileMath.Function.CS`, `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_23_ProfileShapeAt.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Prior RTH shape P / b; open beyond the POC | §4 step 2; §14 items 1–2 |
| 2 consecutive 30-minute closes beyond the POC | §4 step 3; §14 item 3 |
| First later 5-minute HL; buy-stop 1 tick above | §4 steps 4–5; §14 items 4–5 |
| Stop below the POC, floored; target prior high + 0.5 ATR20d | §5; §14 item 6 |
| Controls: D-shape days, K-RT | §10; §14 item 9 |
| `SandboxCompile` counts | §12 |
