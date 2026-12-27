# PS-09 · IB C-period failure → IB midpoint — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, `PenIbLong` / `PenIbShort` 0.25 (the C-period penetration as a fraction of the IB range in the `IbFraction` cell). No 0–100 values and no /100 formulas. `DeltaTicksLong` / `DeltaTicksShort` (2) are ticks.

**Rev 1.2 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.2 locks the Batch 6 scope and all eight §14 recommended defaults with Ettienne's confirmation of 2026-12-27: every §14 item is marked **Locked (Ettienne, 2026-12-27)** with the confirmed default, and the body's former PROPOSED markers for those items now read locked; **0 open questions remain.** Rev 1.1 was merged to `main` in PR #259 (`8e53fd2`, which also carries the merged A2-12 rebuild, PR #258); Rev 1.2 is a small follow-up PR on that base. Docs only.

**Rev 1.1 (draft), Sunday 27 Dec 2026 (CT).** Folds in Coder's technical review of Draft PR #259 and refreshes the base to `origin/main` @ `434e300` (post-PR #257; `flatBy` / `gx` = 136, `gx` check at `tests/SandboxCompile/Program.cs:982`, `gx == flatBy` at `:983`; N1). I6: `IbFraction` penetration rounded up to whole ticks, at least 1 tick (§4 step 3). I7: unlisted `SandboxCompile` invariants added (§12). I8: invariant `HH:mm` log formatting (§9). N3: the `INVALIDATE` exit decision is cited at `_GenericExit.Strategy.CS:1506–1509` (§5). N4: threshold arithmetic (§12). N5: §14 item 1 names the paired `DeltaTicksLong` / `DeltaTicksShort`. N7: the header keeps the exact `:321` substring `// Chart: Data1 = 1-minute. Data2 = 30-minute` when Data3 is added (§2, §12, §13). The B1–B3 blockers and I1–I5, I9 apply to PS-06 / PS-20 only; PS-09 reads the IB from `Session.ibHigh` / `ibLow` (set on the 10:30 bar) and the closed 11:00 Data2 bar, not `Session.rthOpen`, and has no HL pivot, single-print zone or daily-stream read.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 6 spec for PS-09 (build-order row 19 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `434e300` (after PR #255 merged the Batch 5 specs, PR #256 merged the PS-07 rebuild and PR #257 merged the PS-08 / MT-03 rebuild, completing Batch 3): `specs/trading-idea-catalogue.md` (PS-09, PS-08, DV-23, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.39, `specs/strategies/11-ps-08-narrow-ib-extension.md` rev 1.4 and `14-dv-23-initial-balance-draw.md` rev 1.3 (IB conventions, `ibComplete` on the 10:30 bar), `specs/strategies/17-ts-06-overnight-inventory-correction.md` rev 1.3 (clock time stop through `GxInvalidate`, format), `/workspace/educator-notes/sandbox-studies/batch-02.md` and `recheck-vs-stack.md` (the C period is a 30-minute close, not a 1-minute wick), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_MtfMath.Function.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_09_IBCPeriod.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–5 review lessons are built in (explicit `FinalTargetUnit`, `BreakEven = Off`, `GxMinutesToNews = minutesToNews()`, `barMinutes(1)`, `XLong` / `XShort` pairs, explicit GX fields, `GxInvalidate` set before `exitBar()` for the clock exit, the own-entry `entryOpen()` pattern, `IsRollWindow(day) || rollOn(1)`, the event calendar enabled in `Create()` with `newsWindow()`, the pending-stop lifecycle, and `SandboxCompile` counts read from the live file). Rules the sources did not settle were marked **PROPOSED** and listed in §14 for Ettienne. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** Breakout buyers in the C period (10:30–11:00 ET, the first 30 minutes after the initial balance) are trapped when the C period trades beyond the IB but closes back inside it. Their exits push price back toward the IB midpoint (Cat. PS-09, "Why it might work").
- **Source.** R1 S2 (Cat. PS-09); Dalton IB / C-period framing as in PS-08 and DV-23.
- **Evidence.** **B (0)** descriptive: the C period fails on ~30% of days and the first IB break fails 34% of the time; the trade is untested. Trapped-trader flavour (Cat. PS-09).
- **Question this host answers:** after a failed C-period IB break, does a stop entry back toward the IB midpoint beat the same fade taken at a false IB edge (K-FL), net of costs?
- **Frequency (est.):** 4–6 per month (Cat. PS-09).
- **Trapped-trader round.** Cat. §2.6 holds trapped-trader entries (PS-09 among them) for their own round; the build queue nonetheless ranks PS-09 at row 19, so this spec builds it as a standalone host, and a marginal result is queued for that round (Cat. PS-09 "Kill").

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 5m/30m (Cat. PS-09). ES first; NQ as correlated replication (Prog §6 item 8).
- **Chart layout (as the sandbox port).** Data1 = @ES 1-minute, **Data2 = @ES 30-minute** (same symbol, 24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The C-period bar is the closed 30-minute Data2 bar that ends at 11:00 ET, as the port reads it (Coder 2026-11-22; `tests/SandboxCompile/Program.cs:318,321` check that PS-09 reads `HtfClosedBar(2,` and declares "Data2 = 30-minute"; both stay). Keep the `if (!IsExist(2)) { logMissingData("Data2"); return; }` guard **after** `exitBar()`, as the port; `d2Hosts` is unchanged.
- **Signal stream.** One evaluation, on the Data1 bar where the 11:00 ET Data2 bar is first seen closed. Entry, invalidation and the 13:30 time stop run on Data1. GX `ExitMarket.BarMinutes` is the Data1 minutes, `barMinutes(1)` (private helper as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1099`).
- **Bar time.** MultiCharts stamps a bar with its **end** time, so the 30-minute bar stamped 11:00 covers 10:30–11:00 (the C period) and the 1-minute bar stamped 10:30 is the last IB bar. Times are ET close times (`sessionClock`).
- **Data.** 1m · W-M (Cat. PS-09).

## Current code on `main` (checked on `origin/main` @ `434e300`)
`sandbox/_PS_09_IBCPeriod.Strategy.CS` (class `_PS_09_IBCPeriod`, base `_VolumeProfileFuturesBase`, 311 lines) is a 2026-11-15 sandbox port with later shared fixes (Coder 2026-11-22: the failure is the 30-minute C-period bar read through `HtfClosedBar`, not any 1-minute bar; #159 sizer; flat-by entry cut-off; the 2026-12-20 no-cost-row rule). It is **not** a full-spec build. No file derives from it or names the class outside its own file (`tests/SandboxCompile/Program.cs` lists it in `SizerBatch2`, `:486`, and names it in the `:294`, `:318` and `:321` checks). A 2023–2024 @ES mechanics run exists (`results/sandbox/slot-results.csv`, `_Test5`, 22 trades); it is not a performance read.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| IB | `Session.ibHigh` / `ibLow` once `Session.ibComplete` and `Session.IbRange > 0` (`_VolumeProfileFuturesBase.Strategy.CS:393–398,478`; `IbMinutes` 60, `:408`) | same (`Session.ibComplete`) |
| C-period bar | The closed Data2 30-minute bar whose ET close time is RthStart + 90 min (11:00), read once with `HtfClosedBar(2, 0, …)` | same (`newNativeBar()`, `m_cSeen`) |
| Failure (upside) | `cHigh >= ibHigh + pen` and `ibLow < cClose < ibHigh`; `pen` = `DeltaTicksShort` × tick (2) or `PenIbShort` × IB range (0.25) rounded up to whole ticks, at least 1 tick (I6), by `Penetration` (upside failure = short side; the long mirror uses `DeltaTicksLong` / `PenIbLong`; locked, §14 item 1) | `cHi > ibHigh && cClose < ibHigh` (no penetration threshold, no lower bound on the close) |
| Both sides on one bar | Skip (`both-sides`) (locked, §14 item 3) | upside wins (`sell = upFail`) |
| Entry (upside failure) | Sell-stop `PS09SE` 1 tick below the C-period bar's low (locked, §14 item 2) | same |
| Stop | C-period high + 1 tick, widened to `optionalCostFloor(1)` | same, `widen(…)` |
| Target | `TargetMode = IbMid`: (IBH + IBL) / 2; sweep `OppositeEdge`: IBL | IB midpoint; skip when not below the entry |
| Pending stop | Valid until `EntryEndHHMM` (12:00); cancelled on a Data1 close beyond the C-period extreme (locked, §14 item 4) | `RestingEntry` until the flat-by cut-off |
| Time stop | 13:30 ET clock exit through `GxInvalidate` (locked, §14 item 5) | `GxConfig.TimeStopMinutes = 150` (150 minutes after the fill, `_GenericExit.Strategy.CS`), not a 13:30 clock exit |
| Long side | Mirror of a downside failure (buy-stop above the C high) | same |
| Side | `Side` input, nested `ESide`, default `Both` | none |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`) | `RollDetection = Table` only; no roll-day gate |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"PS"` | no override (publishes `""`) |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (locked, §14 item 8)
- Keep the file and class name `sandbox/_PS_09_IBCPeriod.Strategy.CS` / `_PS_09_IBCPeriod` and rebuild it in place. No derived class depends on it.
- Replace `hostGate(bool buy)` / `entryCutoff()` with `entryOpen()`, replace `sandboxBook()` / `RestingEntry` with the direct pending-stop lifecycle (§5), drop `Gate`, `ExitMode` (`EGxPreset`, `honorExit()`) and the unused `nativeAtr` helper.

## 3. Engines
- **F-SESS.** `SessionStats Session`: `ibHigh`, `ibLow`, `ibComplete`, `IbRange` (`_VolumeProfileFuturesBase.Strategy.CS:393–398`). `ibComplete` becomes true on the bar whose ET time is at or after the IB end (`:478`), so it is true on the 10:30 bar, which is the last IB bar (`t <= ibEnd`, `:466`); PS-09 reads the IB only at 11:00, after the IB is final. `IsRth()`, `sessionClock`, `tradingDayKey`, `GlobexDate`.
- **M-MTF (Data2 C-period bar).** `HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v)` (`_CustomSignal.Strategy.CS:4037`) with the M-MTF closed-bar rule (`htfBarZeroClosed`, `:4024–4028`; `HtfClosedIndex`, `:4033`; `_MtfMath.ClosedIndex`): bar 0 is closed iff `Status == EBarState.Close`, or `Status == EBarState.None` and its time is not after the Data1 time; otherwise bar 1 is used. The C bar is the first closed Data2 bar seen with `sessionClock(t) == RthStart + 90 min`; a new-bar check on `t` (as the port's `newNativeBar()`) ensures one evaluation per session. If no Data2 bar stamped 11:00 is seen by the 11:05 Data1 bar (missing data), skip the day (`no-c-bar`). Typed `EBarState` compares only.
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`: `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650` (`EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;`), and the entry window uses a private `newsWindow()` helper as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069–1074`.
- **M-INSTR** for the cost floor and margin rows. No M-DAILY, PA or profile engine is needed (the daily series serves only `ThreeCap`'s ADV cap).
- **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (short shown, an upside failure, as the catalogue; the long mirror is written out in §5a)
All checks run on a closed Data1 bar.

**Intra-bar order (on each closed Data1 bar).** (1) Read the Data1 ET close time. (2) While in position, if the ET close time is at or after `TimeStopHHMM` (13:30), set `GxInvalidate = true`; while flat, `GxInvalidate = false`. (3) Set `GxMinutesToNews = minutesToNews()` and run `exitBar()`, so GX acts on the time stop on this bar. (4) Then the Data2 guard, the C-bar evaluation, the pending-stop logic and the entry.

1. **IB.** Wait until `Session.ibComplete` and `Session.IbRange > 0`. IBH = `Session.ibHigh`, IBL = `Session.ibLow`, `ib = IBH − IBL`, `mid = (IBH + IBL) / 2`.
2. **C-period bar.** On the Data1 bar where the closed Data2 bar stamped 11:00 ET (RthStart + 90) is first seen (§3), read its high `cH`, low `cL` and close `cC`. One evaluation per session.
3. **Penetration.** `pen = DeltaTicksShort × tick` (2 ticks) with `Penetration = Delta` (primary), or, with `Penetration = IbFraction` (sweep cell), `pen = Math.Max(1, Math.Ceiling(PenIbShort × ib / tick)) × tick` (0.25 × IB **rounded up to whole ticks, at least 1 tick**; I6), so a C-bar high exactly at `IBH + pen` qualifies deterministically and no floating-point fraction of a tick decides a day (locked, §14 item 1). The comparison uses the tick-rounded `pen`; the long mirror uses `PenIbLong` the same way.
4. **Failure.** Upside failure (short): `cH >= IBH + pen` and `IBL < cC < IBH` (the C period traded ≥ pen above the IB and closed back inside). Downside failure (long): `cL <= IBL − pen` and `IBL < cC < IBH`. If both hold on the same bar, skip (`both-sides`, locked, §14 item 3). Neither: skip (`no-failure`). A close at or beyond the far IB edge is not "back inside" (`no-failure`).
5. **Entry.** Sell-stop `PS09SE` (`m_seStp`) at `cL − 1 tick` ("under the C-period close bar", the 30-minute C bar itself; locked, §14 item 2), first sent on the evaluation bar, re-sent on every closed Data1 bar while pending (§5). Skip (`no-target`, consumes the day) when the target (§5) is not at least 1 tick below the planned entry; with `TargetMode = IbMid` this happens when the C bar's low is already at or below the IB midpoint + 1 tick.
6. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `day = tradingDayKey(Bars.Time[0])`, as `sandbox/_PS_24_OvernightBreak.Strategy.CS:763`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), after the entry cut-off (`entryOpen()` false), while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`). The shared 09:30–09:45 block does not bind (the first send is at 11:00).
7. **Attempts.** One attempt per session (one C period). The attempt is consumed when the stop is first armed, or by a `size-0` / `no-target` / gate skip on the evaluation bar.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).
9. **No trend-day filter.** The catalogue names trend days as the failure case but gives no filter, so none is added (locked, §14 item 6); the 13:30 time stop and the structural stop bound a trend-day loss.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Short: `cH + 1 tick`; long: `cL − 1 tick`; widened to `optionalCostFloor(1)` ticks from the planned entry when shorter. `PS09SS` / `PS09LS`. | Cat. PS-09 "C high + 1 tick (or floor)" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), once per run. No row in `InstrumentConfig.costs`: **one startup `Warning`**, keep running, stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | `TargetMode = IbMid` (primary): limit `PS09ST` at `mid`; `TargetMode = OppositeEdge` (sweep): IBL for a short, IBH for a long. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)`. A fill that gaps past the target is left to GX (`_GenericExit.Strategy.CS:862–866`). | Cat. PS-09 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Coder Batch 3 review B3 |
| **Time stop** | **13:30 ET** (Cat. PS-09). On the first closed Data1 bar at or after `TimeStopHHMM` (1330) ET while in position, the host sets `GxInvalidate = true` before `exitBar()`; GX exits at market next bar with reason `INVALIDATE` (the exit decision is `_GenericExit.Strategy.CS:1506–1509`; `GxInvalidate` is the property at `_CustomSignal.Strategy.CS:7536`; N3); the `PS-09 EXIT` line labels it `TIME`. `GxInvalidate = false` whenever flat. `GxConfig.TimeStopMinutes = 0` (the port's 150 counts from the fill, so a fill at 11:20 would exit at 13:50); do **not** set `GxConfig.FlatByHHMM = 1330`, which would move the entry cut-off. | Cat. PS-09; TS-06 / PS-07 pattern |
| **Session flatten** | 15:55 ET safety net (GX `FlatBy`, `GxConfig.FlatByHHMM = -1`); the 13:30 exit comes first. | Cat. §2.1 |
| **Pending stop-entry lifecycle** | On each pending bar, first the fill check: while flat, `armed && !GxArmed` means the stop filled and was stopped out on the same bar (`sandbox/_PS_07_OpenDrive.Strategy.CS:638`): the attempt is used. Then `proposeSize`; `exitPlan` with the first `Send` and again on a resend whenever `q != m_restQty \|\| !GxArmed` (`sandbox/_PS_24_OvernightBreak.Strategy.CS:918`). Re-send through `(entryOpen() ? m_seStp : null)?.Send(trigger, q)`. Cancel (stop re-sending, `exitDisarm()` when `GxArmed`, `PS-24:937`) when the Data1 ET close time passes `EntryEndHHMM` (12:00) unfilled (`expired`; a stop resent on the 12:00 bar may fill on 12:01), when a Data1 close is beyond the stop side of the C bar (short: `Close > cH`; long: `Close < cL`) (`invalidated`), or when a gate blocks the resend. The trigger is locked at the first send. | Coder Batch 3 review I4, R1 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "PS09"`. `GxMinutesToNews = minutesToNews()` before every `exitBar()` (helper as `PS-25:706,1062`). | Prog §7.1 |
| **Orders** | Entry: sell-stop `PS09SE` (`m_seStp`) / buy-stop `PS09LE` (`m_leStp`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557–7571`): `PS09LS` / `PS09SS`, `PS09LT1` / `PS09ST1` (unused), `PS09LT` / `PS09ST`, `PS09LX` / `PS09SX` (time stop, flat-by, news), `PS09LF` / `PS09SF`. The host creates no exit orders. Bar Magnifier off by default. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Long side, rule by rule (mirror of a downside failure, as the port)
| Item | Long rule |
|---|---|
| Failure | `cL <= IBL − pen` and `IBL < cC < IBH` (`pen` from `DeltaTicksLong` or `PenIbLong`). |
| Entry | Buy-stop `PS09LE` at `cH + 1 tick`; skip `no-target` when the target is not at least 1 tick above the planned entry. |
| Stop | `cL − 1 tick`, cost-floored. `PS09LS`. |
| Target | `IbMid`: `mid`; `OppositeEdge`: IBH. `PS09LT`. |
| Pending cancel | 12:00 ET, or a Data1 close below `cL`. |
| Time stop | 13:30 ET through `GxInvalidate`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 3`, §2). `sizerNeeds(SizerInputs.Of(...))` first in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`), on the arming bar and every pending bar.
- **Skipped entries** logged at Info with reason, risk$ and the binding cap or rule; never forced to 1.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-09 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Evaluation at the 11:00 ET C-period close; pending stop until 12:00 ET; time stop 13:30 ET; flat by 15:55 ET.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`, every entry through `(entryOpen() ? m_x : null)?.Send(`.
- **Early closes.** On a 13:00 ET (12:00 CT) early close (`_CmeHolidays`) the flat-by is 12:55 ET and the entry cut-off 12:30 ET, so the 12:00 pending window still fits and the 15:55 safety net becomes 12:55; the 13:30 time stop never fires on those days (the flat-by closes first).
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries (calendar enabled in `Create()`, §3); `NewsExitMinutes` (default 0 = off) through `newsWindow()`.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol); no entry on a roll-window day.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with the seven fields Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `Penetration` | enum `EPs09Pen { Delta, IbFraction }` | Delta | — | Delta, IbFraction | Sweep axis (Cat. PS-09) | How far beyond the IB the C bar must trade (§4 step 3) |
| `TargetMode` | enum `EPs09Target { IbMid, OppositeEdge }` | IbMid | — | IbMid, OppositeEdge | Sweep axis (Cat. PS-09) | Target (§5) |
| `DeltaTicksLong` / `DeltaTicksShort` | int | 2 | ticks | ≥ 1 | Fixed (Cat. §2.1 floor) | `pen` in the `Delta` cell |
| `PenIbLong` / `PenIbShort` | double | 0.25 | fraction of the IB range (0–1) | (0, 1] | Sweep cell | `pen` in the `IbFraction` cell, `Math.Max(1, Math.Ceiling(PenIb × ib / tick)) × tick` (I6) |
| `EntryEndHHMM` | int | 1200 | ET HHMM | valid HHMM, 1100 < value, and `EntryEndHHMM < TimeStopHHMM` (validation rejects otherwise) | Fixed | Last bar on which the stop is sent or resent |
| `TimeStopHHMM` | int | 1330 | ET HHMM | valid HHMM, 1100 < value < 1530 | Fixed (Cat. PS-09) | Clock time stop (`GxInvalidate`) |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }      // default Both
public enum EPs09Pen { Delta, IbFraction }           // default Delta (2 ticks)
public enum EPs09Target { IbMid, OppositeEdge }      // default IbMid
```

Registered sweep = `Penetration` ∈ {Delta, IbFraction 0.25} × `TargetMode` ∈ {IbMid, OppositeEdge} → 4 cells (Cat. PS-09).

### 8.2 Long / Short input pairs
`DeltaTicksLong` / `DeltaTicksShort` and `PenIbLong` / `PenIbShort` are Long/Short pairs named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). The enum inputs and the HHMM, session and sizer inputs are shared.

## 9. Logging
Prog §8, prefix `PS-09`. Per-line `File.AppendAllText` through the base trace.
- `PS-09 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `Penetration`, `TargetMode`, `Side`.
- `PS-09 CBAR day() ibHigh() ibLow() ib() cHigh() cLow() cClose() pen() result()` once per session at the C-period evaluation.
- `PS-09 SIGNAL side() trigger() stop() target()`; `journalArm` / `logSignal("PS-09", …)` for every armed signal, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day, with risk$ and the binding cap for sizer skips): `ib-not-ready`, `no-c-bar`, `no-failure`, `both-sides`, `no-target`, `expired`, `invalidated`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`.
- `PS-09 EXIT reason() px() R() mfe() mae()`; an `INVALIDATE` close at or after `TimeStopHHMM` is labelled `TIME`.
- **Time formatting (I8).** Every logged time (`time()`, C-bar and fill times) prints ET `HH:mm` with `TimeSpan.ToString(@"hh\:mm", CultureInfo.InvariantCulture)` (or `DateTime.ToString("HH:mm", CultureInfo.InvariantCulture)`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-09).** K-FL on the IB edges (the same C-period test against IB edges shifted by a distance-matched offset). **Kill:** ≤ 0 R; queue it for the trapped-trader round if marginal.
- **Off-MC tests** (new `tests/Ps09Tests`, PS-25 / PS-07 layout): pure `internal static class _Ps09Rules` outside `#if !PS09_OFFMC`, the strategy class inside it; `tests/Ps09Tests/gen.sh` copies the sandbox file into `Generated/` (`tests/RepoLintTests/Program.cs:305`). Cases: penetration in both cells (exactly `IBH + pen` qualifies, one tick less does not; `IbFraction` pen = `Math.Max(1, Math.Ceiling(PenIb × ib / tick)) × tick`, e.g. IB 9.75 pts on ES → 0.25 × 9.75 = 2.4375 → 10 ticks = 2.50; I6); close back inside (strictly between IBL and IBH); both-sides bar; entry at `cL − 1 tick` and `no-target`; stop and cost floor; `IbMid` / `OppositeEdge`; 12:00 expiry (a 12:00 resend may fill at 12:01) and the C-extreme cancel; 13:30 clock exit with `GxInvalidate` before `exitBar()`; `EntryEndHHMM < TimeStopHHMM` validation; HTF closed-bar rule (Status Close / None-with-time) on the 11:00 Data2 bar; missing C bar; long mirror; one attempt per session. `PortfolioFamily = "PS"`, the no-cost-row Warning-once and order names are source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute + 30-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-09 kill (≤ 0 R). `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_09_IBCPeriod.Strategy.CS` in place (§14 item 8); keep `[IOGMode(IOGMode.Disabled)]`, the header line containing the exact substring `// Chart: Data1 = 1-minute. Data2 = 30-minute` (`:321` `raw["PS_09"].Contains(...)`; N7 — when Data3 is added, append it after that text, e.g. `// Chart: Data1 = 1-minute. Data2 = 30-minute. Data3 = 1-day (AdvDataStream)`, never rewording or reordering the Data1 / Data2 part) and `HtfClosedBar(2,` (`:319`, in the `:318` loop); drop `Gate`, `ExitMode`, `honorExit()`, `RestingEntry` and `nativeAtr`. Never add the file to `PLStudies.csproj`.
- [ ] Keep the `IsExist(2)` / `logMissingData("Data2")` guard after `exitBar()`; daily series on Data3 (`AdvDataStream = 3`); event calendar in `Create()` as `PS-24:650`; `newsWindow()` as `PS-25:1069–1074`.
- [ ] C-bar evaluation, penetration modes, close-back-inside, both-sides skip, long mirror (§4, §5a).
- [ ] Intra-bar order: `GxInvalidate` for the 13:30 time stop set before `exitBar()`; `GxInvalidate = false` when flat; validation `EntryEndHHMM < TimeStopHHMM`.
- [ ] Stop entries `PS09SE` / `PS09LE`; pending-stop lifecycle per §5 (12:00 expiry, C-extreme cancel); `optionalCostFloor(1)`; target per `TargetMode` with `FinalTargetUnit = ETriggerUnit.Points`; `BreakEven = EBreakEven.Off`; `GxConfig.TimeStopMinutes = 0`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxConfig.NewsExitMinutes = NewsExitMinutes`; `mkt.BarMinutes = barMinutes(1)`; `GxConfig.FlatByHHMM = -1` (never 1330), `TimeStopBars = 0`, `MaxHoldDays = 0`.
- [ ] `Side` (nested `ESide`); Long/Short pairs `XLong` / `XShort`; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the `SizerBatch2` requirements (`tests/SandboxCompile/Program.cs:486`): `sizerNeeds(...)` first in `StartCalc`; the six sizer `[Input]`s with `_PortSize` defaults; `proposeSize` on the entry path; no `[Obsolete]` / `ESandbox` members; `Contracts.UserSpecified` entries with the quantity in `Send`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Replace `hostGate(bool buy)` / `entryCutoff()` with exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and `(entryOpen() ? m_seStp : null)?.Send(` / `(entryOpen() ? m_leStp : null)?.Send(`. PS-09 moves from `cutHosts` to `cutOwn` (`:380`; 77 / 37 on `434e300`).
- [ ] **`:294` resting-book side check.** `tests/SandboxCompile/Program.cs:294–295` requires `PS_09` to contain `m_restBuy` and never `m_restBuy = true` (the `sandboxBook()` side fix). The rebuild has no resting book, so the PS-09 PR removes `"PS_09"` from that array (leaving `"PS_23"`), with a comment naming the full-spec rebuild, as the AV-11 PR removes `AV_11` from `:296`.
- [ ] `SandboxCompile` counts in the PS-09 PR (live values on `main` @ `434e300`; recompute at PR time). Dropping `Gate` / `hostGate` / `entryCutoff()` removes PS-09 from `:203` (83, `>= 83`), `:232` (90, `>= 89`), `:1315` `gateHosts` (90, `>= 89`) and `cutHosts` (77, `>= 76`). Dropping `sandboxBook()` / `m_resting` removes PS-09 from `:255` (35, `>= 35`) and `:444` (84, `>= 84`). The PR that takes a count below its threshold lowers it, with a comment naming the strategy. **Threshold arithmetic (N4):** `:203` (83 vs `>= 83`), `:255` (35 vs `>= 35`) and `:444` (84 vs `>= 84`) are exactly at threshold on `434e300`, so every Batch 6 rebuild that leaves them lowers the threshold by one; `:232` (90 vs `>= 89`) and `:1315` (`gateHosts` 90 vs `>= 89`, `cutHosts` 77 vs `>= 76`) have 1 spare, so the first rebuild uses the spare and the next one lowers them. Unchanged: `:982` / `:983` `gx` == 136 and `gx == flatBy`, `:985` `mf` 13, `:1315` `d2Hosts` 104, `:1350` 12 / 14.
- [ ] Add a dedicated PS-09 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, `GxInvalidate` time stop and `TimeStopMinutes = 0`, no host exit orders, event calendar enabled).
- [ ] Existing `SandboxCompile` invariants the rebuild must keep (I7; line numbers on `434e300`): `:348–349` `[Input] public int NoEntryMinutesBeforeFlat` with `NoEntryMinutesBeforeFlat = 25;` in the `(object _ctx) : base(_ctx)` constructor, plus header §17 lines `// Input: NoEntryMinutesBeforeFlat` and `// Default: 25 minutes`; `:959` the flat-by path (`exitBar()`) runs before any `arm(` / entry or GX arm call in `CalcBar`; `:404` every Journal-level line written from `CalcBar` is guarded once per day or on change; `:690–706` the sizer probe calls `StartCalc` with `AdvDataStream = 2`, so `StartCalc` must not throw a `"SIZE …"` exception when `AdvDataStream == 2` (only the documented ADV warm-up skip, `size 0 (AdvWarmup)`). `:854` (`DevelopingSource` re-applied before `base.StartCalc()`) applies only if the rebuild sets `DevelopingSource`; PS-09 reads no profile, so it need not.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Signal: the 10:30–11:00 ET C-period 30-minute bar trades ≥ 2 ticks (or 0.25 × IB) beyond the IB and closes back inside. Entry: sell-stop 1 tick under the C bar (upside failure), valid to 12:00 ET. Stop: C high + 1 tick, floored. Target: IB midpoint (or opposite IB edge). Time stop 13:30 ET. Long mirror for a downside failure. Header §8 chart line (N7): `// Chart: Data1 = 1-minute. Data2 = 30-minute. Data3 = 1-day (AdvDataStream) …` — the leading substring `// Chart: Data1 = 1-minute. Data2 = 30-minute` stays byte-for-byte, as `tests/SandboxCompile/Program.cs:321` checks it.

## 14. Locked decisions (Ettienne, 2026-12-27)
**0 open questions remain.** All eight items are **Locked (Ettienne, 2026-12-27)** with the recommended default, by Ettienne's confirmation of 2026-12-27 of all recommended Batch 6 §14 defaults, which also confirmed the Batch 6 scope (PS-06, PS-09, PS-20, build-order rows 18–20).
1. **Penetration δ — Locked (Ettienne, 2026-12-27): 2 ticks (`Penetration = Delta`, paired `DeltaTicksLong` = 2 / `DeltaTicksShort` = 2),** the catalogue §2.1 δ floor, with 0.25 × IB (`PenIbLong` / `PenIbShort`, rounded up to whole ticks, at least 1 tick) as the sweep cell. The full §2.1 δ (max(2 ticks, 0.10 × ATR5)) would need a 5-minute series that the 1m / 30m chart does not carry; on ES 0.10 × ATR5 is about 1–2 ticks, so the 2-tick floor usually binds. Alternative: add a 5-minute Data series for ATR5. (§4 step 3.)
2. **Entry bar — Locked (Ettienne, 2026-12-27): the 30-minute C bar's low − 1 tick** (the port, "under the C-period close bar"). Alternative: the last 5-minute bar of the C period (10:55–11:00), which gives a nearer entry. (§4 step 5.)
3. **Both-sides C bar — Locked (Ettienne, 2026-12-27): skip the day (`both-sides`)** when the C bar fails on both IB edges. Alternative: the port, where the upside failure wins. (§4 step 4.)
4. **Pending stop — Locked (Ettienne, 2026-12-27): valid until 12:00 ET, cancelled on a Data1 close beyond the C-bar extreme** (above the C high for a short). Alternative: the port, resting until the flat-by entry cut-off. (§5.)
5. **Time stop — Locked (Ettienne, 2026-12-27): 13:30 ET clock exit through `GxInvalidate`,** not the port's 150 minutes from the fill. (§5.)
6. **Trend-day filter — Locked (Ettienne, 2026-12-27): none** (the catalogue names trend days as the failure case but gives no filter; the 13:30 exit and the stop bound the loss). (§4 step 9.)
7. **Long side and `Side` — Locked (Ettienne, 2026-12-27): keep the port's downside-failure mirror, `Side` default `Both`.** (§5a.)
8. **File — Locked (Ettienne, 2026-12-27): rebuild in place.** Rebuild `sandbox/_PS_09_IBCPeriod.Strategy.CS` in place, keeping the file and class name, Data2 = 30-minute and the `:318` / `:321` checks; drop `PS_09` from the `:294` check. (Current code; §12.)

## 15. Sources
Cat. PS-09, PS-08, DV-23, §2.1–2.3, §2.6; `specs/strategies/00-programme-overview.md` rev 1.39 §3–§8; `specs/strategies/11-ps-08-narrow-ib-extension.md` rev 1.4; `specs/strategies/14-dv-23-initial-balance-draw.md` rev 1.3; `specs/strategies/17-ts-06-overnight-inventory-correction.md` rev 1.3; `specs/m-port-spec.md`; `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-09), `recheck-vs-stack.md` (PS-09 row); code on `origin/main` @ `434e300`: `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_MtfMath.Function.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_09_IBCPeriod.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| C period (10:30–11:00) trades ≥ δ beyond the IB, closes back inside | §4 steps 2–4; §14 items 1, 3 |
| Sell-stop under the C-period bar | §4 step 5; §14 item 2 |
| Stop C high + 1 tick, floored | §5 |
| Target IB midpoint; time stop 13:30 | §5; §14 item 5 |
| Sweep penetration × target | §8.1 |
| `IbFraction` tick rounding (ceil, ≥ 1 tick) | §4 step 3; §8; §10 (I6) |
| Header `// Chart: Data1 = 1-minute. Data2 = 30-minute` substring kept | §2; §12; §13 (N7) |
| K-FL on IB edges; kill ≤ 0 R | §10; §11 |
| GX configuration, `SandboxCompile` counts and the `:294` check | §5; §12 |
