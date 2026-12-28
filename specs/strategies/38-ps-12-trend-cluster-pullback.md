# PS-12 · Trend-cluster pullback (first touch of an in-trend volume cluster) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `ClusterMultLong` / `ClusterMultShort` (2.0) are multiples of the bar's median row volume, `PauseAtrLong` / `PauseAtrShort` (0.7) are ATR30m multiples, and `DeltaTicksLong` / `DeltaTicksShort` (2) are ticks; none of them is a percentage.

**Rev 1.0 (draft), Monday 28 Dec 2026 (CT).** First Batch 12 spec for PS-12 (build-order row 38 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after A2-32), written for Coder's technical review and Ettienne's §14 decisions. The Batch 12 scope (A2-30, A2-32, PS-12, rows 36–38) follows Ettienne's "273 is merged, continue with the next batch" of 2026-12-28; its scope confirmation is pending. Checked against `origin/main` @ `e676ead` (PR #273 merged the locked Batch 11 specs, overview rev 1.57): `specs/trading-idea-catalogue.md` (PS-12 with merged DV-04; §2.1 pivots; §2.3 K-LM, K-FL), `specs/strategies/00-programme-overview.md` rev 1.57, `specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md` and `specs/strategies/33-sw-06-weekly-ib-breakout-acceptance.md` (structure, citation style, pending-order pause rule, `SandboxCompile` checklist), `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-12 port review), and the live code (`_BarLadder.Function.CS`, `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_PriceActionEngine.Function.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_12_TrendClusterPullback.Strategy.CS`, `sandbox/_AV_11_BreakAvwapPullback.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–11 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; the intra-bar order day reset → pending-order lifecycle → `exitBar()` → data guards → setup; multi-bar state reset at the day change and in `StartCalc`; `DailyConfig.dataStream` stated explicitly; exact boundary equality; `trigger-passed` on the first resend after a cut-off pause; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `GxInvalidate` cleared when flat; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()` with `newsWindow()`; once-per-run `ensureFloor()`; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting; futures footprint data only with Build Volume On = Trade Volume, so the cluster uses total row volume, which is available either way). Rules the sources do not settle are marked **PROPOSED – owner to confirm** and listed in §14. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A cluster formed during a pause in a trend is where the trend's participants added. The first revisit is defended by those same participants, so trapped counter-trend traders give up (Cat. PS-12, "Why it might work").
- **Source.** PS · Keller B1 card 3.1; Dale VP (trend cluster), Dale OF setup #1/#2; merged DV-04 (Trader Dale video: trend-cluster pullback with S/R-flip confluence) (Cat. PS-12).
- **Evidence.** **E** (Dale) / **D** (Keller) · untested. Adjacent negative: a POC-pullback entry was worse than a 50% retracement (Tickfloor, crypto) (Cat. PS-12).
- **Question this host answers:** does the first touch of a validated in-trend 30-minute volume cluster beat a plain 50% retracement entry of the same swing, and does the confirmed 5-minute HL entry beat the blind limit (K-LM)? **Kill:** not better than a plain 50% retracement entry of the same swing (Cat. PS-12).
- **Frequency (est.):** 3–8 per month (Cat. PS-12).
- **Sweep (Cat. PS-12):** cluster multiple ∈ {2, 3}; entry ∈ {limit, HL} → 4 (the multiple-node, two-bar variant of Dale #2 = 2 more, not registered here).

## 2. Instruments and timeframes
- **Markets.** ES/NQ, CL, GC; 30-minute clusters, 5-minute trigger (Cat. PS-12). ES first; the others as replication. MiniPC dxFeed has no 2024 1-minute `@CL` or `@GC` history (0 bars, checked 2026-12-06), so CL / GC replication on EttienneMiniPC needs another data source or window.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 30-minute** (cluster bars and their ladders), **Data3 = @ES 60-minute** (trend state), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` as **Data4**, so the research chart sets `AdvDataStream = 4` (the input default stays 0 = not set, Prog §7.8.1). The port declares "Chart: Data1 = 1-minute. Data2 = 30-minute. Data3 = 60-minute." (`:153`), reads the Data2 ladder (`HtfLadder(2, 0)`, `:254`; `BarLadders.htfStreams = new[] { 2 }`, `:194`) and the 60-minute PRICEACTION engine on Data3 (`ExtraPriceAction` role `"trend60"`, `ds60 = 3`, `:166`, `:196`, `:235`). **PROPOSED – owner to confirm (§14 item 8):** keep Data2 = 30-minute and Data3 = 60-minute with the guard `if (!IsExist(2) || !IsExist(3)) { logMissingData("Data2 or Data3"); return; }` (`:228`), placed after the pending-order lifecycle and `exitBar()`; daily series on Data4. `d2Hosts` is unchanged (§12).
- **Signal stream.** Cluster detection and validity on closed Data2 30-minute bars; the trend state on closed Data3 60-minute bars; the limit touch, the 5-minute HL variant and fills on Data1. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`, `_VolumeProfileFuturesBase.Strategy.CS:377`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373`). **PROPOSED (§14 item 9):** clusters, validity closes and entries use RTH bars only (ET close strictly after the RTH start and at or before the RTH value end; a 30-minute Data2 bar must also start at or after the RTH start, `sessionClock(endTime) − 30 min >= RTH start`). The 60-minute trend state may use overnight bars, as the PRICEACTION engine sees them.
- **Data.** 1m · W-M, cluster prices from 1-minute volume-at-price (approximate); footprint-exact clusters only in W-T; multi-day levels reset at rolls (Cat. PS-12).

## Current code on `main` (checked on `origin/main` @ `e676ead`)
`sandbox/_PS_12_TrendClusterPullback.Strategy.CS` (class `_PS_12_TrendClusterPullback`, base `_VolumeProfileFuturesBase`, 306 lines) is the port of engines-manual example 34 ("PS-12 trend-cluster pullback, Dale limit variant (long side, as catalogued)", `:148`) with later shared fixes (the #159 sizer; the flat-by cut-off). It is **not** a full-spec build and does **not** use GX: exits are the host's own `sendExits` (`:231–234`) with `PS12LS` / `PS12LT` (`:198–199`). Educator review status: **minor gaps** (`batch-02.md`: first touch may drop the limit; no short mirror). No file derives from it or names the class outside its own file and `SizerBatch2` (`tests/SandboxCompile/Program.cs:491`). No slot result for it was found in `results/sandbox/slot-results.csv`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Trend filter | 60-minute PRICEACTION structure `Up` (long) / `Down` (short) (§14 item 1) | `pa60.Structure(0) == EStructure.Up` (`:235–237`); losing the trend clears the cluster |
| Cluster | Closed RTH 30-minute Data2 bar whose largest **total** row volume ≥ `ClusterMultLong` (2; sweep {2, 3}) × the bar's median row volume, bar range ≤ `PauseAtrLong` (0.7) × ATR14(30m) (§14 item 2) | same test on `lb.total`, but only when `lb.HasBidAsk` (`:256`), so a Tick Count chart finds no cluster |
| Validity | 2 later RTH 30-minute closes strictly beyond cluster ± `DeltaTicksLong` (2) ticks, with no touch before (§14 item 3) | 2 closes > cluster + 2 ticks (`:244–245`); a touch before validation clears the cluster (`:242`) |
| Entry | Dale limit at the cluster price, first touch (primary); confirmed 5-minute HL after the touch as the sweep variant (§14 item 4) | buy limit `PS12LE` at the cluster (`:248`); a touch clears the cluster even if the limit did not fill (`:249`) |
| Stop | Beyond the next composite LVN below the cluster (LVN low − 1 tick), widened to the cost floor (§14 item 5) | same, `Composite(1, 20)` LVNs, floor from `optionalCostFloor(1)` (`:269–271`) |
| Target | Prior 60-minute swing high (`LastHigh`), skip if not above the entry (§14 item 6) | `PriceActionEngine.LastHigh(0)` (`:272–275`), the Data2 (30-minute) engine |
| Exit | Flat-by 15:55 ET | host `sendExits`, no flat-by |
| Short side | Mirror, `Side` default `Both` (§14 item 7) | long only |
| Rolls | Cluster cleared on a roll; no entry on a roll-window day; composite across a roll not used | `rollOn(1)` clears the cluster (`:229`) |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| Entry cut-off | `entryOpen()` with `NoEntryMinutesBeforeFlat` (25); a paused limit resumes next session (§5) | `entryOpen()` (`:222`) |
| PortfolioFamily | `"PS"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (§14 item 10)
- Keep the file and class name `sandbox/_PS_12_TrendClusterPullback.Strategy.CS` / `_PS_12_TrendClusterPullback` and rebuild it in place. No derived class depends on it.
- Move the exits to the embedded GX: add `GxOrderPrefix = "PS12"; createGxOrders();` in `Create()` and call `exitBar()`; drop the host exit orders `m_lxStp`, `m_lxLmt` (`:171`, `:198–199`) and the local `sendExits`. Replace `RestingEntry` / `sandboxBook()` (`:227`, `:287–303`) with the direct pending-limit lifecycle of §5, as the merged AV-11 rebuild replaced `sandboxBook()` with a direct pending-order lifecycle (`tests/SandboxCompile/Program.cs:339–340`). Drop the `Ps12Config` class (`:164–169`) in favour of native inputs.

## 3. Engines
- **Per-bar ladders (F-LADDER).** `BarLadders.enabled = true`, `BarLadders.keepBars = 500`, `BarLadders.htfStreams = new[] { 2 }` (port `:194`). `HtfLadder(2, 0)` (`_VolumeProfileBase.Strategy.CS:3682`) returns the closed 30-minute Data2 bar's `LadderBar` (`_BarLadder.Function.CS:16`): `rows`, `total` (total volume per row), `HasRows`, `crossesRoll`. The cluster test uses `total` and does **not** require `HasBidAsk`, so it works with Build Volume On = Trade Volume or Tick Count.
- **M-PA (trend).** `ExtraPriceAction.Add(new PriceActionConfig { enabled = true, dataStream = 3, role = "trend60" })` (port `:196`); `PriceActionFor(3, "trend60")` (`_CustomSignal.Strategy.CS:1282`, `internal`, same assembly) gives `IsWarm` and `Structure(0)` (`_PriceActionEngine.Function.CS:189`, `:300`; `EStructure { Unknown, Up, Down, Range }`, `_PriceActionEngine.Function.CS:27`).
- **Swing target.** The port reads `PriceActionEngine.LastHigh(0)` (`:272–273`), the engine on Data2 (30-minute, `:195`). **PROPOSED (§14 item 6):** the target is the last confirmed 60-minute pivot high, `PriceActionFor(3, "trend60").LastHigh(0)` (`_PriceActionEngine.Function.CS:295`; `_Pivot.price`, `_PriceActionEngine.Function.CS:144`), matching "prior swing high" on the trend timeframe.
- **Composite LVNs (stop).** `Composite(1, CompositeSessions)` (`_VolumeProfileBase.Strategy.CS:1288`, 20 sessions) with `lvns` (`Node.low`, `Node.high`, `_VolumeProfileBase.Strategy.CS:82–86`); `composite.crossesRoll` (`_VolumeProfileBase.Strategy.CS:146`, set `:1303`) marks a composite across a roll.
- **ATR14(30m).** `averageTrueRange(BarsOfData(2), 14)` (`_CustomSignal.Strategy.CS:6865`), as the port (`:255`).
- **5-minute HL (variant).** Built from closed Data1 bars, RTH value bars only.
- **M-DAILY (ADV20).** `ThreeCap` reads ADV20 from the daily series Data4 (`AdvDataStream = 4`). `NeedsDaily = false`; no rule reads M-DAILY.
- **F-SESS.** `sessionClock`, `tradingDayKey` (`_VolumeProfileFuturesBase.Strategy.CS:374`), `GlobexDate`, `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`), `rollResetOn(1)` (`:4500`, roll bars plus late splices).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`. `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`; `minutesToNews()` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:783`), `ensureFloor()` (`:767`) and `barMinutes(int ds)` (`:798`) are strategy-private helpers copied into the file.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown, uptrend; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar).** (0) Day reset and roll clear (step 1). (1) Pending-limit lifecycle (§5): fill check, pause / resume, `trigger-passed` on the first resend after a pause, touch and cancel checks, resend through `entryOpen()`. (2) Set `GxMinutesToNews = minutesToNews()`; if flat, set `GxInvalidate = false`; run `exitBar()`. (3) `if (!IsExist(2) || !IsExist(3)) { logMissingData("Data2 or Data3"); return; }`. (4) New closed 30-minute Data2 bar detection (once per Data1 bar). (5) Setup.

1. **Day reset and rolls.** On the first Data1 bar of a new trading day, clear the day's attempt flag; a pending limit that paused at the cut-off is kept (§5). On `rollResetOn(1)`, clear the cluster, its validity and any pending limit (`exitDisarm()` when `GxArmed` while flat). `StartCalc` clears all cluster state.
2. **Trend filter (§14 item 1).** The 60-minute engine is warm and `Structure(0) == EStructure.Up`. If the trend is lost while a cluster is pending or a limit rests, clear the cluster and cancel the limit (`trend-lost`).
3. **Cluster (§14 item 2).** On each new closed RTH 30-minute Data2 bar, while no cluster is tracked and the trend is up: `lb = HtfLadder(2, 0)`; skip if `lb == null`, `!lb.HasRows`, `lb.crossesRoll`, ATR14(30m) is not > 0, or the bar range > `PauseAtrLong` × ATR14(30m). Let `med` be the median of `lb.total` and `best` the row with the largest `total`. If `med > 0` and `lb.total[best] >= ClusterMultLong × med`, the cluster price is `lb.rows[best] × lb.tick`; the cluster must be strictly below the bar's close (a pullback level below price). One cluster at a time.
4. **Validity (§14 item 3).** On each later closed RTH 30-minute Data2 bar, count closes strictly `> cluster + DeltaTicksLong × tick`; a close not beyond resets the count. If any Data1 bar trades at or below the cluster (`Bars.Low[0] <= cluster`) before validation, the cluster is cleared (`touched-early`). When the count reaches `ValidCloses` (2), the cluster is valid; compute stop and target (§5) and arm the limit.
5. **Entry (primary, limit; §14 item 4).** Buy limit `PS12LE` (`m_leLmt`) at the cluster price, re-sent on every closed Data1 bar through `(entryOpen() ? m_leLmt : null)?.Send(cluster, m_q)` while pending and valid. Planned entry = cluster. First touch only: once price trades at or below the cluster while the limit is working, the touch is consumed whether or not the limit filled (a limit needs a trade-through to fill, Prog §7.9 item 4); an unfilled touch cancels the cluster (`touch-unfilled`).
6. **Entry (variant, confirmed HL).** When `EntryMode = HlConfirm`: no resting limit. After the first touch (`Bars.Low[0] <= cluster + δ`), the first completed RTH 5-minute bar whose low is strictly above the touch bar's low and whose close is above the cluster is the HL; market `PS12LE` on the next bar. The variant is a sweep cell.
7. **Gates.** No arm or send on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`). A limit is not sent while `entryOpen()` is false; it pauses (§5).
8. **Attempts.** One attempt per trading day, both sides together. Consumed when the limit fills, or by a `size-0` / `no-target` / `stop-beyond-entry` / `side-off` skip at the arm. A touch while paused, `trend-lost`, `touched-early` and roll clears do not count as attempts. An `event-blackout` or `news` block pauses the limit without consuming the attempt.
9. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`). `EntryMode` (nested `EEntryMode { Limit, HlConfirm }`, default `Limit`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Pending-limit lifecycle** | Direct lifecycle, no `sandboxBook()`. On each closed Data1 bar while a limit is pending: (a) fill check — position open → the limit filled; (b) if the limit was paused (cut-off, blackout or news) and is now resumable, **first resend after a pause:** if `Bars.Close[0] <= cluster` (long; `>= cluster` short), price is already at or through the cluster, so cancel with `trigger-passed` and `exitDisarm()` when `GxArmed` while flat, and the touch is consumed; (c) otherwise resend through `entryOpen()`; (d) `exitPlan` is called in the same `CalcBar` as the first `Send`, and again on a resend whenever `q != m_restQty || !GxArmed`. | Batch 11 NB2; AV-11 direct lifecycle |
| **Pause** | At the entry cut-off (`entryOpen()` false), or during `EventBlackout` / `newsWindow()`, the limit is not re-sent (paused). It resumes at the next RTH open (or when the blackout ends) while the cluster stays valid and the trend holds. A touch while paused consumes the cluster (`touch-while-paused`). | Prog §7.6 |
| **Initial stop** | The highest composite LVN whose `high` is below the cluster: stop = that LVN's `low` − 1 tick. No LVN below, or the composite crosses a roll → stop = cluster − `m_floorTicks` × tick. Widened to `m_floorTicks` ticks from the cluster when shorter. `PS12LS`. If the stop is not at least 1 tick below the cluster, skip `stop-beyond-entry`. | Cat. PS-12 "beyond the next LVN below the cluster (Dale/Levy), ≥ floor" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()`; the widening uses the stored `m_floorTicks`, never `optionalCostFloor(1)` on every bar as the port does (`:271`). A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | The last confirmed 60-minute pivot high; if none or not strictly above the cluster, skip `no-target` (cluster cleared). `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = target − cluster`. | Cat. PS-12 "prior swing high" |
| **Session flatten** | `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (15:55 ET, early-close aware). | Prog §7.6 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Cat. PS-12 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 0`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "PS12"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: buy limit `PS12LE` (`m_leLmt`) / sell limit `PS12SE` (`m_seLmt`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557`): `PS12LS` / `PS12SS`, `PS12LT1` / `PS12ST1` (unused), `PS12LT` / `PS12ST`, `PS12LX` / `PS12SX`, `PS12LF` / `PS12SF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (downtrend; mirror)
| Item | Short rule |
|---|---|
| Trend filter | 60-minute `Structure(0) == EStructure.Down`. |
| Cluster | Same pause and row test with `ClusterMultShort` / `PauseAtrShort`; the cluster must be strictly above the bar's close. |
| Validity | 2 later RTH 30-minute closes strictly `< cluster − DeltaTicksShort × tick`; a trade at or above the cluster before validation clears it. |
| Entry | Sell limit `PS12SE` at the cluster, first touch; variant: 5-minute LH after the touch, market. |
| Pause resume | First resend after a pause: cancel `trigger-passed` if `Bars.Close[0] >= cluster`. |
| Stop | The lowest composite LVN whose `low` is above the cluster: stop = that LVN's `high` + 1 tick, cost-floored. `PS12SS`. |
| Target | Last confirmed 60-minute pivot low, strictly below the cluster. `PS12ST`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 4`, the daily series on Data4, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, cluster, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) at the arm and on each pending bar. PS-12 is in `SizerBatch2` (`tests/SandboxCompile/Program.cs:491`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-12 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** RTH clusters, validity and entries from 09:45 ET until the entry cut-off (Prog §7.6a).
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`.
- **News.** Tier-1 `EventBlackout` −2/+10 min pauses the limit; `NewsExitMinutes` (default 0 = off) through `newsWindow()` and `GxConfig.NewsExitMinutes`.
- **Holidays.** No-RTH days produce no clusters. Early closes move the RTH value end, the flat-by and the entry cut-off; a 30-minute bar cut short by an early close is not a cluster or validity bar.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol); `rollResetOn(1)` clears the cluster and pending limit; no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); a composite with `crossesRoll` gives no LVN stop (floor stop instead); a ladder with `crossesRoll` is not a cluster.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `EntryMode` | enum `EEntryMode { Limit, HlConfirm }` | Limit | — | Limit, HlConfirm | Sweep axis (Cat. PS-12) | Dale limit at the cluster, or 5-minute HL after the touch |
| `ClusterMultLong` / `ClusterMultShort` | enum `EClusterMult { Two, Three }` | Two | × median row volume | Two, Three | Sweep axis (Cat. PS-12) | Cluster row threshold |
| `PauseAtrLong` / `PauseAtrShort` | double | 0.7 | × ATR14(30m) | > 0 | Fixed (Cat. PS-12) | Maximum bar range for a pause |
| `DeltaTicksLong` / `DeltaTicksShort` | int | 2 | ticks | ≥ 0 | Fixed | Distance beyond the cluster for validity closes |
| `ValidCloses` | int | 2 | 30-minute bars | ≥ 1 | Fixed (Cat. PS-12) | Validity closes |
| `CompositeSessions` | int | 20 | sessions | ≥ 1 | Fixed | Composite for the LVN stop |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
public enum EEntryMode { Limit, HlConfirm }                     // default Limit (Dale variant)
public enum EClusterMult { Two, Three }                         // default Two
```

Registered sweep = `ClusterMultLong` ∈ {Two, Three} × `EntryMode` ∈ {Limit, HlConfirm} → 4 cells (Cat. PS-12), per side (Prog §7.9 item 12).

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `EntryMode`, `ValidCloses`, `CompositeSessions` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `PS-12`. Per-line `File.AppendAllText` through the base trace.
- `PS-12 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `EntryMode`, `ClusterMultLong`, `Side`.
- `PS-12 CLUSTER time() px() rowVol() median() range() atr30()` when a cluster is found; `PS-12 VALID time() px() stop() target()` when validated.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `touched-early`, `touch-unfilled`, `touch-while-paused`, `trigger-passed`, `trend-lost`, `no-target`, `stop-beyond-entry`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `position-open`, `entry-cutoff`.
- `PS-12 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`). Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()` (`:206`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-12).** K-LM (limit vs confirmed), K-FL, and a 50%-retracement entry of the same swing as benchmark. **Kill:** not better than a plain 50% retracement entry of the same swing. Report longs and shorts separately (K-DR). The DV-04 S/R-flip confluence is reported, not required.
- **Off-MC tests** (new `tests/PS12Tests`, PS-25 / PS-07 layout): pure `internal static class _PS12Rules` outside `#if !PS12_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: cluster row exactly 2 × median accepted; pause range exactly 0.7 × ATR accepted; ladder without bid/ask still used; ladder across roll rejected; cluster not below the close rejected; two validity closes; close equal to cluster + δ resets; touch before validation clears; trend lost cancels pending limit; limit first touch filled; touch unfilled cancels; stop at LVN low − 1 tick; no LVN → floor stop; composite across roll → floor stop; target 60-minute swing high; no swing high above → skip; pause at cut-off and resume next RTH open; first resend after pause with close at or below cluster → `trigger-passed`; touch while paused consumes the cluster; roll reset clears cluster; HL variant; day reset keeps a paused limit; `StartCalc` reset; short mirror. Source checks in `tests/SandboxCompile/Program.cs`: `PortfolioFamily`, no-cost-row Warning once, order names, no `sandboxBook()`, no host exit orders.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 30-minute (Data2) + 60-minute (Data3) + daily (Data4, `AdvDataStream = 4`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-12 kill (not better than a plain 50% retracement entry of the same swing). `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_12_TrendClusterPullback.Strategy.CS` in place (§14 item 10); keep `[IOGMode(IOGMode.Disabled)]`; move exits to GX (`GxOrderPrefix = "PS12"; createGxOrders();`, `exitBar()`); drop the host exit orders, `sendExits`, `RestingEntry` / `sandboxBook()` and the `Ps12Config` class. Never add the file to `PLStudies.csproj`.
- [ ] `NeedsDaily = false`; keep Data2 = 30-minute, Data3 = 60-minute and the `Data2 or Data3` guard after the pending lifecycle and `exitBar()`; daily series on Data4 (`AdvDataStream = 4`); header §8: change "Further series: Not applicable unless the example names one." (`:45`) to "Data3 = 60-minute. Data4 = 1-day (AdvDataStream)."; `BarLadders` and `ExtraPriceAction` as the port; `DevelopingSource = Own`, `OwnProfileWindow = Rth` re-applied in `StartCalc`; RTH test by ET close time, not `IsRth()`; once-per-run `ensureFloor()`; event calendar in `Create()`; `newsWindow()`.
- [ ] Trend filter, cluster on total row volume, validity, limit lifecycle with pause / `trigger-passed`, HL variant, stop, target, short mirror (§3–§5a).
- [ ] `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxInvalidate = false` when flat.
- [ ] `Side` (nested `ESide`), `EntryMode` (nested `EEntryMode`), `ClusterMultLong` / `ClusterMultShort` (nested `EClusterMult`); Long/Short pairs; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`; `rollResetOn(1)` clears the cluster.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; `proposeSize` on the entry path; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Keep `NoEntryMinutesBeforeFlat` (input, constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; send every entry through `(entryOpen() ? m_leLmt : null)?.Send(` / `(entryOpen() ? m_seLmt : null)?.Send(`. PS-12 is already an own-entry study, so `cutHosts` / `cutOwn` are unchanged.
- [ ] `SandboxCompile` counts on `main` @ `e676ead` (counting run, 6073 checks passed): `:203` gate hosts found 78 (`>= 78`), `:233` gate hosts wired 85 (`>= 85`), `:256` resting-book `books` 32 (`>= 32`), `:384` `cutHosts` / `cutOwn` 72 / 42 (`>= 70` / `>= 35`), `:448` `sandboxBook` windows 80 (`>= 80`), `:985–986` `flatBy` / `gx` == 138, `:1058` `maxHold1 == 3`, `:1061` `holds == 35 && byHeader == 11`, `:1321` `gateHosts` 85 (`>= 85`), `cutHosts` 72 (`>= 72`), `d2Hosts` 103 (`>= 100`). Recompute at PR time. **PS-12 effect:** the port has no `hostGate` / `entryCutoff()`, so `:203`, `:233`, `:384` and `:1321` `gateHosts` / `cutHosts` are unchanged. Dropping `sandboxBook()` removes it from `:448` (80 → 79); `:256` is unchanged (the port never sets `m_resting.On = true`). The `logMissingData(` guards stay, so `d2Hosts` is unchanged. **`flatBy` / `gx`:** the port has no `ESessionExit.FlatBy` literal (host exits); the rebuild adds `GxConfig.SessionExit = ESessionExit.FlatBy;`, so `flatBy` / `gx` rise by 1 (138 → 139 if PS-12 lands alone; 140 if the A2-30 rebuild has already landed), and the equality thresholds at `:985–986` must be raised in the same PR, naming PS-12. `holds` unchanged. **Exactly at their floors on `e676ead`:** `:203` (78), `:233` (85), `:256` (32), `:448` (80), `:1321` `gateHosts` (85) and `cutHosts` (72). The PS-12 rebuild takes `:448` below its floor. The PR that takes a count below its floor lowers it, naming the strategy. The Batch 6 rebuild still to land (PS-20) and the Batch 10–11 rebuilds will shift these counts, so recompute on the `main` of the day.
- [ ] Add a dedicated PS-12 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, order names, cluster test without `HasBidAsk`, pending-limit lifecycle before `exitBar()`, `GxInvalidate` cleared when flat, `ensureFloor` once, no host exit orders, event calendar enabled).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: 60-minute structure up. Cluster: RTH 30-minute bar with a row ≥ 2 × median row volume (sweep 3), range ≤ 0.7 × ATR14(30m). Validity: 2 later 30-minute closes beyond cluster + 2 ticks. Entry: buy limit at the cluster, first touch (sweep: 5-minute HL after the touch). Stop: next composite LVN below − 1 tick, ≥ floor. Target: prior 60-minute swing high. Flat 15:55 ET. Short mirror.

## 14. Open decisions (Ettienne to confirm)

**10 open questions.** Each carries a recommended default; none is locked yet.
1. **Trend filter — PROPOSED – owner to confirm: 60-minute PRICEACTION `Structure(0)` = `Up` (long) / `Down` (short); losing the trend clears the cluster and cancels a pending limit.** (§4 step 2.)
2. **Cluster — PROPOSED – owner to confirm: closed RTH 30-minute Data2 bar whose largest total row volume ≥ `ClusterMultLong` (2; sweep {2, 3}) × the bar's median row volume, range ≤ 0.7 × ATR14(30m), cluster below the close; total row volume, not bid/ask only.** (§4 step 3.)
3. **Validity — PROPOSED – owner to confirm: 2 later RTH 30-minute closes strictly beyond cluster ± 2 ticks, with no touch before validation.** (§4 step 4.)
4. **Entry — PROPOSED – owner to confirm: primary = Dale buy limit at the cluster, first touch; sweep variant = 5-minute HL after the touch, market (`EntryMode`).** Alternative: confirmed HL as primary. (§4 steps 5–6.)
5. **Stop — PROPOSED – owner to confirm: next composite (20-session) LVN below the cluster, LVN low − 1 tick; floor stop when there is none or the composite crosses a roll; widened to the cost floor.** (§5.)
6. **Target — PROPOSED – owner to confirm: last confirmed 60-minute pivot high (`PriceActionFor(3, "trend60").LastHigh(0)`), skip if not above the cluster.** Alternative: the port's Data2 (30-minute) `LastHigh`. (§5.)
7. **Short side — PROPOSED – owner to confirm: mechanical mirror in a 60-minute downtrend, `Side` default `Both`.** Alternative: long only as the port. (§5a.)
8. **Data — PROPOSED – owner to confirm: keep Data2 = 30-minute and Data3 = 60-minute; daily series on Data4, `AdvDataStream = 4`.** (§2.)
9. **Sessions and pauses — PROPOSED – owner to confirm: RTH clusters, validity and entries only; a pending limit pauses at the 15:30 cut-off and resumes at the next RTH open while valid; on the first resend after a pause, cancel `trigger-passed` if `Bars.Close[0]` is at or through the cluster; a touch while paused consumes the cluster.** (§5, §7.)
10. **File — PROPOSED – owner to confirm: rebuild in place**, keeping `sandbox/_PS_12_TrendClusterPullback.Strategy.CS` and the class name, moving the exits to GX. (Current code.)

## 15. Sources
Cat. PS-12 (with merged DV-04), §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.57 §3–§8, §7.6a, §7.9; `specs/strategies/16-av-11-breakout-bar-avwap-pullback.md`; `specs/strategies/33-sw-06-weekly-ib-breakout-acceptance.md`; `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-12); the *Strategy-planning phase* Page queue row 38; code on `origin/main` @ `e676ead`: `_BarLadder.Function.CS`, `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_PriceActionEngine.Function.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_12_TrendClusterPullback.Strategy.CS`, `sandbox/_AV_11_BreakAvwapPullback.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| 60m trend state up | §4 step 2; §14 item 1 |
| 30m cluster ≥ 2 × median row, pause ≤ 0.7 × ATR30m | §4 step 3; §14 item 2 |
| Validity: 2 later 30m closes away | §4 step 4; §14 item 3 |
| First touch limit, or 5m HL | §4 steps 5–6; §14 item 4 |
| Stop beyond next LVN below, ≥ floor | §5; §14 item 5 |
| Target prior swing high | §5; §14 item 6 |
| Pause / resume `trigger-passed` | §5; §14 item 9 |
| Kill vs 50% retracement | §10; §11 |
| `SandboxCompile` counts | §12 |
