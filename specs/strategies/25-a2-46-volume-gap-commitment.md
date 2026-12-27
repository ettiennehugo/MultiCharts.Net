# A2-46 · Volume-gap commitment entry to the far node — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, `CommitDepthLong` / `CommitDepthShort` 0.15 (the catalogue's "closes ≥ 0.15×|G| inside G"), `GapFloorFracLong` / `GapFloorFracShort` 0.35 ("every row between them below 0.35× the smaller peak") and `T1ScalePct` 0.50 ("T1 50%"). No 0–100 values and no /100 formulas. `GapMinAtrLong` / `GapMinAtrShort` (1.0) is an ATR30 multiple and `StopAtrLong` / `StopAtrShort` (0.25) is an ATR5 multiple; neither is a percentage.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 8 spec for A2-46 (build-order row 25 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `0e0d1ae` (after PR #263 merged the DV-23 rebuild and PR #262 merged the locked Batch 7 specs): `specs/trading-idea-catalogue.md` (A2-46 with Analyst 2's specification, A2-27, PS-15, KD-10), `specs/strategies/00-programme-overview.md` rev 1.43, `specs/strategies/15-ps-22-composite-lvn-edge-rejection.md` (composite count and roll rules), `specs/strategies/22-sw-01-weekly-balance-break.md` rev 1.2 (overnight hold, `MaxHoldDays`, overnight entry policy), `/workspace/educator-notes/sandbox-studies/batch-00.md` (A2-46 port review) and `recheck-vs-stack.md` (owner 2026-11-22 "Keep all 5 holding overnight"), `results/sandbox/slot-results.csv` (A2-46 native rows), and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_A2_46_VolumeGapCommitment.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–7 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; closed-bar HTF ATR loops returning `NaN` in warm-up; the intra-bar order `exitBar()` → `!IsExist(2)` guard → new-bar detection → setup; composite used only with enough completed sessions; roll-safe multi-session state and overnight holds; overnight / Globex entry policy stated; `DailyConfig.dataStream` stated explicitly; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()` with `newsWindow()`; once-per-run `ensureFloor()`; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). Rules the sources did not settle are marked **PROPOSED** and listed in §14 for Ettienne. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A volume gap between two composite HVNs is a thin zone between two accepted areas. Keller B4 Ch 6.6: "enter on commitment, price closed inside the gap, not on approach… one bar of patience = thirty-fold geometry difference"; the far node is a "real destination, but not quickly" (Cat. A2-46).
- **Source.** Analyst 2 Rev 6, from Keller B4 Ch 6.6. Ratio 27 / 23 (exhibits, selected); destination control missing (Cat. A2-46).
- **Evidence.** **E (exhibit ratios, selected)** · original A2 grade C (Cat. A2-46).
- **Differs from:** A2-27 (prior-session two-component mixture void, 2 closes past the component edge) and PS-15 (a single LVN, entry at the midpoint). A2-46 uses **multi-session composite gaps between two KDE HVNs**, enters on the **first close inside the gap**, and targets the **far node** with a runner. If its trades overlap > 70% with A2-27's, keep only the better one (Cat. A2-46).
- **Question this host answers:** does a committed close inside a composite volume gap reach the far node more often than a committed close into a non-gap range of equal width? **Kill:** far-edge hit rate within the control CI; **or** commitment arm ≤ approach arm; **or** generic criteria (Cat. A2-46).
- **Gate (v2).** The A2-33 verdict for its level type must be positive before this runs (Cat. A2-46).
- **Frequency (est.):** 2–4 per month (Cat. A2-46).
- **Overlap (report only).** KD-10 (PS-25 node arm) is near this entry; trade overlap is reported descriptively (Cat. A2-46).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 10-session composite, 5m entry 09:45–14:30 (Cat. A2-46). ES first; NQ as correlated replication (Prog §6 item 8).
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 5-minute** (same symbol, same template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The port declares and reads Data2 = 5-minute through `HtfClosedBar(2, …)` (`sandbox/_A2_46_VolumeGapCommitment.Strategy.CS:42–44`, `:193–211`; pinned by `tests/SandboxCompile/Program.cs:319–321`). The rebuild keeps that and adds **Data4 = @ES 30-minute** only if the runner exit uses 30-minute closes (§5); with the recommended runner exit (§14 item 5) Data4 is not needed. The `if (!IsExist(2)) { logMissingData("Data2"); return; }` guard moves **after** `exitBar()` and **before** any `HtfClosedBar(2, …)` call, new-bar detection included (Batch 7 review B2; §4 intra-bar order). The port calls `newNativeBar()` (`:223`), which calls `HtfClosedBar(2, 0, …)` (`:196`), **before** its guard (`:229`), and returns before `exitBar()` when `sandboxBook()` is true (`:217`).
- **Signal stream.** The 5-minute closes and ATR5 come from Data2. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`, not 5.
- **Bar time.** MultiCharts stamps a bar with its **end** time, so the 5-minute bar stamped 09:45 covers 09:40–09:45. Windows are tested on ET close times (`sessionClock`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373`). A 5-minute Data2 bar is a signal bar only when its ET close time is in (09:30, 16:00] and inside the entry window. The port returns early on `!IsRth()` (`:226`).
- **Data.** 1m · W-M; multi-session statistics reset at roll splices (A2-39) (Cat. A2-46).

## Current code on `main` (checked on `origin/main` @ `0e0d1ae`)
`sandbox/_A2_46_VolumeGapCommitment.Strategy.CS` (class `_A2_46_VolumeGapCommitment`, base `_VolumeProfileFuturesBase`, 356 lines) is a 2026-11-15 sandbox port with later shared fixes (Coder 2026-11-22: Data2 5-minute closes through `HtfClosedBar`, Own RTH composites, overnight hold kept by owner decision; #159 sizer; the 2026-12-20 no-cost-row rule). It is **not** a full-spec build. No file derives from it or names the class outside its own file. Native rows in `results/sandbox/slot-results.csv` (`_Test10`, @ES 2023–2024) show 12 trades, none held overnight.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Composite | Last `CompositeSessions` (10) completed Own RTH profiles, used only when 10 exist and `crossesRoll` is false (PROPOSED, §14 item 1) | `Composite(1, 10)` (`:259`), which merges whatever exists |
| Gap | Adjacent composite HVNs P_lo < P_hi by `peak`, every composite row strictly between the two peaks below `GapFloorFracLong` × the smaller `peakVol` (0.35; sweep 0.25), edges = `Node.high` of the lower and `Node.low` of the upper node, \|G\| ≥ `GapMinAtrLong` × ATR30 (1.0) (PROPOSED, §14 item 2) | adjacent nodes by `low`, gap = `nodes[i+1].low − nodes[i].high` ≥ ATR30; the 0.35 row test is not applied (header assumption, `:15`, `:262–269`) |
| Gap choice | Largest \|G\| among qualifying gaps (port) | largest (`:269`) |
| Commitment (long) | First closed 5m close ≥ `m_lo + CommitDepthLong × \|G\|` (0.15; sweep {0.10, 0.15, 0.25}) and < `m_hi`, previous closed 5m close < that level and the previous close at or above the lower node's area (PROPOSED, §14 item 3) | `c5 >= m_lo + 0.15 * g && c5 < m_hi && prev5 < m_lo + 0.15 * g` (`:234`) |
| Window | 5m closes with ET close in [09:45, 14:30] | `tod >= m_rthStart + 15 min && tod <= m_rthStart + 5 h` (`:228`) |
| Entry | Market next bar `A246LE` | market next bar through `hostGate(true)` (`:243`) |
| Stop | Lower gap edge − `StopAtrLong` × ATR5 (0.25), widened to the cost floor | same (`:238–239`) |
| Targets | T1 50% at the far gap edge − 1 tick; runner exits on a 5-minute close back inside G after trading beyond the far peak, or at the time stop (PROPOSED, §14 item 5) | T1 1 lot at far edge − 1 tick, other lot target at the far peak; no runner (`:289–305`) |
| Hold | Overnight, `MaxHoldDays = 1`: exit at the next trading session's flat-by cutoff (owner 2026-11-22) | `HoldOvernight`, `MaxHoldDays = 1` (`:241`, `:302`) |
| Attempts | One attempt per trading day (port) | `m_done` per day |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); composite across a splice gives no setup; GX `RollExit = FlattenBeforeSplice` | `rollSkip()` |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"PS"` (PROPOSED, §14 item 8) | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (PROPOSED, §14 item 9)
- Keep the file and class name `sandbox/_A2_46_VolumeGapCommitment.Strategy.CS` / `_A2_46_VolumeGapCommitment` and rebuild it in place. No derived class depends on it.
- Replace `hostGate(bool buy)` / `entryCutoff()` with the own-entry `entryOpen()` pattern, replace `sandboxBook()` / `RestingEntry` with a plain per-day attempt flag, and drop `Gate` and `ExitMode` (`EGxPreset`, `honorExit()`).
- Add `[Input] public int NoEntryMinutesBeforeFlat` (default 25) with its header §17 block: the port has none because `A2_46` is in `holdWindowExempt` (`tests/SandboxCompile/Program.cs:345`) while it uses `hostGate`.

## 3. Engines
- **F-COMP / F-HVN.** `VpExtra Composite(int stream, int n)` (`_VolumeProfileBase.Strategy.CS:1288`) merges the last `n` completed profiles from `migrationProfiles`; on `_VolumeProfileFuturesBase` with `OwnProfileWindow = Rth` and `DevelopingSource = Own` those are the completed Own RTH profiles, partial sessions removed (`_VolumeProfileFuturesBase.Strategy.CS:539–547`). `Composite` merges whatever completed profiles exist and returns `null` only when there are none (`:1288–1311`), so the composite is used only when `migrationProfiles(1, CompositeSessions)` returns `CompositeSessions` profiles, else skip `warmup` (PS-22 spec 15 I2). It sets `e.crossesRoll` when any merged profile crosses a roll splice (`:1302–1303`). `e.hvns` is `List<Node>` with `low`, `high`, `peak`, `peakVol` (`:83–90`, `:196`); `e.levels` is `List<LevelVol>` with `price` and `total` (`:254–259`). `DevelopingSource` and `OwnProfileWindow` are `[Input]`s, so `Create()` sets `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` and `StartCalc` re-applies both **before** `base.StartCalc()` (as the port, `:174`, `:187`; `tests/SandboxCompile/Program.cs:855`).
- **ATR5 (closed bars).** Simple mean of the last 14 closed 5-minute true ranges from PS-19's closed-bar loop over `HtfClosedBar(2, k)` / `(2, k + 1)` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:558–572`), `NaN` in warm-up, never `averageTrueRange(BarsOfData(2), …)`. The port's `nativeAtr(14)` (`:201–211`) is the same loop. **Globex bars:** Data2 is the 24-hour series, so ATR5 includes overnight and pre-open bars; intended, as PS-19 and VW-03.
- **ATR30 (closed bars).** Simple mean of the last 14 true ranges of clock-aligned 30-minute bars built from the six consecutive closed 5-minute Data2 bars ending at HH:00 or HH:30, with the previous 30-minute bar's close, `NaN` until 15 such bars exist; 24-hour bars included, as ATR5. The port's `blockAtr(30, 14)` (`:245–256`) uses high − low of Data1 blocks ending at the current bar, without the previous close.
- **F-SESS.** `sessionClock`, `tradingDayKey`, `GlobexDate`, `IsRollWindow`. `IsRth()` is not used for the RTH test (§2).
- **M-DAILY.** Not used: A2-46 reads no daily ATR. `NeedsDaily` stays `false` and `DailyConfig.dataStream` is left at its default; Data3 serves only `ThreeCap` through `AdvDataStream = 3`.
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`. The `NewsExitMinutes` entry window is a private `newsWindow()` helper as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. `PriceAction` is not used and not changed. `_TodNormaliser` and `_DvpEngine` are not used.
- **Deep look-back.** The port calls `requireRing(1, 2000, "A2-46 lookback")` (`:187`) for `blockAtr`. The rebuild reads Data2 through `HtfClosedBar`, so it drops the ring unless a later change reads Data1 history past `MaxBarsBack`.

## 4. Entry rules (long shown, gap entered from below; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`); the 5-minute logic runs once per new closed Data2 bar.

**Intra-bar order (on each closed Data1 bar; Batch 7 review B2, matching `sandbox/_PS_19_PoorHighRun.Strategy.CS:505–517`).** (1) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (2) Then the Data2 guard: `if (!IsExist(2)) { logMissingData("Data2"); return; }`, before any `HtfClosedBar(2, …)` call. (3) Then detect whether a new 5-minute Data2 bar has closed and keep that result in one new-bar flag. (4) Then, while in a position, the runner exit check (§5). (5) Then the setup and the entry, reusing the same new-bar flag.

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), clear the attempt flag and read the composite (step 2).
2. **Composite and gap (PROPOSED, §14 items 1–2).** If `migrationProfiles(1, CompositeSessions)` has fewer than `CompositeSessions` profiles, no gap today (`warmup`). Else `comp = Composite(1, CompositeSessions)`; if `comp` is null or `comp.crossesRoll`, no gap today (`no-composite` / `composite-crosses-roll`). Sort `comp.hvns` by `peak`. For each adjacent pair P_lo < P_hi: the gap G = [lo, hi] with lo = lower node's `high`, hi = upper node's `low`; \|G\| = hi − lo. Qualifies when \|G\| ≥ `GapMinAtrLong` × ATR30 (ATR30 not `NaN` and > 0) **and** every `comp.levels` row with P_lo < `price` < P_hi has `total` < `GapFloorFracLong` × min(lower `peakVol`, upper `peakVol`) (0.35). Take the qualifying gap with the largest \|G\|.
3. **Commitment (long; PROPOSED, §14 item 3).** On a new closed 5-minute bar: `c5 >= lo + CommitDepthLong × |G|` (0.15, inclusive as the catalogue's "≥"), `c5 < hi`, previous closed 5-minute close `prev5 < lo + CommitDepthLong × |G|` (first commitment), and `prev5 >= ` lower node's `low` (price comes from the lower node, not from far below it).
4. **Window.** 5-minute ET close time in [09:45, 14:30] (`WindowStartHHMM` 0945, `WindowEndHHMM` 1430). The shared 09:30–09:45 block is covered: a 09:45 close is the first allowed bar.
5. **Entry.** Market order `A246LE` (`m_le`) at the close of the signal's Data1 bar, filled at the next bar's open. The planned entry for sizing, stop and targets is the 5-minute signal close.
6. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), after the entry cut-off (`entryOpen()` false), while a position is open (including an overnight hold from the previous session), when the day's attempt is used, or when `Side` blocks the side (`side-off`).
7. **Attempts.** One attempt per trading day, both sides together. Consumed when the entry is sent, or by a `size-0` / `no-target` / `stop-beyond-entry` / gate skip at the signal.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = lo − `StopAtrLong` × ATR5 (0.25) at the signal, widened to `m_floorTicks` ticks from the planned entry when shorter. `A246LS`. If the stop is not at least 1 tick below the planned entry, skip `stop-beyond-entry`. | Cat. A2-46 "lower gap edge − 0.25×ATR(14, 5m)" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()` as PS-19 (`sandbox/_PS_19_PoorHighRun.Strategy.CS:767–770`); the widening uses the stored `m_floorTicks`, never `optionalCostFloor(1)` on every `widen()` as the port does (`:274–283`). A symbol with no row in `InstrumentConfig.costs` logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **T1** | Limit `A246LT1` at hi − `TargetOffsetTicksLong` × tick (1). `GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner`, `GxConfig.T1Unit = ETriggerUnit.Points`, `GxConfig.T1Value = \|T1 − plannedEntry\|`, `GxConfig.T1ScalePct = T1ScalePct` (0.50). | Cat. A2-46 "T1 50% at the upper gap edge − 1 tick" |
| **Runner (PROPOSED, §14 item 5)** | No fixed runner target: `GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = 0`, which leaves the final target off for a scale-out runner (`FinalOn = Config.FinalTargetValue > 0 || …SingleTarget`, `_GenericExit.Strategy.CS:592`, and a non-positive value turns it off, `:603`). The runner is managed by the strategy: once a closed bar has traded at or beyond the far peak P_hi (`high >= P_hi`), the first later closed 5-minute bar whose close is back inside G (`close < hi`) sets `GxInvalidate = true` before the next `exitBar()`; GX exits at market next bar and logs `INVALIDATE`. The strategy logs `RUNNER-BACK-IN-GAP`. Before P_hi is reached the runner keeps the initial stop. The catalogue's "T2 25% at P_hi" and "runner trails at the far gap edge" cannot both be sent: GX has one T1 and one runner target (`ETargetMode`, `_GenericExit.Strategy.CS:14`), and the book says the far node is "a destination, not stopping point". | Cat. A2-46 |
| **No target behind entry** | If T1 is not at least 1 tick above the planned entry, skip `no-target`. | spec 11 §5 |
| **Break-even** | None. `GxConfig.BreakEven = EBreakEven.Off`. | Cat. A2-46 (no break-even) |
| **Time stop (PROPOSED, §14 item 6)** | `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays = 1`: exit at the flat-by cutoff of the next open trading date after the entry session (`_GenericExit.Strategy.CS:1238–1241`), i.e. "end of session + 1". `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`. | Cat. A2-46; owner 2026-11-22 |
| **Roll while held** | GX default `RollExit = ERollExit.FlattenBeforeSplice` (`_GenericExit.Strategy.CS:79`) closes a held position before a contract splice. | GX default |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 1`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "A246"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. `GxInvalidate = false` when flat. `exitPlan` on the signal bar with planned entry = signal close. | Prog §7.1 |
| **Orders** | Entry: market `A246LE` (`m_le`) / `A246SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557–7572`): `A246LS` / `A246SS`, `A246LT1` / `A246ST1`, `A246LT` / `A246ST`, `A246LX` / `A246SX`, `A246LF` / `A246SF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (mechanical mirror, gap entered from above; catalogue "Mirror short")
| Item | Short rule |
|---|---|
| Commitment | `c5 <= hi − CommitDepthShort × \|G\|`, `c5 > lo`, `prev5 > hi − CommitDepthShort × \|G\|`, and `prev5 <=` upper node's `high`. |
| Entry | Market `A246SE` next bar. |
| Stop | hi + `StopAtrShort` × ATR5, cost-floored. `A246SS`. |
| T1 | `A246ST1` at lo + `TargetOffsetTicksShort` × tick, `T1ScalePct`. |
| Runner | Once a closed bar has traded at or below P_lo, the first later closed 5-minute close back inside G (`close > lo`) sets `GxInvalidate`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 3`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)`, on the signal bar. The T1 / runner split follows q and `T1ScalePct`; a 1-lot q follows `SingleLotMode = ExitAtT1`.
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }` (PROPOSED, §14 item 8). A2-46 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Signals on 5-minute closes from 09:45 to 14:30 ET.
- **Entry cut-off and overnight entry policy (PROPOSED, §14 item 7).** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`. `entryOpen()` alone only blocks 15:30–18:00 ET and reopens at 18:00 ET, and the port's `entryCutoff()` never blocked `HoldOvernight` entries (`:320`). Entries are RTH-only anyway, because signals are taken only on 5-minute bars with ET close in [09:45, 14:30]; no Globex entry is possible. The port is exempt from `NoEntryMinutesBeforeFlat` only while it uses `hostGate` (`holdWindowExempt`, `:345`); once it uses `entryOpen()`, `A2_46` is not in `ownWindowExempt` (`:346`), so it must pass `NoEntryMinutesBeforeFlat`.
- **Hold.** Overnight to the next session's flat-by cutoff (`MaxHoldDays = 1`).
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries; `NewsExitMinutes` (default 0 = off) through `newsWindow()`.
- **Holidays.** A no-RTH day produces no completed RTH profile; the composite counts completed RTH sessions.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day; a composite across a splice gives no setup; GX flattens a held position before a splice.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `CompositeSessions` | int | 10 | sessions | 2–60 | Fixed (Cat. A2-46) | Sessions in the composite |
| `CommitDepthLong` / `CommitDepthShort` | double | 0.15 | fraction of \|G\| (0–1) | (0, 1); sweep {0.10, 0.15, 0.25} | Sweep axis (Cat. A2-46) | Close this far inside the gap |
| `GapFloorFracLong` / `GapFloorFracShort` | double | 0.35 | fraction of the smaller peak volume (0–1) | (0, 1); sweep {0.25, 0.35} | Sweep axis (Cat. A2-46) | Rows between the peaks must be below this |
| `GapMinAtrLong` / `GapMinAtrShort` | double | 1.0 | × ATR30 | > 0 | Fixed (Cat. A2-46) | Minimum gap width |
| `StopAtrLong` / `StopAtrShort` | double | 0.25 | × ATR5 | ≥ 0 | Fixed (Cat. A2-46) | Stop beyond the near gap edge |
| `TargetOffsetTicksLong` / `TargetOffsetTicksShort` | int | 1 | ticks | ≥ 0 | Fixed (Cat. A2-46) | T1 inside the far gap edge |
| `T1ScalePct` | double | 0.50 | fraction (0–1) | (0, 1] | Fixed (Cat. A2-46) | Share closed at T1 |
| `WindowStartHHMM` | int | 0945 | ET HHMM | valid HHMM | Fixed (Cat. A2-46) | First signal bar close; `StartCalc` throws `ArgumentException` if invalid |
| `WindowEndHHMM` | int | 1430 | ET HHMM | valid HHMM, after `WindowStartHHMM` | Fixed (Cat. A2-46) | Last signal bar close; `StartCalc` throws `ArgumentException` if invalid |
| `MaxHoldSessions` | int | 1 | trading sessions | 1–5 | Fixed (Cat. A2-46) | GX `MaxHoldDays` |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
```

Registered sweep = `CommitDepthLong` / `CommitDepthShort` ∈ {0.10, 0.15, 0.25} × `GapFloorFracLong` / `GapFloorFracShort` ∈ {0.35, 0.25} → 6 cells (Cat. A2-46).

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `CompositeSessions`, `T1ScalePct`, the HHMM window inputs, `MaxHoldSessions` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `A2-46`. Per-line `File.AppendAllText` through the base trace.
- `A2-46 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `CompositeSessions`, `CommitDepth`, `GapFloorFrac`, `Side`.
- `A2-46 GAP day() compositeSessions() hvns() gaps() lo() hi() pLo() pHi() atr30() crossesRoll()` once per trading day.
- `A2-46 SIGNAL side() time() c5() prev5() lo() hi() commit() stop() t1()` and `journalArm` / `logSignal("A2-46", …)` for every signal, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `no-composite`, `composite-crosses-roll`, `no-gap`, `no-target`, `stop-beyond-entry`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `entry-cutoff`.
- `A2-46 EXIT reason() px() R() mfe() mae()`; the runner exit writes `RUNNER-BACK-IN-GAP` when it sets `GxInvalidate = true`, while GX logs `INVALIDATE`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:405`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. A2-46).** (1) Destination control: P(reach far edge | committed) vs P(reach an equally distant arbitrary price | committed into a non-gap range of equal width), offline. (2) Approach-entry arm (limit at the near edge) for the "one bar of patience" claim. (3) Speed: bars per row inside the gap vs in nodes (not required). (4) A2-27 overlap and KD-10 overlap, report only.
- **Off-MC tests** (new `tests/A246Tests`, PS-25 / PS-07 layout): pure `internal static class _A246Rules` outside `#if !A246_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: composite needs 10 sessions; `crossesRoll` skip; row test at exactly 0.35 × smaller peak rejected; gap width at exactly 1.0 × ATR30 accepted; largest gap chosen; commitment at exactly 0.15 × \|G\| accepted; previous close already committed rejected; close at or beyond the far edge rejected; previous close below the lower node's `low` rejected; window bounds inclusive; stop; cost floor; T1; runner exit only after P_hi traded; `MaxHoldDays = 1`; one attempt per day; short mirror; ATR `NaN` in warm-up. Source checks in `tests/SandboxCompile/Program.cs`: `PortfolioFamily`, no-cost-row Warning once, order names, header hold line.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 5-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. A2-46 kill (§1). `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_A2_46_VolumeGapCommitment.Strategy.CS` in place (§14 item 9); keep `[IOGMode(IOGMode.Disabled)]`; drop `Gate`, `ExitMode` (`EGxPreset`), `honorExit()`, `RestingEntry` / `sandboxBook()`. Never add the file to `PLStudies.csproj`.
- [ ] Data2 = 5-minute read through `HtfClosedBar(2, …)` (keep `:319` and the header line `// Chart: Data1 = 1-minute. Data2 = 5-minute`, `:321`); `IsExist(2)` guard after `exitBar()` and before the first `HtfClosedBar(2,`; `exitBar()` before any early return; daily ADV on Data3; `DevelopingSource = Own`, `OwnProfileWindow = Rth` in `Create()` and re-applied in `StartCalc` before `base.StartCalc()`; ATR5 / ATR30 closed-bar loops, `NaN` in warm-up; once-per-run `ensureFloor()`; event calendar in `Create()`; `newsWindow()`; `ArgumentException` for `WindowStartHHMM` / `WindowEndHHMM`.
- [ ] Composite count, gap definition with the row test, commitment, window, short mirror (§4, §5a).
- [ ] Market entries `A246LE` / `A246SE`; `exitPlan` on the signal bar; stop; T1 50%; runner exit through `GxInvalidate`; `BreakEven = EBreakEven.Off`; `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays = MaxHoldSessions` (1); keep the header line `// Exit orders: … MaxHoldDays is 1. … MaxHoldDays 1 closes it at the next trading session's flat-by cutoff (session end minus 5 minutes, early-close aware; an evening entry belongs to the next trading date) … (owner decision 2026-11-22: keep holding overnight)` (`:67`), which `HoldChecks` reads (`:1055`).
- [ ] `Side` (nested `ESide`); Long/Short pairs; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; `proposeSize` on the entry path; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Replace `hostGate(bool buy)` / `entryCutoff()` with exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; add `[Input] public int NoEntryMinutesBeforeFlat` with constructor default 25 and header §17 lines; send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`. A2-46 moves from `cutHosts` to `cutOwn` (`:381`).
- [ ] `SandboxCompile` counts in the A2-46 PR (live on `main` @ `0e0d1ae`, counting run): `:203` 81 (`>= 81`), `:233` 88 (`>= 88`), `:256` 35 (`>= 35`), `:381` `cutHosts` / `cutOwn` 75 / 39, `:445` 83 (`>= 83`), `:982` / `:983` `flatBy` / `gx` == 137, `:986` `mf` 12 (`>= 12`), `:1055` `maxHold1` == 3, `:1058` `holds == 35 && byHeader == 11`, `:1317` `gateHosts` 88, `cutHosts` 75, `d2Hosts` 102 (`>= 100`), `:1352` `sideWired` / `sideHosts` 12 / 14. Recompute at PR time. Dropping `Gate` / `hostGate` / `entryCutoff()` removes A2-46 from `:203`, `:233`, `:1317` `gateHosts` and `cutHosts`. Dropping `sandboxBook()` removes it from `:445` but not `:256` (the port sets `m_resting.On = false` only, `:220`). **`flatBy` / `gx`:** the port never contains the literal `ESessionExit.FlatBy` (it sets `HoldOvernight` unconditionally, `:302`), so it is not counted in `flatBy` / `gx` and the rebuild leaves them unchanged. **Holds:** A2-46 is one of the 35 `holds` and one of `HoldApprovedByOwner` (`:992`), counted in `approved`; keeping `HoldOvernight` keeps `:1058` and `:1055` (`maxHold1` == 3: A2-46, SW-05, YV-10). **`:960`** (flat-by path before any `arm(`) runs only for files containing `ESessionExit.FlatBy`, so it does not cover A2-46; the A2-46 block pins that `exitBar()` runs before any entry `Send` / `exitPlan` in `CalcBar`. **Threshold arithmetic:** `:203`, `:233`, `:256`, `:445` and `:1317` `gateHosts` / `cutHosts` are exactly at threshold on `0e0d1ae`; the PR that takes a count below its threshold lowers it, naming the strategy.
- [ ] Add a dedicated A2-46 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, `HoldOvernight` with `MaxHoldDays`, `exitBar()` before entries, `NoEntryMinutesBeforeFlat` declared, RTH test not `IsRth()`, ATR through `HtfClosedBar(2,`, `IsExist(2)` guard after `exitBar()`, `ensureFloor` once, composite session count checked).
- [ ] Existing invariants: `:855` Own source re-applied; `:405` Journal guard; sizer probe `:690–707` with `AdvDataStream = 2` (stub `MaxDataStream` is 4).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Gap: two adjacent HVNs of the 10-session composite with every row between their peaks below 0.35 × the smaller peak, width ≥ 1.0 × ATR30. Entry: price comes from the lower node and a closed 5-minute bar closes ≥ 0.15 × gap width inside the gap, 09:45–14:30 ET; market next bar. Stop: lower gap edge − 0.25 × ATR5, floored. Targets: T1 50% at the upper gap edge − 1 tick; runner exits on a close back inside the gap after trading beyond the far peak. Time stop: end of session + 1 (overnight, `MaxHoldDays = 1`). Mirror short.

## 14. Open questions / proposed defaults

**9 open questions.** All items are PROPOSED for Ettienne's confirmation; the Batch 8 scope is also open for confirmation.
1. **Composite — PROPOSED: 10 completed RTH sessions, used only when 10 exist and the composite does not cross a roll splice.** Alternative: the port, which merges whatever exists. (§4 step 2.)
2. **Gap definition — PROPOSED: adjacent composite HVNs by `peak`, every composite row strictly between the peaks below 0.35 × the smaller `peakVol`, edges = lower node's `high` and upper node's `low`, width ≥ 1.0 × ATR30; largest qualifying gap.** Alternative: the port, without the 0.35 row test. (§4 step 2.)
3. **Commitment — PROPOSED: first closed 5-minute close ≥ 0.15 × |G| inside the gap and still inside it, previous close below that level and at or above the lower node's `low`** ("price comes from the lower node"). Alternative: the port, without the lower-node check. (§4 step 3.)
4. **Entry window — PROPOSED: 5-minute closes in [09:45, 14:30] ET** (catalogue), which also covers the 09:30–09:45 block. (§4 step 4.)
5. **Runner — PROPOSED: T1 50% at the far gap edge − 1 tick; runner has no fixed target and exits on a closed 5-minute close back inside the gap after price traded beyond the far peak, or at the time stop.** Alternative: the port, runner target at the far peak P_hi (the catalogue's T2 25%). The catalogue's 30-minute close is replaced by a 5-minute close so no 30-minute series is needed; alternative: add Data4 = 30-minute. (§5.)
6. **Hold — PROPOSED: overnight, `MaxHoldDays = 1`**, as the catalogue's "end of session + 1", the port and the owner decision of 2026-11-22. (§5.)
7. **Overnight entry policy — PROPOSED: RTH-only entries**, which the [09:45, 14:30] signal window already enforces; no Globex entries. (§7.)
8. **PortfolioFamily — PROPOSED: `"PS"`**. Alternative: `"A2"`. (§6.)
9. **File — PROPOSED: rebuild in place.** Rebuild `sandbox/_A2_46_VolumeGapCommitment.Strategy.CS` in place, keeping the file and class name. (Current code.)

## 15. Sources
Cat. A2-46, A2-27, PS-15, KD-10, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.43 §3–§8, §7.6a; `specs/strategies/15-ps-22-composite-lvn-edge-rejection.md`; `specs/strategies/22-sw-01-weekly-balance-break.md` rev 1.2; `specs/m-port-spec.md`; `/workspace/educator-notes/sandbox-studies/batch-00.md` (A2-46), `recheck-vs-stack.md`; `results/sandbox/slot-results.csv`; the *Strategy-planning phase* Page queue row 25; code on `origin/main` @ `0e0d1ae`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_A2_46_VolumeGapCommitment.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| 10-session composite gap between adjacent HVNs, rows < 0.35 × smaller peak, \|G\| ≥ ATR30 | §4 step 2; §14 items 1–2 |
| First 5m close ≥ 0.15 × \|G\| inside the gap from the lower node | §4 step 3; §14 item 3 |
| 09:45–14:30 ET, market next bar | §4 steps 4–5 |
| Stop lower edge − 0.25 × ATR5 | §5 |
| T1 50% far edge − 1 tick; runner | §5; §14 item 5 |
| Time stop end of session + 1 | §5; §14 item 6 |
| Sweep depth × gap floor | §8.1 |
| Destination control, approach arm, kill | §10; §11 |
| GX configuration, `SandboxCompile` counts | §5; §12 |
