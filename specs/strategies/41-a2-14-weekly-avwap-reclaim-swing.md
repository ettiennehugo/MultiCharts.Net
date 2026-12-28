# A2-14 · Weekly AVWAP reclaim swing — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `StopAtrBuffer` (0.1) is a multiple of ATR(20, daily) and `TargetR` (2.0) is an R multiple; neither is a percentage.

**Rev 1.0 (draft), Monday 28 Dec 2026 (CT).** First Batch 13 spec for A2-14 (build-order row 41 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after SP-07), written for Coder's technical review and Ettienne's §14 decisions. The Batch 13 scope (PS-23, SP-07, A2-14, rows 39–41) follows Ettienne's "275 is merged, continue with batch 13" of 2026-12-28; its scope confirmation is pending. Checked against `origin/main` @ `f5d56ca` (PR #275 merged the locked Batch 12 specs, overview rev 1.60): `specs/trading-idea-catalogue.md` (A2-14), `specs/strategies/00-programme-overview.md` rev 1.60, `specs/strategies/30-sw-05-composite-gap-and-go.md` (GX overnight hold), `specs/strategies/39-ps-23-profile-shape-next-session-tilt.md`, `specs/strategies/40-sp-07-failed-failure-balance-rebreak.md` (structure, citation style, `SandboxCompile` checklist), `/workspace/educator-notes/sandbox-studies/batch-00.md` (A2-14 port review) and `recheck-vs-stack.md`, `results/sandbox/slot-results.csv` (A2-14 native runs), and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_VpVwapEngine.Function.CS`, `_AvwapManager.Function.CS`, `_PortMM.Function.CS`, `sandbox/_A2_14_WeeklyAvwapReclaim.Strategy.CS`, `sandbox/_AV_01_SwingHighAVWAP.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–12 review lessons are built in (the intra-bar order day change → daily close → `exitBar()` → unfilled-entry disarm → entry; multi-day state reset in `StartCalc`; `DailyConfig.dataStream` stated explicitly and re-applied with `NeedsDaily` before `base.StartCalc()`; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; explicit GX fields; `IsRollWindow(day) || rollOn(1)`; roll exclusion through `ResetBars` with `Bars.FullSymbolData.Current`; the event calendar enabled in `Create()`; once-per-run `ensureFloor()`; `GxInvalidate` cleared when flat; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). A2-14 enters at market at the RTH open, so no resting-stop `trigger-passed` guard applies. Rules the sources do not settle are marked **PROPOSED – owner to confirm** and listed in §14. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** After ≥ 2 daily closes below the week's AVWAP, a close back above it puts the week's average buyer back in profit while the 20-day trend is up, a "failed dip" of the weekly cohort (Cat. A2-14 "Why it might work").
- **Source.** AV/SW · Shannon (the week's AVWAP defines short-term swing control), via A2 (Cat. A2-14).
- **Evidence.** **E** · untested; the Telonics weekly anchor is null as a bounce level · Lit: Practitioner · original A2 grade: C (Cat. A2-14).
- **Rules (Cat. A2-14):** daily close below the week-open AVWAP for ≥ 2 days, then a close back above, with 20-day SMA slope > 0 → buy at the next RTH open. Stop: lowest low of the below days − 0.1 × ATRd. Target: 2 R, or a daily close back below; time stop 7 sessions.
- **Frequency (est.):** 1–2 per month (Cat. A2-14).
- **Sweep (Cat. A2-14):** days below ∈ {2, 3} → 2. `DaysBelow` is the registered sweep axis (§8.1).
- **Needs:** ✓ M-AVWAP (`WeekOpen` anchor) or F-VWAP `EVwapType.Week`; ✓ M-DAILY (Cat. A2-14).
- **Test (Cat. A2-14):** A2's controls: an unweighted weekly-average reclaim and a 5-day-SMA reclaim; K-DR. **Kill (A2):** generic criteria plus the control.

## 2. Instruments and timeframes
- **Markets.** MES/MNQ (then GC/ZN as drift controls); daily (Cat. A2-14). MES first; MNQ as replication.
- **Chart layout.** Data1 = @MES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` (ADV20) and M-DAILY (ATR20d) as **Data2**, so the research chart sets `AdvDataStream = 2` (the input default stays 0 = not set, Prog §7.8.1). The port builds its daily bars from Data1 by Globex trading date (header `:42`, pinned `tests/SandboxCompile/Program.cs:284`), and no Data2 is used. **PROPOSED – owner to confirm (§14 item 8):** keep Data1 = 1-minute with daily bars built from it, daily series on Data2.
- **Signal stream.** Daily closes, lows and the week-open AVWAP from Data1. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Daily bar.** One daily bar per Globex trading date: low = the lowest Data1 low of the trading date (overnight included, as the port `:211–213`), close = the last Data1 close of the trading date. The daily rules run once, on the first Data1 bar of the next trading date (`dailyClose`, port `:210`, `:222`). A no-RTH holiday session (`IsNoRthDay(m_day)`, port `:228`) is not a daily close, a held day or a signal (pinned `:913`).
- **Data.** daily · W-D primary (Cat. A2-14); the W-M part is a robustness re-run.

## Current code on `main` (checked on `origin/main` @ `f5d56ca`)
`sandbox/_A2_14_WeeklyAvwapReclaim.Strategy.CS` (class `_A2_14_WeeklyAvwapReclaim`, base `_VolumeProfileFuturesBase`, 297 lines) is a sandbox port with later shared fixes (daily bars built from Data1, holiday sessions skipped, `m_closes.Clear()` in `StartCalc`, the RTH-open entry of Coder 2026-11-23, the #159 sizer). It does **not** use GX: exits are the host's own orders `A214LX`, `A214LS`, `A214LT` (`:166–167`, `:184–186`), and the header still says exits are "sent only from sendExits" (`:59`, `:67`) although no `sendExits` exists. It is long only, has no `NoEntryMinutesBeforeFlat`, and is listed in `overnightOwn` (`tests/SandboxCompile/Program.cs:345`), so it is exempt from the own-entry cut-off checks. Pins: `:279` (`m_closes.Clear()` in `StartCalc`), `:283` (no `m_le.Send(` in `dailyClose`; `openEntry` waits for `et.TimeOfDay < m_rthStart`), `:284` (header chart line), `:285` (`m_held++` in `dailyClose`, not in `CalcBar`), `:913` (holiday session not a daily close). A2-14 is in `SizerBatch1` (`:484`). Native runs (`results/sandbox/slot-results.csv`): @MES 2023-01-02 to 2024-12-31, 22 trades, net 677.5, PF 1.38 (PR #155).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Setup | ≥ `DaysBelow` (2) daily closes strictly below the week-open AVWAP, then a daily close strictly above it (§14 item 2) | same (`:243–245`) |
| Trend | 20-day SMA of daily closes above the previous day's SMA (§14 item 3) | `slopeUp()`, 21 closes (`:289–295`) |
| Entry | Market at the next RTH open (§14 item 4) | `openEntry`, sent on the bar stamped 09:30 ET (`:259–287`) |
| Stop | Lowest low of the below days − 0.1 × ATR20d, widened to the cost floor (§14 item 5) | `m_lowBelow - 0.1 * atr` (`:248`), floor on the bar (`:249–250`) |
| Target | 2 R from the planned entry (§14 item 5) | `px + 2 * (px - m_stop)` at the open (`:284`) |
| Exit | Daily close back below the weekly AVWAP; time stop 7 sessions (§14 item 6) | host market `A214LX` (`:239`) |
| Hold | Overnight, GX `HoldOvernight` | host orders, no flat-by |
| Side | Long only (§14 item 7) | long only |
| Rolls | No entry on a roll-window day; flatten before a splice while held (§14 item 9) | `m_dRoll` skips the signal (`:214`, `:242`) |
| News | Tier-1 `EventBlackout` at the RTH-open entry | calendar not enabled |
| PortfolioFamily | `"A2"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present (`:153`) |

### Rebuild in place (§14 item 10)
- Keep the file and class name `sandbox/_A2_14_WeeklyAvwapReclaim.Strategy.CS` / `_A2_14_WeeklyAvwapReclaim` and rebuild it in place. No derived class depends on it.
- Move the exits to the embedded GX: add `GxOrderPrefix = "A214"; createGxOrders();` in `Create()` and call `exitBar()`; drop the host exit orders `m_lx`, `m_lxStp`, `m_lxLmt` (`:166–167`, `:184–186`).
- Keep `m_closes.Clear()` in `StartCalc` (`:197`), the `dailyClose` / `openEntry` split and the RTH-open wait (`:283`), the header chart line (`:284`), the once-per-day counts (`:285`) and the `IsNoRthDay(m_day)` holiday test (`:228`, `:913`), or update those checks in the same PR, naming A2-14. Keep `A2_14` in `overnightOwn` (`:345`).
- The port validates `DaysBelow` with `Enum.IsDefined(typeof(EDaysBelow), DaysBelow)` (`:194`). `Enum.IsDefined` on the strategy's own nested enum is not an API enum parse, but the rebuild may replace it with an explicit member test; either is acceptable.

## 3. Engines
- **Week-open AVWAP.** `Vwap1Type = EVwapType.Week`, `Vwap1DataStream = 1` (port `:196`); `CurrentVwap1` (`_VolumeProfileBase.Strategy.CS:1832`) is the running week VWAP of Data1, reset at the first bar whose trading date is in a new Monday-start week (`_VpVwapEngine.Function.CS:133–150`; `_AvwapCalendar.PeriodKey`, `_AvwapManager.Function.CS:36–41`). `VwapConfig.resetPeriodSlotsOnRoll` defaults to false (`_VolumeProfileBase.Strategy.CS:3238`), so the week VWAP does not reset at a roll; the roll rules in §7 handle splices instead. The value latched at the daily close is the AVWAP at the last Data1 bar of that trading date (port `:214`).
- **M-DAILY (ATR20d, ADV20).** `NeedsDaily = true` (port `:195`) and **`DailyConfig.dataStream = 2`** (the daily series is Data2, §2), `DailyConfig.atrLength = 20` (Cat. A2-14 "ATRd") and `atrRestartOnRoll = false`, set in `Create()` and re-applied in `StartCalc` **before** `base.StartCalc()`. `DailyContext.Atr20d` (`_DailyContext.Function.CS:131`) is the Wilder ATR(20, daily). `ThreeCap` reads ADV20 from the same daily series (`AdvDataStream = 2`).
- **20-day SMA.** From the stored daily closes `m_closes` (port `:241`), newest first; slope up when the mean of the latest 20 closes is strictly greater than the mean of the 20 closes ending one day earlier (port `:289–295`); fewer than 21 closes → `warmup`.
- **F-SESS.** `tradingDayKey` (`_VolumeProfileFuturesBase.Strategy.CS:374`), `GlobexDate` (`:273`), `IsNoRthDay`, `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`), `rollResetOn(1)` (`:4500`), `ResetBars` (`:4518`).
- **M-EVENT** for the tier-1 blackout. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`. `minutesToNews()` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:783`), `ensureFloor()` (`:767`) and `barMinutes(int ds)` (`:798`) are strategy-private helpers copied into the file.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION is not used.

## 4. Entry rules (long only)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar).** (0) Trading-date change: on the first Data1 bar of a new Globex date, run `dailyClose` for the completed date (step 2), then start the new daily bar. (1) Update the running daily low, close and week AVWAP; latch `rollResetOn(1)` for the day. (2) Set `GxMinutesToNews = minutesToNews()`; if flat, set `GxInvalidate = false` (the host clears it when flat, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:823`); set `GxInvalidate = true` for a pending roll flatten or back-below exit that GX must take at market (§5); run `exitBar()`. (3) Unfilled-entry disarm: a market entry sent on the previous bar that did not fill → `exitDisarm()` when `GxArmed` while flat, logged `unfilled`. (4) Pending RTH-open entry (`openEntry`, step 4).

1. **Daily close (§14 item 2).** In `dailyClose`, skip a no-RTH date. If in a trade, count the held session and test the back-below exit (§5). Store the close. If flat and the completed date had no roll (`m_dRoll` false): if `close < vwap`, increment the below count and track the lowest low of the below days; if `close > vwap` and the below count is ≥ `DaysBelow` (2; `Three` = 3), the day is a reclaim candidate; a close equal to the AVWAP is neither below nor a reclaim and resets the below count. A reclaim candidate also needs the slope test (step 3).
2. **Trend (§14 item 3).** `slopeUp()`: the 20-day SMA strictly above the previous day's SMA. Otherwise no signal (`trend-down`), and the below count resets.
3. **Signal.** On a reclaim candidate with slope up: stop = lowest low of the below days − `StopAtrBuffer` × ATR20d (0.1), widened to the cost floor from the signal close; if the signal close is not above the stop, skip `stop-beyond-entry`. Arm the pending entry for the next trading date. Reset the below count.
4. **Entry at the next RTH open (§14 item 4).** As the port (`:259–287`, pinned `:283`): the pending entry belongs to the next trading date; if that date is a no-RTH date or passes without an RTH open, drop it (`no-rth-open`). Wait while the bar is in the evening or overnight session (`et.TimeOfDay < m_rthStart` on the trading date). On the Data1 bar stamped 09:30 ET, planned entry = `Bars.Close[0]` (the pre-open price). Skip `stop-beyond-entry` if it is at or below the stop; skip `roll-window` on a roll-window day (`IsRollWindow(day) || rollOn(1)`); skip `event-blackout` during `EventBlackout`. Target = planned entry + `TargetR` × (planned entry − stop). Size q; then `exitPlan` and send market `A214LE` (`m_le`) with q; it fills at the next bar's open, the first RTH bar (09:31). The stop and target are frozen from the signal; the target uses the planned entry at the open.
5. **Attempts.** One pending entry at a time; a new signal while a trade is open is ignored. A skipped RTH-open entry ends that signal.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Lowest low of the below days − `StopAtrBuffer` × ATR20d (0.1), widened to `m_floorTicks` ticks from the planned entry when shorter. `A214LS`. | Cat. A2-14 "lowest low of the below days − 0.1 × ATRd" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()`; the widening uses the stored `m_floorTicks`, never `optionalCostFloor(1)` on every bar as the port does (`:249`). A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | `TargetR` × R (2.0) above the planned entry, R = planned entry − widened stop. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = target − plannedEntry`. | Cat. A2-14 "Target: 2 R" |
| **Back-below exit** | On a daily close strictly below the weekly AVWAP while in the trade, set `GxInvalidate = true` before the next `exitBar()` (the first bar of the next trading date), which exits at market (`INVALIDATE`). **PROPOSED – owner to confirm (§14 item 6):** the exit fills at the next trading date's first bar (the 18:00 ET Globex reopen), as the port's `A214LX` does (`:239`). | Cat. A2-14 "or a daily close back below" |
| **Time stop** | **PROPOSED – owner to confirm (§14 item 6):** 7 sessions counting the entry session, i.e. `GxConfig.MaxHoldDays = 6`: GX exits at the flat-by cutoff of the 6th open trading date after the entry session (`HoldDeadline`, `_GenericExit.Strategy.CS:1238–1261`), which is the close of the 7th session counting the entry day, matching the port's `m_held >= 7` (`:237–239`). Alternative: `MaxHoldDays = 7`. | Cat. A2-14 "time stop 7 sessions" |
| **Session** | `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.FlatByHHMM = -1`. Overnight and weekend holds are intended (`recheck-vs-stack.md:37`). | Cat. A2-14 |
| **Roll flatten** | While in a trade, on `rollResetOn(1)`, set `GxInvalidate = true` before `exitBar()` so the position is closed before it is held across the splice (as AV-01, header `:66`). | Cat. A2-14 "multi-day levels reset at rolls" |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Cat. A2-14 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 6`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = 0`, all set explicitly. `GxOrderPrefix = "A214"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: market `A214LE` (`m_le`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557`): `A214LS`, `A214LT`, `A214LX`, `A214LF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (`_PortSize.FixedContractsDefault`, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 2`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5). The stop always exists, so `_PortSize.Propose`'s missing-stop rejection (`_PortMM.Function.CS:818`) does not arise.
- **Size** q = `proposeSize(1, plannedEntry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) at the RTH-open entry (port `:278`). A2-14 is in `SizerBatch1` (`tests/SandboxCompile/Program.cs:484`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "A2"; } }`. A2-14 never adds.

## 7. Session, news, holiday and roll handling
- **Entry time.** Only at the next RTH open (the bar stamped 09:30 ET), never at the Globex reopen (pinned `:283`).
- **Entry cut-off.** A2-14 holds overnight and is in `overnightOwn` (`tests/SandboxCompile/Program.cs:345`); the entry is at 09:30 ET, far from the flat-by cut-off. Keep `A2_14` in `overnightOwn`.
- **News.** Tier-1 `EventBlackout` −2/+10 min at the RTH-open entry skips that entry (`event-blackout`).
- **Holidays.** A no-RTH holiday session is not a daily close, a held day or a signal (port `:228`); a pending entry for a no-RTH date is dropped (`no-rth-open`).
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol). A completed date with a roll (`rollResetOn(1)` seen that date) gives no signal. **PROPOSED – owner to confirm (§14 item 9):** a reclaim whose below days and reclaim day span a splice (`ResetBars` entry between the first below day's first bar, recorded as `Bars.FullSymbolData.Current`, and the current bar) is skipped `setup-crosses-roll`; no entry on a roll-window day; an open trade is flattened on `rollResetOn(1)` (§5).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `DaysBelow` | enum `EDaysBelow { Two, Three }` (port `:156`) | Two | daily closes | Two, Three; sweep both | Sweep axis (Cat. A2-14) | Minimum daily closes below the weekly AVWAP before the reclaim |
| `StopAtrBuffer` | double | 0.1 | × ATR(20, daily) | ≥ 0 | Fixed (Cat. A2-14) | Stop distance below the lowest low of the below days |
| `TargetR` | double | 2.0 | × R | > 0 | Fixed (Cat. A2-14) | Target distance in R |
| `MaxHoldSessions` | int | 6 | GX `MaxHoldDays` (sessions after the entry session) | ≥ 1 | Fixed (§14 item 6) | Time stop |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

The controls (unweighted weekly-average reclaim; 5-day-SMA reclaim) run offline (§10, §14 item 9). No `Side` input: long only (§14 item 7).

### 8.2 Long / Short input pairs
Not applicable: long only (§14 item 7).

## 9. Logging
Prog §8, prefix `A2-14`. Per-line `File.AppendAllText` through the base trace.
- `A2-14 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `DaysBelow`, `MaxHoldSessions`.
- `A2-14 DAILY date() close() wvwap() below() smaSlope()` once per completed trading date (Journal).
- `A2-14 SIGNAL date() close() stop() pendingNextOpen` and `A2-14 ENTRY time() px() stop() target() q()`.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `trend-down`, `stop-beyond-entry`, `no-rth-open`, `roll-window`, `setup-crosses-roll`, `event-blackout`, `size-0`, `position-open`, `unfilled`.
- `A2-14 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`). Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()` (port `:197`).

## 10. Test plan
- **Windows.** W-D primary (Prog §5.2); W-M robustness; holdout unseen.
- **Test (Cat. A2-14).** A2's controls: an unweighted weekly-average reclaim (same anchor and reset, equal bar weights) and a 5-day-SMA reclaim, with the same stop, target and exits; K-DR. **Kill:** generic criteria plus no lift over the controls. GC/ZN as drift controls.
- **Off-MC tests** (new `tests/A214Tests`, PS-25 / PS-07 layout): pure `internal static class _A214Rules` outside `#if !A214_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: 2 closes below then close above → signal; 1 close below → no signal; `DaysBelow = Three`; close equal to AVWAP resets; slope down → `trend-down`; fewer than 21 closes → `warmup`; lowest low of below days; stop buffer 0.1 ATR; floor widening; entry only on the 09:30 bar; pre-open price at or below stop → skip; no-RTH date drops the pending entry; holiday session not a daily close; target 2 R from planned entry; daily close below AVWAP sets `GxInvalidate`; `MaxHoldDays = 6` exits at the 7th session's flat-by; roll date no signal; setup across a splice skipped; roll flatten while held; unfilled market entry disarms GX; `StartCalc` clears `m_closes`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @MES 1-minute (24h) + daily (Data2, `AdvDataStream = 2`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. A2-14 kill (generic criteria plus the control) and the A2 generic kill. `catalogue-default`.

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_A2_14_WeeklyAvwapReclaim.Strategy.CS` in place (§14 item 10); keep `[IOGMode(IOGMode.Disabled)]`; move exits to GX (`GxOrderPrefix = "A214"; createGxOrders();`, `exitBar()`); drop the host exit orders. Never add the file to `PLStudies.csproj`.
- [ ] `NeedsDaily = true`, `DailyConfig.dataStream = 2`, `atrLength = 20`, `atrRestartOnRoll = false` in `Create()` and re-applied in `StartCalc` before `base.StartCalc()`; keep `Vwap1Type = EVwapType.Week`; keep the header §8 chart line "Chart: Data1 = 1-minute (owner rule). The daily swing builds its daily bars" (`:42`, pinned `:284`) and add Data2 = 1-day; once-per-run `ensureFloor()`; event calendar in `Create()`.
- [ ] Daily close, below count, reclaim, slope, pending RTH-open entry, stop, target, back-below exit, time stop, roll flatten (§3–§5).
- [ ] `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays = MaxHoldSessions` (6), `GxConfig.TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxInvalidate = false` when flat.
- [ ] `PortfolioFamily` = `"A2"`; roll rules (§7); keep `m_closes.Clear()` in `StartCalc`, `dailyClose` / `openEntry`, once-per-day counts and the `IsNoRthDay(m_day)` test.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; `proposeSize` on the entry path; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] `SandboxCompile` counts on `main` @ `f5d56ca` (counting run, 6073 checks passed): `:203` 78, `:233` 85, `:256` 32, `:384` `cutHosts` / `cutOwn` 72 / 42, `:448` 80, `:985–986` `flatBy` / `gx` == 138, `:989` `mf` 11, `:1058` `maxHold1 == 3`, `:1061` `holds == 35 && byHeader == 11`, `:1321` `gateHosts` 85, `cutHosts` 72, `d2Hosts` 103. Recompute at PR time. **A2-14 effect:** no `hostGate` / `entryCutoff()`, no `sandboxBook()`, no `logMissingData(`, so `:203`, `:233`, `:256`, `:384`, `:448`, `:1321` and `d2Hosts` are unchanged; it stays in `overnightOwn`. The port has no `ESessionExit.FlatBy` literal, and the rebuild selects `HoldOvernight`, so `flatBy` / `gx` stay 138; `mf` unchanged. **Holds:** the rebuild sets `GxConfig.SessionExit = ESessionExit.HoldOvernight;` unconditionally, so `HoldChecks` (`:1016–1061`) counts A2-14: `holds` 35 → **36**. It is approved only if the header §13 exit line says "Hold up to N sessions" or "MaxHoldDays is N" with N ≥ 2 (`:1019`); write "Hold up to 7 sessions (MaxHoldDays is 6 …)", so `byHeader` 11 → **12**, and the rebuild PR raises `:1061` to `holds == 36 && byHeader == 12`, naming A2-14. `maxHold1` unchanged.
- [ ] Add a dedicated A2-14 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, order names, `DailyConfig.dataStream = 2`, `HoldOvernight`, no host exit orders, RTH-open entry, event calendar enabled).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Setup: ≥ 2 daily closes below the week-open AVWAP, then a daily close back above, with the 20-day SMA rising. Entry: market at the next RTH open. Stop: lowest low of the below days − 0.1 × ATR20d, ≥ floor. Target: 2 R. Exit on a daily close back below the weekly AVWAP. Hold up to 7 sessions (MaxHoldDays is 6 sessions after the entry session). Long only.

## 14. Open decisions (owner to confirm)

**10 open questions.** Each item has a recommended default; none is locked yet.
1. **Daily bars — PROPOSED – owner to confirm: daily bars built from Data1 by Globex trading date (low = day low, close = last 1-minute close), rules run once on the first bar of the next trading date; no-RTH holiday sessions not counted.** (§2.)
2. **Setup — PROPOSED – owner to confirm: `DaysBelow` = 2 (sweep 3) consecutive daily closes strictly below the week-open AVWAP, then a daily close strictly above it; a close equal to the AVWAP resets the count.** Alternative: non-consecutive count of closes below since the last reclaim. (§4 step 1.)
3. **Trend — PROPOSED – owner to confirm: 20-day SMA of daily closes strictly above the previous day's SMA (port).** (§4 step 2.)
4. **Entry — PROPOSED – owner to confirm: market order sent on the bar stamped 09:30 ET of the next trading date, filling on the first RTH bar; planned entry = that bar's close; skip if at or below the stop.** (§4 step 4.)
5. **Stop and target — PROPOSED – owner to confirm: stop lowest low of the below days − 0.1 × ATR20d, widened to the cost floor; target 2 R from the planned entry at the open.** (§5.)
6. **Exits — PROPOSED – owner to confirm: exit at market on the first bar of the next trading date after a daily close strictly below the weekly AVWAP (`GxInvalidate`); time stop 7 sessions counting the entry session (`HoldOvernight`, `MaxHoldDays = 6`).** Alternative: `MaxHoldDays = 7`. (§5.)
7. **Side — PROPOSED – owner to confirm: long only, as the catalogue and the port; no short mirror.** (§1, §8.)
8. **Data layout — PROPOSED – owner to confirm: Data1 = 1-minute, daily series on Data2, `AdvDataStream = 2`.** (§2.)
9. **Rolls and controls — PROPOSED – owner to confirm: skip a setup whose below days span a splice (`setup-crosses-roll`), no entry on a roll-window day, flatten an open trade on `rollResetOn(1)`; the unweighted weekly-average and 5-day-SMA reclaim controls run offline.** (§7, §10.)
10. **File — PROPOSED – owner to confirm: rebuild in place**, keeping `sandbox/_A2_14_WeeklyAvwapReclaim.Strategy.CS` and the class name, moving the exits from the host orders to GX. (Current code.)

## 15. Sources
Cat. A2-14; `specs/strategies/00-programme-overview.md` rev 1.60 §3–§8, §7.9; `specs/strategies/30-sw-05-composite-gap-and-go.md`; `/workspace/educator-notes/sandbox-studies/batch-00.md` (A2-14); `/workspace/educator-notes/sandbox-studies/recheck-vs-stack.md`; `results/sandbox/slot-results.csv`; the *Strategy-planning phase* Page queue row 41; code on `origin/main` @ `f5d56ca`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `_VpVwapEngine.Function.CS`, `_AvwapManager.Function.CS`, `_PortMM.Function.CS`, `sandbox/_A2_14_WeeklyAvwapReclaim.Strategy.CS`, `sandbox/_AV_01_SwingHighAVWAP.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| ≥ 2 daily closes below, then close back above; SMA slope | §4 steps 1–2; §14 items 2–3 |
| Buy at the next RTH open | §4 step 4; §14 item 4 |
| Stop lowest low of below days − 0.1 ATR; target 2 R | §5; §14 item 5 |
| Daily close back below; 7 sessions | §5; §14 item 6 |
| `SandboxCompile` counts, holds | §12 |
