# TS-06 · Overnight inventory correction at the open — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `InventoryAtrLong` / `InventoryAtrShort` (0.3) and `StopAtrLong` / `StopAtrShort` (0.5) are ATR multiples, not percentages.

**Rev 1.3 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.3 locks the Batch 5 scope and all eight §14 recommended defaults with Ettienne's confirmation of 2026-12-27 ("Yes this looks good"): every §14 item is marked **Locked (Ettienne, 2026-12-27)** with the confirmed default, and the body's locked markers for those items now read locked; **0 open questions remain.** Docs only.

**Rev 1.2 (draft), Sunday 27 Dec 2026 (CT).** Rev 1.2 applies Coder's conditional-pass re-check of Rev 1.1 (`de97e5a`): R1, the `bad-stop` skip applies to `StopMode = OvernightExtreme` only, not `Atr5` (§5, §5a); R2, the Data2 `IsExist(2)` / `logMissingData("Data2")` guard sits after `exitBar()` in the entry path, as in PS-22 / AV-11 (§2, §12); nit, intra-bar step (1) reads ATR5 with `averageTrueRange(BarsOfData(2), 14)`, as §3 (§4). Docs only.

**Rev 1.1 (draft), Sunday 27 Dec 2026 (CT).** Rev 1.1 folds in Coder's read-only technical review of Draft PR #255 (`cursor/batch5-specs` @ `8f1c644`), checked against the live code on `origin/main` @ `a3cd555`. **B2:** TS-06 counts in the `:255` resting-book check (`books >= 35`, live 35; files with `m_resting.Step(` and `m_resting.On = true`), so dropping `sandboxBook()` lowers it: in build order the TS-06 PR lowers `:255` to `>= 33` (§12). **B5:** ATR5 is the 5-minute ATR, not the 1-minute ATR: the rebuild adds a 5-minute Data2 (`BarsOfData(2)`, continuous, overnight bars included, `logMissingData` guard, `d2Hosts + 1`), moves the daily ADV series to Data3 (`AdvDataStream = 3`), and defines `ATR5 = averageTrueRange(BarsOfData(2), 14)`, as A2-15 (`sandbox/_A2_15_LegSkew.Strategy.CS:179`) (§2, §5, §8.1, §12). **B6:** the `:203` target after PS-19, DV-23, PS-22 and TS-06 is `>= 79`, not `>= 80` (§12). **I1:** `Create()` enables the event calendar as `PS-24:650`, with a `newsWindow()` helper as `PS-25:1069–1074` (§3, §7). **I6:** the 10:15 time stop sets `GxInvalidate` before `exitBar()` on that Data1 bar (§4, §5). **I7:** the ETH VWAP includes the 09:30 bar (`<=` RTH open, as `Session.ethHigh` / `ethLow`); a stop resent on the 09:45 bar may fill on 09:46; `target-passed` consumes the day (§3, §4, §5). **Nits:** the §5 order list names `LT1`, `ST1`, `LF` and `SF`; input validation requires `EntryEndHHMM < TimeStopHHMM`; an overnight extreme on the wrong side of the planned entry skips `bad-stop` instead of shrinking to the cost floor. The §14 recommended defaults are unchanged. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 5 spec for TS-06 (build-order row 17 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `a3cd555` (after PR #253 merged the Batch 4 specs and PR #254 merged the PS-24 rebuild): `specs/trading-idea-catalogue.md` (TS-06, TS-07, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.34 (§7.6a opening block), `specs/strategies/10-ps-07-open-drive-first-pullback.md` rev 1.4 (clock time stop through `GxInvalidate`, pending stop-entry lifecycle), `specs/strategies/12-a2-12-vwap-twap-divergence.md` rev 1.4 (format), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `sandbox/_TS_06_OvernightInventoryCorrection.Strategy.CS`, `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3 and Batch 4 review lessons are built in. Rules the sources did not settle were marked **PROPOSED** and listed in §14; Rev 1.3 locks them (Ettienne, 2026-12-27). Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** When the overnight session is heavily one-sided (inventory long) but the RTH open is still inside prior value, the overnight longs are early. Their partial liquidation in the first 30 minutes pulls price back toward the ETH VWAP (Cat. TS-06, "Why it might work").
- **Source.** Dalton (overnight inventory); Keller B3 (Cat. TS-06).
- **Evidence.** **E/H** · untested · Lit: Book (Cat. TS-06).
- **Question this host answers:** does fading a stretched overnight inventory at the open, toward the ETH VWAP, beat a random-time entry at the same time on qualifying days (K-RT)?
- **Frequency (est.):** 4–8 per month (Cat. TS-06).
- **Opening idea.** The catalogue entry window is 09:35–09:45 ET, inside the shared 09:30–09:45 block, which exempts opening ideas (Prog §7.6a: "no entries 09:30–09:45 unless the idea is an opening idea"). TS-06 is an opening idea, so its own window applies (§7, §14 item 1).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 1m/5m (Cat. TS-06). ES first; NQ as correlated replication (Prog §6 item 8).
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template, so the overnight ETH bars are present; Cat. TS-06 "needs ETH bars"), **Data2 = @ES 5-minute** (same symbol, same 24h Globex template, continuous, so the overnight 5-minute bars are included), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` (§6) as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, as Prog §7.8.1; on the 1-minute + 5-minute layout the daily series is Data3, as PS-02 §2). The port reads only Data1 and does not call `logMissingData`, so it needs no Data2; the rebuild reads ATR5 on Data2, so Data2 is required: add `if (!IsExist(2)) { logMissingData("Data2"); return; }` (or the equivalent guard), placed **after** `exitBar()` in the entry path, as PS-22 and AV-11 run their Data2 guard after `exitBar()` (PS-22 calls `exitBar()` at `sandbox/_PS_22_LvnEdgeRejection.Strategy.CS:238`, before `takeNative()` reads Data2), so a missing Data2 never leaves an open trade without GX and 10:15 management; count TS-06 in `d2Hosts` (`d2Hosts + 1`, §12). The 1-minute lower high / higher low is read on Data1.
- **Signal stream.** Data1. GX `ExitMarket.BarMinutes` is the Data1 minutes, `barMinutes(1)` (a private helper copied into each strategy, like `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1099`).
- **Bar time.** MultiCharts stamps a minute bar with its **end** time, so the bar stamped 09:35 covers 09:34–09:35. Windows are tested on the Data1 bar's ET close time (`sessionClock`, which the futures base overrides to ET, `_VolumeProfileFuturesBase.Strategy.CS:377`).
- **Data.** 1m · W-M + ETH bars (Cat. TS-06).

## Current code on `main` (checked on `origin/main` @ `a3cd555`)
`sandbox/_TS_06_OvernightInventoryCorrection.Strategy.CS` (class `_TS_06_OvernightInventoryCorrection`, base `_VolumeProfileFuturesBase`, 281 lines) is a 2026-11 sandbox port with later shared fixes (#159 sizer, the flat-by entry cut-off, the 2026-12-20 no-cost-row rule). It is **not** a full-spec build, and it trades the **short side only**. No file derives from it or names the class outside its own file (`tests/SandboxCompile/Program.cs` lists it in `SizerBatch3`, `:506`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| ETH VWAP | Volume-weighted typical price of Data1 bars from the Globex open to the RTH open, frozen at the open | same (`m_pv / m_vv`, volume `Math.Max(1, Bars.Volume[0])`) |
| Overnight extreme | ON high / ON low from `Session.ethHigh` / `Session.ethLow` (locked, §14 item 6) | host-kept `m_onHigh` |
| Inventory filter (short) | `Session.rthOpen − ETH VWAP >= InventoryAtrShort × ATR20d` (0.3) | same, 0.3 |
| Open location | `prior.val <= Session.rthOpen <= prior.vah`, `prior = PriorRthProfile()` | same |
| Window | 1-minute close time in [09:35, 09:45] ET | `tod` in [`m_rthStart` + 5, `m_rthStart` + 15] |
| Signal (short) | First 1-minute lower high: `High[0] < High[1]` (locked, §14 item 4) | same |
| Entry | Sell-stop 1 tick below the signal bar's low | `TS06SE` stop through `hostGate(false)` |
| Stop | ON high, cost-floored; variant 0.5 × ATR5 above the entry (locked, §14 item 5) | `widen(false, entry, m_onHigh)` |
| Target | ETH VWAP frozen at the open; skip if not below the entry | `av`, `!(av < entry)` skip |
| Time stop | 10:15 ET through `GxInvalidate` (locked, §14 item 7) | `GxConfig.TimeStopMinutes = 40` (40 minutes after the fill) |
| Long side | Mechanical mirror (locked, §14 item 3) | none |
| Side | `Side` input, default `Both` | none |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`) | `rollOn(1)` |
| PortfolioFamily | `"TS"` | no override (publishes `""`) |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (locked, §14 item 8)
- Keep the file and class name `sandbox/_TS_06_OvernightInventoryCorrection.Strategy.CS` / `_TS_06_OvernightInventoryCorrection` and rebuild it in place. No derived class depends on it.
- Replace the `hostGate(bool buy)` / `entryCutoff()` entry path with the own-entry `entryOpen()` pattern, replace `sandboxBook()` with the direct pending-stop lifecycle (§5), drop `Gate` and `ExitMode`, and add the long mirror.

## 3. Engines
- **F-VWAP (ETH slot).** No `EVwapType` gives an ETH-only VWAP (`_VolumeProfileBase.Strategy.CS:58–64`), so the host accumulates the overnight VWAP itself, as the port does: typical price (H + L + C) / 3 weighted by `Math.Max(1, Volume)` on Data1 bars whose ET close time is after the Globex open or **at or before the RTH open** (`<=` 09:30, so the 09:30 bar, which covers 09:29–09:30, is included), reset each trading day and frozen at the first RTH bar. This matches `Session.ethHigh` / `Session.ethLow`, which include bars with `t <= m_rthStart` (`_VolumeProfileFuturesBase.Strategy.CS:472–476`). The port instead uses `tod < m_rthStart` (`sandbox/_TS_06_OvernightInventoryCorrection.Strategy.CS:188`) and leaves out the 09:30 bar.
- **F-SESS.** `Session.rthOpen`, `Session.ethHigh`, `Session.ethLow` (`_VolumeProfileFuturesBase.Strategy.CS:391–392`), `IsRth()`, `sessionClock`, `tradingDayKey`; `PriorRthProfile()` (`:551`) for the prior value area.
- **M-DAILY.** `NeedsDaily = true`, `DailyConfig.atrLength = 20`, `DailyConfig.atrRestartOnRoll = false` (owner 2026-11-16), as the port; `DailyContext.Atr20d` (`_DailyContext.Function.CS:131`, NaN until warm).
- **ATR5** (for the `StopMode = Atr5` variant). `ATR5 = averageTrueRange(BarsOfData(2), 14)`, the ATR(14) of the 5-minute Data2 bars, continuous and including the overnight bars, as A2-15 (`// catalogue ATR5 = ATR(14) of 5-minute bars`, `sandbox/_A2_15_LegSkew.Strategy.CS:179`) and the `SandboxCompile` convention. It is read from the closed 5-minute bars as of the signal bar. Data1's 1-minute `averageTrueRange(Bars, 14)` is not ATR5.
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `EventBlackout` is `false` while `EventConfig.enabled == false` (`_CustomSignal.Strategy.CS:1672,1700`), so `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`: `EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;` (Prog §7.6). The `NewsExitMinutes` entry window is tested with a private `newsWindow()` helper as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069–1074`: `private bool newsWindow() { if (NewsExitMinutes <= 0) return false; double m = minutesToNews(); return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1); }`. **M-INSTR** for the cost floor and margin rows.
- **Generic exit:** embedded `_GenericExit`. `_GenericExit` is not changed.
- **IOG:** keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (short shown, as the catalogue; the long mirror is written out in §5a)
All checks run on a closed Data1 bar.

**Intra-bar order (on each closed Data1 bar).** (1) Read the closed Data1 bar's ET close time (and, for the `Atr5` variant, ATR5 = `averageTrueRange(BarsOfData(2), 14)` from the closed 5-minute Data2 bars, as §3). (2) While in position, if the ET close time is at or after `TimeStopHHMM` (10:15), set `GxInvalidate = true`. (3) Then run `exitBar()`, so GX acts on the time stop on this bar. (4) Then run the entry and pending-stop logic. The time stop is therefore never one bar late.

1. **Overnight accumulation.** On each closed Data1 bar of the overnight session, including the bar stamped 09:30 (ET close time `<=` RTH open, §3), add to the ETH VWAP sums. The ETH VWAP is frozen once the 09:30 bar has been added, giving `V`.
2. **Filters (short, overnight inventory long).** `prior = PriorRthProfile()` is not null and `!prior.crossesRoll`; `DailyContext.Atr20d > 0`; `Session.rthOpen − V >= InventoryAtrShort × ATR20d` (0.3; sweep {0.3, 0.5}); `prior.val <= Session.rthOpen <= prior.vah` (Cat. TS-06). Otherwise skip once (`no-inventory`, `open-outside-value`, `warmup`).
3. **Window.** The Data1 bar's ET close time is in [`EntryStartHHMM` 09:35, `EntryEndHHMM` 09:45], inclusive (Cat. TS-06 "09:35–09:45").
4. **Signal.** The first 1-minute bar in the window with `High[0] < High[1]` (a lower high; locked, §14 item 4).
5. **Entry.** Sell-stop `TS06SE` (`m_seStp`) 1 tick below the signal bar's low, re-sent on every closed Data1 bar while pending (§5). Skip (`target-passed`) when `V` is not below the planned entry; `target-passed` consumes the day's attempt, as the port does (`m_done = true`, `sandbox/_TS_06_OvernightInventoryCorrection.Strategy.CS:201`).
6. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `day` = `tradingDayKey(Bars.Time[0])`, as `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:893`), during `EventBlackout`, or inside the `NewsExitMinutes` window (`newsWindow()`, §3); while a position is open; when the day's attempt is used; or when `Side` blocks the side (`side-off`).
7. **Attempts.** One attempt per day, both sides together. The attempt is consumed when the stop is first armed, or when the sizer returns q = 0.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`; locked, §14 item 3).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | `StopMode = OvernightExtreme` (primary): the ON high, widened to `optionalCostFloor(1)` ticks from the planned entry when shorter. Variant `StopMode = Atr5`: planned entry + `StopAtrShort` × ATR5 (0.5), cost-floored, ATR5 = `averageTrueRange(BarsOfData(2), 14)` on the 5-minute Data2 (§2, §3). With `StopMode = OvernightExtreme` only (not `Atr5`): if the ON high is at or below the planned short entry (long: the ON low at or above the planned long entry), the structural stop is on the wrong side of the entry: skip (`bad-stop`), rather than letting the cost floor move the stop to the other side. With `StopMode = Atr5` the stop is measured from the planned entry, so `bad-stop` does not apply. `TS06SS`. | Cat. TS-06 (two stops) |
| **Cost floor / no-cost row** | `optionalCostFloor(1)`, resolved once per run. A symbol with no row in `InstrumentConfig.costs` logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. Opening-bar slippage of 2 ticks is a fill-model assumption (Prog §7.6a), not a stop change. | Ettienne 2026-12-20 |
| **Target** | Limit `TS06ST` at the frozen ETH VWAP `V`. `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = \|V − plannedEntry\|`. | Cat. TS-06 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Coder Batch 3 review B3 |
| **Time stop** | Exit at **10:15 ET** (Cat. TS-06). On the first closed Data1 bar at or after `TimeStopHHMM` (10:15) ET while in position, the host sets `GxInvalidate = true`; GX exits at market next bar with reason `INVALIDATE` (`_CustomSignal.Strategy.CS:7534–7536`); the `TS-06 EXIT` line labels it `TIME`. `GxInvalidate = false` whenever flat (`sandbox/_PS_02_BalanceBreakClose.Strategy.CS:823`). Do **not** set `GxConfig.FlatByHHMM = 1015`: the entry cut-off resolves the flat-by from GX, so that would move it. The port's `TimeStopMinutes = 40` counts from the fill (`_GenericExit.Strategy.CS:1267–1270`), so it is not a 10:15 clock exit (locked, §14 item 7). | Cat. TS-06; PS-07 B1 pattern |
| **Session flatten** | 15:55 ET safety net (GX `FlatBy`, `GxConfig.FlatByHHMM = -1`); the 10:15 exit comes first. | Cat. §2.1 |
| **Pending stop-entry lifecycle** | On each pending bar, first run the fill check: while flat, `armed && !GxArmed` means the resting stop filled and was stopped out on the same bar (`PS-01:837`): the attempt is used. Then `proposeSize` runs. `exitPlan` is called with the first stop `Send`, and on a pending resend again whenever `q != m_restQty \|\| !GxArmed` (`PS-01:1075`). Re-send through `(entryOpen() ? m_seStp : null)?.Send(trigger, q)`. The stop may be sent or resent on the bar stamped `EntryEndHHMM` (09:45), and that order may fill on the next bar (09:46); no new send or resend happens after the 09:45 bar. Cancel when the Data1 ET close time passes `EntryEndHHMM` (09:45) unfilled, or when a gate blocks the resend: stop re-sending and call `exitDisarm()` when `GxArmed`, logged `expired`. The first signal locks the trigger. | Coder Batch 3 review I4, R1 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = \|V − plannedEntry\|`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0` (the clock exit is `GxInvalidate`), `GxConfig.MaxHoldDays = 0`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. Order prefix `GxOrderPrefix = "TS06"`. Before every `exitBar()`, set `GxMinutesToNews = minutesToNews()` (helper as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:706,1062`). `exitBar()` runs on every closed Data1 bar before any entry decision. | Prog §7.1 |
| **Orders** | Entry: sell-stop `TS06SE` (`m_seStp`) / buy-stop `TS06LE` (`m_leStp`). Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7561–7570`): `TS06LS` / `TS06SS` stop, `TS06LT1` / `TS06ST1` first-target limits, `TS06LT` / `TS06ST` final-target limits, `TS06LX` / `TS06SX` market exits (time stop via `GxInvalidate`, flat-by, news), and the `TS06LF` / `TS06SF` protective stops (`Contracts.Default`, `OrderExit.FromAll`); `createGxOrders` creates `LT1`, `ST1`, `LF` and `SF` as well (`_CustomSignal.Strategy.CS:7563–7570`), and with `SingleTarget` the `LT1` / `ST1` orders are not used. The host creates no exit orders. Every entry order is `Contracts.UserSpecified` and its `Send` carries the quantity. Bar Magnifier off by default. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Long side, rule by rule (locked mirror, §14 item 3)
| Item | Long rule |
|---|---|
| Filters | `V − Session.rthOpen >= InventoryAtrLong × ATR20d` (overnight inventory short) and the open inside the prior VA. |
| Signal | First 1-minute higher low in the window: `Low[0] > Low[1]`. |
| Entry | Buy-stop `TS06LE` 1 tick above the signal bar's high; skip (`target-passed`, consumes the day) when `V` is not above the planned entry. |
| Stop | ON low (`Session.ethLow`), cost-floored; variant planned entry − `StopAtrLong` × ATR5 (5-minute Data2). With `StopMode = OvernightExtreme` only (not `Atr5`): if the ON low is at or above the planned long entry, skip (`bad-stop`). `TS06LS`. |
| Target | `TS06LT` at the frozen ETH VWAP `V`. |
| Time stop | 10:15 ET through `GxInvalidate`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart names the daily series Data3, so set `AdvDataStream = 3`, §2). `sizerNeeds(SizerInputs.Of(...))` first in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)`, on the arming bar and every pending bar. No separate `portfolioArm`.
- **Skipped entries** logged at Info with reason, risk$ and binding cap; never forced to 1.
- **M-PORT.** `protected override string PortfolioFamily { get { return "TS"; } }`. TS-06 never adds.

## 7. Session, news, holiday and roll handling
- **Window.** 09:35–09:45 ET (§4 step 3). TS-06 is an opening idea, so the shared 09:30–09:45 block does not apply (Prog §7.6a; locked, §14 item 1). No `OpenWindow` input is needed, because the window itself starts at 09:35.
- **Entry cut-off.** The rebuild uses the own-entry pattern `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and sends every entry through `(entryOpen() ? m_x : null)?.Send(`, replacing `hostGate(bool)` / `entryCutoff()`.
- **Flatten.** 10:15 ET time stop; 15:55 ET safety net.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries, with the calendar enabled in `Create()` (`EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;`, `PS-24:650`); the `NewsExitMinutes` window is `newsWindow()` (`PS-25:1069–1074`) (§3). `NewsExitMinutes` (default 0 = off).
- **Holidays.** Early closes from `_CmeHolidays`; no-RTH days give no overnight accumulation for the next session.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); a prior profile across a splice gives no setup.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with the seven fields Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `StopMode` | enum `ETs06Stop { OvernightExtreme, Atr5 }` | OvernightExtreme | — | OvernightExtreme, Atr5 | Variant (Cat. TS-06) | Stop rule (§5) |
| `InventoryAtrLong` / `InventoryAtrShort` | double | 0.3 | × ATR20d | > 0 | Sweep axis {0.3, 0.5} | Overnight inventory threshold |
| `StopAtrLong` / `StopAtrShort` | double | 0.5 | × ATR5 | > 0 | Variant | Stop distance for `StopMode = Atr5`; ATR5 = `averageTrueRange(BarsOfData(2), 14)` on the 5-minute Data2 (§2) |
| `EntryStartHHMM` | int | 0935 | ET HHMM | valid HHMM, 0931 ≤ value < 0945 | Fixed (Cat. TS-06) | Entry window start |
| `EntryEndHHMM` | int | 0945 | ET HHMM | valid HHMM, 0935 < value, and `EntryEndHHMM < TimeStopHHMM` (input validation rejects otherwise) | Fixed (Cat. TS-06) | Entry window end; a stop resent on this bar may fill on the next bar; no new sends after it |
| `TimeStopHHMM` | int | 1015 | ET HHMM | valid HHMM, 0945 < value < 1530 | Fixed (Cat. TS-06) | Clock time stop (`GxInvalidate`) |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both (locked mirror)
public enum ETs06Stop { OvernightExtreme, Atr5 }                // default OvernightExtreme
```

Registered sweep = `InventoryAtrLong` / `InventoryAtrShort` ∈ {0.3, 0.5} → 2 cells (Cat. TS-06).

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12): `InventoryAtrLong` / `InventoryAtrShort`, `StopAtrLong` / `StopAtrShort`. The enum inputs (`Side`, `StopMode`), the HHMM inputs and the session inputs are shared by both sides.

## 9. Logging
Prog §8, prefix `TS-06`. Per-line append through the base trace.
- `TS-06 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `StopMode`, `Side`.
- `TS-06 OPEN day() ethVwap() rthOpen() onHigh() onLow() priorVal() priorVah() atr20d()` once per session at the first RTH bar.
- `TS-06 SIGNAL side() barTime() trigger() stop() target()`; `journalArm` / `logSignal("TS-06", …)` for every armed signal, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `no-inventory`, `open-outside-value`, `prior-crosses-roll`, `target-passed`, `bad-stop`, `expired`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`.
- `TS-06 EXIT reason() px() R() mfe() mae()`; an `INVALIDATE` close at or after `TimeStopHHMM` is labelled `TIME`.

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. TS-06).** K-RT at the same time on qualifying days. **Kill:** ≤ K-RT.
- **Off-MC tests** (new `tests/Ts06Tests`, PS-25 layout): the sandbox file holds a pure `internal static class _Ts06Rules` outside `#if !TS06_OFFMC` and the strategy class inside it (`PS-25:525`); `tests/Ts06Tests/gen.sh` copies the sandbox file into `Generated/`, so no csproj `Compile Include` points at `sandbox/` (`tests/RepoLintTests/Program.cs:305`). Cases: ETH VWAP accumulation (including the 09:30 bar) and freeze; inventory threshold; open inside prior VA; window edges 09:35 and 09:45; lower high / higher low; stop modes and cost floor; `bad-stop` when the overnight extreme is on the wrong side of the planned entry; `EntryEndHHMM < TimeStopHHMM` validation; target and `target-passed` (consumes the day); a stop resent on 09:45 filling on 09:46; 10:15 clock exit; pending-stop lifecycle; long mirror; one attempt per day. The `PortfolioFamily` = TS and no-cost-row Warning-once checks are source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 5-minute (Data2) + daily (Data3, `AdvDataStream = 3`), data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. TS-06 kill: ≤ K-RT. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_TS_06_OvernightInventoryCorrection.Strategy.CS` in place (§14 item 8); keep `[IOGMode(IOGMode.Disabled)]`; drop `Gate` and `ExitMode`.
- [ ] Add Data2 = 5-minute (continuous, overnight bars included) with the `IsExist(2)` / `logMissingData("Data2")` guard placed after `exitBar()` in the entry path; daily ADV series on Data3 (`AdvDataStream = 3`); ATR5 = `averageTrueRange(BarsOfData(2), 14)`. Enable the event calendar in `Create()` as `PS-24:650` (`EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;`) and add the `newsWindow()` helper (`PS-25:1069–1074`).
- [ ] ETH VWAP (including the 09:30 bar), inventory filter, open-in-value filter, window, lower high / higher low, long mirror (§4, §5a).
- [ ] Intra-bar order: set `GxInvalidate` for the 10:15 time stop before `exitBar()` on that Data1 bar (§4). Input validation requires `EntryEndHHMM < TimeStopHHMM`. `bad-stop` skip when the overnight extreme is on the wrong side of the planned entry, for `StopMode = OvernightExtreme` only (not `Atr5`).
- [ ] Stop entries `TS06SE` / `TS06LE`; pending-stop lifecycle per §5 (a stop resent on 09:45 may fill on 09:46; no new sends after 09:45); stop per `StopMode`, `optionalCostFloor(1)`; target at the frozen ETH VWAP with `GxConfig.FinalTargetUnit = ETriggerUnit.Points`; `BreakEven = EBreakEven.Off`; 10:15 ET exit by `GxInvalidate = true`, `GxInvalidate = false` whenever flat; `GxConfig.TimeStopMinutes = 0`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxConfig.NewsExitMinutes = NewsExitMinutes`; `mkt.BarMinutes = barMinutes(1)`; `GxConfig.FlatByHHMM = -1` (never 1015), `GxConfig.TimeStopBars = 0`, `GxConfig.MaxHoldDays = 0`.
- [ ] `Side` (nested `ESide`); Long/Short pairs named `XLong` / `XShort`; `PortfolioFamily` = `"TS"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep `SizerBatch3` requirements (`tests/SandboxCompile/Program.cs`; TS-06 is listed at `:506`): `sizerNeeds(...)` first statement in `StartCalc` (`:594`); all six sizer `[Input]`s with the `_PortSize` defaults (`:596–603`); `proposeSize` on the entry path (`:606`); no `[Obsolete]` or `ESandbox` members (`:607`); every entry order `Contracts.UserSpecified` with the quantity in `Send` (`:613–621`); `RollDetection = ERollDetection.Table` (`:1232`); `optionalCostFloor(1)` (`:1254`). `McStubs` needs no additions.
- [ ] Replace `hostGate(bool buy)` / `entryCutoff()` with exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and send every entry through `(entryOpen() ? m_seStp : null)?.Send(` / `(entryOpen() ? m_leStp : null)?.Send(`. TS-06 then moves from `cutHosts` to `cutOwn` (`:380`; `cutHosts >= 70 && cutOwn >= 35`, 77 and 37 today).
- [ ] `SandboxCompile` gate counts in the TS-06 PR. Dropping TS-06's `Gate` input, `hostGate(bool buy)` and `entryCutoff()` removes TS-06 from `:203` "gate hosts found" (83, `>= 83`), `:232` "gate hosts wired" (90, `>= 89`), and `:1315` `gateHosts` (90, `>= 89`) and `cutHosts` (77, `>= 76`), on `main` @ `a3cd555`. Earlier rebuilds also drop these members: PS-19, DV-23 (Batch 4) and PS-22 (spec 15). Rule: the PR that takes a count below its threshold lowers that threshold, with a comment naming the strategy. If TS-06 is built after PS-19, DV-23 and PS-22, expect to lower `:203` to `>= 79` (83 − 4), `:232` to `>= 86`, and `:1315` `gateHosts >= 86`, `cutHosts >= 73`; recompute from the live file.
- [ ] `SandboxCompile` counts in the TS-06 PR. TS-06 already selects `ESessionExit.FlatBy` and calls `exitBar()`, so `:981` `flatBy` and `:982` `gx` are unchanged by TS-06. Dropping `sandboxBook()` lowers `:444` `books` by 1 (`>= 85`, 85 today); lower it only if the count falls below its threshold after the earlier rebuilds (PS-07, DV-23, AV-11). Dropping `sandboxBook()` also removes TS-06 from the separate `:255` resting-book check (`books >= 35`, live 35, counting files with `m_resting.Step(` and `m_resting.On = true`; TS-06 qualifies): in build order AV-11 (spec 16) lowers `:255` to `>= 34` first, so the TS-06 PR lowers it to `>= 33`; if TS-06 is rebuilt before AV-11, it lowers `:255` to `>= 34`. Adding the `logMissingData("Data2")` guard raises `:1315` `d2Hosts` by 1 (104 today, `>= 100`), which still passes. `:1350` unchanged unless a `Side` of type `ETradeSide` is added; the nested `ESide` is not counted.
- [ ] Add a dedicated TS-06 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, `GxInvalidate` time stop, no host exit orders).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: 09:30 price − ETH VWAP ≥ 0.3 × ATR20d and the open inside the prior VA. Entry: 09:35–09:45, first 1-minute lower high, sell-stop 1 tick below it. Stop: ON high, cost-floored. Target: ETH VWAP. Time stop 10:15 ET. Long mirror for overnight inventory short.

## 14. Locked decisions (Ettienne, 2026-12-27)
**0 open questions remain.** All eight items are **Locked (Ettienne, 2026-12-27)** with the recommended default, by Ettienne's confirmation of 2026-12-27 ("Yes this looks good"), which also confirmed the Batch 5 scope (PS-22, AV-11, TS-06, build-order rows 15–17).
1. **Opening window — Locked (Ettienne, 2026-12-27): allow 09:35–09:45 entries.** TS-06 is an opening idea, which the shared 09:30–09:45 block exempts (Prog §7.6a). (§4 step 3, §7.)
2. **ETH VWAP — Locked (Ettienne, 2026-12-27): the port's overnight VWAP,** volume-weighted typical price from the Globex open to the RTH open, including the 09:30 bar (§3, Rev 1.1 I7), frozen at the open. (§3.)
3. **Long side — Locked (Ettienne, 2026-12-27): mechanical mirror,** `Side` default `Both`, flagged "long side unconfirmed" until reviewed. (§5a.)
4. **Lower high — Locked (Ettienne, 2026-12-27): the port's `High[0] < High[1]`** on 1-minute bars. (§4 step 4.)
5. **Stop — Locked (Ettienne, 2026-12-27): the overnight extreme** (ON high for shorts, ON low for longs), cost-floored, with `StopMode = Atr5` (0.5 × ATR5 from the entry) as a selectable variant. (§5.)
6. **Overnight extreme source — Locked (Ettienne, 2026-12-27): `Session.ethHigh` / `Session.ethLow`.** (§3.)
7. **Time stop — Locked (Ettienne, 2026-12-27): 10:15 ET clock exit through `GxInvalidate`,** not the port's 40 minutes from the fill. (§5.)
8. **File — Locked (Ettienne, 2026-12-27): rebuild in place.** Rebuild `sandbox/_TS_06_OvernightInventoryCorrection.Strategy.CS` in place, keeping the file and class name. (Current code.)

## 15. Sources
Cat. TS-06, TS-07, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.34 §3–§8, §7.6a; `specs/strategies/10-ps-07-open-drive-first-pullback.md` rev 1.4; `specs/m-port-spec.md`; code on `origin/main` @ `a3cd555`: `_VolumeProfileFuturesBase.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_DailyContext.Function.CS`, `sandbox/_TS_06_OvernightInventoryCorrection.Strategy.CS`, `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Inventory filter and open inside prior VA | §4 step 2 |
| 09:35–09:45 first 1m LH | §4 steps 3–4; §14 items 1, 4 |
| Stop ON high or 0.5 × ATR5 | §5; §14 item 5 |
| Target ETH VWAP; time stop 10:15 | §5; §14 item 7 |
| K-RT kill | §10; §11 |
| Inventory sweep | §8.1 |
| GX configuration, `SandboxCompile` counts | §5; §12 |
