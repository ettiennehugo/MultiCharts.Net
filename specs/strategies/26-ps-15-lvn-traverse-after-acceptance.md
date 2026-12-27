# PS-15 · LVN traverse after acceptance into the void — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `LvnWidthAtrLong` / `LvnWidthAtrShort` (0.5) is an ATR5 multiple, not a percentage.

**Rev 1.2 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.2 locks the Batch 8 scope and all nine §14 recommended defaults with Ettienne's confirmation of 2026-12-27 ("I'll merge 264", given after the Batch 8 §14 defaults were presented for his review): every §14 item is marked **Locked (Ettienne, 2026-12-27)** with the confirmed default, and the body's former PROPOSED markers for those items now read locked; **0 open questions remain.** Coder's re-check of Rev 1.1 (`fc4935b`) was a PASS with no PS-15 wording changes; the `minutesToNews()` citation is corrected to `sandbox/_PS_19_PoorHighRun.Strategy.CS:783–787` (Coder Rev 1.1 re-check R2) (§3). PR #264 merged the Rev 1.1 specs (`b044cd3`), so Rev 1.2 is a normal commit on a new Draft PR from `main`. Docs only.


**Rev 1.1 (draft), Sunday 27 Dec 2026 (CT).** Rev 1.1 folds in Coder's technical review of the Batch 8 Draft PR #264 (`2e0616d` vs `origin/main` `0e0d1ae`). I1: `LvnWidthAtrLong` / `LvnWidthAtrShort` select candidates per side (§4 step 1, §8.2). I2: the composite LVNs and the ATR5 width test are sampled on the first Data1 bar with ET close strictly after 09:30, not at the 18:00 ET reset (§4 step 1). I11: the previous closed RTH 5-minute close on the first RTH bar of a day is the previous trading day's last RTH 5-minute close; same-bar ties between LVNs; an LVN may restart step 1 after its traverse ends (§4 steps 2–4). I13: private helpers (§3). I14: missing-bar and halt guards in the ATR5 loop (§3). N2: `FlatByHHMM = -1` and the time-stop fields in the §5 GX row, and `SingleLotMode` is a no-op under `SingleTarget`. N4: MiniPC dxFeed has no 2024 1-minute `@CL` history (§2). N7: roll-rule impact (§7). Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 8 spec for PS-15 (build-order row 26 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `0e0d1ae` (after PR #263 merged the DV-23 rebuild and PR #262 merged the locked Batch 7 specs): `specs/trading-idea-catalogue.md` (PS-15 with merged A2-44), `specs/strategies/00-programme-overview.md` rev 1.45, `specs/strategies/15-ps-22-composite-lvn-edge-rejection.md` (composite LVN edges, composite count, roll rules), `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-15 port review) and `recheck-vs-stack.md`, and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_15_LVNTraverseAfter.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–7 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; closed-bar HTF ATR loops returning `NaN` in warm-up; the intra-bar order `exitBar()` → `!IsExist(2)` guard → new-bar detection → setup; composite used only with enough completed sessions; multi-bar state reset across rolls and days; `DailyConfig.dataStream` stated explicitly; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()` with `newsWindow()`; once-per-run `ensureFloor()`; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). Rules the sources did not settle were marked **PROPOSED** and listed in §14 for Ettienne. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** Little volume traded inside an LVN means few participants have positions there to defend, so price should travel through it quickly to the next HVN (Cat. PS-15).
- **Source.** Keller B1 (LVN = air pocket); Levy ("black hole") (Cat. PS-15).
- **Evidence.** **C (0)**. K4 finds little traverse difference between thin and thick rows (1.19 vs 1.23 ATR). Levy: E (Cat. PS-15).
- **Question this host answers:** does entering at the LVN midpoint after acceptance into the void reach the far edge more often than the same entry rule in HVN zones (the K4 null)? **Kill:** traverse-to-target rate no higher than in the HVN control (Cat. PS-15).
- **Frequency (est.):** 4–10 per month (Cat. PS-15). **Fails when:** K4 is right (no thin-row effect); news spikes.
- **Merged A2-44** (post-crossing fast-LVN continuation): enters only **after** the whole LVN has been crossed, and only if that crossing was fast by the trailing 120-session distribution. It notes that PS-15 enters at the LVN midpoint expecting speed, which the book says is wrong 9 times out of 10 (Cat. PS-15, merged A2-44). A2-44 is a later variant (locked, §14 item 9).

## 2. Instruments and timeframes
- **Markets.** ES/NQ, CL; 5m (Cat. PS-15). ES first; NQ and CL as replication, each with its own RTH clock from the M-INSTR row (Prog §6 item 8). MiniPC dxFeed has no 2024 1-minute `@CL` history (0 bars, checked 2026-12-06), so a CL replication on EttienneMiniPC needs another data source or window (N4).
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 5-minute** (same symbol, same template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The port's header declares "Data2 = 5-minute" but never reads Data2 bars: it treats a Data1 bar as a 5-minute bar when `((int)tod.TotalMinutes) % 5 == 0` and uses `Bars.Close[0]` (`sandbox/_PS_15_LVNTraverseAfter.Strategy.CS:190–191`). The rebuild reads closed 5-minute Data2 bars with `HtfClosedBar(2, …)` and keeps the `if (!IsExist(2)) { logMissingData("Data2"); return; }` guard, placed **after** `exitBar()` and **before** any `HtfClosedBar(2, …)` call (Batch 7 review B2; §4 intra-bar order). The port calls `exitBar()` first (`:185`) but returns from `sandboxBook()` (`:186`) before its guard (`:189`).
- **Signal stream.** The 5-minute closes and ATR5 come from Data2. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`, not 5.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373`). A 5-minute Data2 bar counts only when its ET close time is in (09:30, 16:00]. The port uses `!IsRth()` (`:188`).
- **Data.** 1m · W-M; 5-session composite multi-day levels reset at rolls (Cat. PS-15).

## Current code on `main` (checked on `origin/main` @ `0e0d1ae`)
`sandbox/_PS_15_LVNTraverseAfter.Strategy.CS` (class `_PS_15_LVNTraverseAfter`, base `_VolumeProfileFuturesBase`, 299 lines) is a 2026-11-15 sandbox port with later shared fixes (Coder 2026-11-22: traverse from outside the near edge, target-behind-entry check; #159 sizer; the flat-by entry cut-off; the 2026-12-20 no-cost-row rule). It is **not** a full-spec build. No file derives from it or names the class outside its own file. No slot result for it was found in `results/sandbox/slot-results.csv`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Level | LVNs of the 5-session composite, `Composite(1, 5).lvns`, used only when 5 completed profiles exist and `crossesRoll` is false; width ≥ `LvnWidthAtrLong` × ATR5 (0.5; sweep {0.5, 1.0}) (locked, §14 item 1) | widest LVN of `Composite(1, 5)`, width ≥ 0.5 × ATR (`:192–197`) |
| ATR5 | PS-19's closed-bar `atr5()` loop over `HtfClosedBar(2, k)` / `(2, k + 1)`, `NaN` in warm-up | `averageTrueRange(Bars, 5)` on Data1 (`:194`) |
| Step 1 (long) | Previous closed 5m close < LVN `low` and this close > `low` (crosses the near edge from outside) | same (`:206`) |
| Step 2 | A later closed 5m close > midpoint, within the next `MidBarsLong` (3) 5m bars, with the close still < far edge (locked, §14 item 2) | later close > midpoint, `++m_bars > 3` resets (`:202`, `:213`); target-behind check (`:217`) |
| Several LVNs | Each qualifying LVN tracked separately; the first to complete step 2 is traded (locked, §14 item 1) | only the widest LVN |
| Entry | Market next bar `PS15LE` | market next bar through `hostGate(true)` (`:221`) |
| Stop | Near edge − 1 tick, widened to the cost floor | `m_lo - tickSize()`, `widen` (`:218`) |
| Target | Far edge − 2 ticks (locked, §14 item 3) | far edge (`:216`) |
| Session flatten | 15:55 ET (GX `FlatBy`) | same |
| Attempts | One attempt per trading day (locked, §14 item 5) | `m_done` per day |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); composite across a splice gives no setup; traverse state reset at the day change | `rollSkip()`; state reset on `GlobexDate` change |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"PS"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (locked, §14 item 8)
- Keep the file and class name `sandbox/_PS_15_LVNTraverseAfter.Strategy.CS` / `_PS_15_LVNTraverseAfter` and rebuild it in place. No derived class depends on it.
- Replace `hostGate(bool buy)` / `entryCutoff()` with the own-entry `entryOpen()` pattern, replace `sandboxBook()` / `RestingEntry` with a plain per-day attempt flag, and drop `Gate` and `ExitMode` (`EGxPreset`, `honorExit()`).

## 3. Engines
- **F-COMP / F-HVN.** `VpExtra Composite(int stream, int n)` (`_VolumeProfileBase.Strategy.CS:1288`) merges the last `n` completed profiles from `migrationProfiles`; on `_VolumeProfileFuturesBase` with `OwnProfileWindow = Rth` and `DevelopingSource = Own` those are the completed Own RTH profiles, partial sessions removed (`_VolumeProfileFuturesBase.Strategy.CS:539–547`). `Composite` merges whatever exists and returns `null` only when there are none, so it is used only when `migrationProfiles(1, CompositeSessions)` returns `CompositeSessions` profiles (PS-22 spec 15 I2). It sets `e.crossesRoll` when any merged profile crosses a roll splice (`:1302–1303`). `e.lvns` is `List<Node>` with `low`, `high`, `peak` (`:83–90`, `:197`). `DevelopingSource` and `OwnProfileWindow` are `[Input]`s, so `Create()` sets `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` and `StartCalc` re-applies both **before** `base.StartCalc()` (as the port, `:174`, `:180`; `tests/SandboxCompile/Program.cs:855`).
- **ATR5 (closed bars).** Simple mean of the last 14 closed 5-minute true ranges from PS-19's closed-bar loop over `HtfClosedBar(2, k)` / `(2, k + 1)` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:558–572`), `NaN` in warm-up, never `averageTrueRange(BarsOfData(2), …)` and not the port's `averageTrueRange(Bars, 5)` on Data1. **Globex bars:** Data2 is the 24-hour series, so ATR5 includes overnight and pre-open bars; intended, as PS-19 and VW-03. **Missing bars and the halt (I14):** a true range whose bar `k` and bar `k + 1` are not exactly 5 minutes apart (a missing bar, or the 18:00 ET bar after the 17:00–18:00 ET halt) uses high − low of bar `k` instead of the previous close.
- **F-SESS.** `sessionClock`, `tradingDayKey`, `GlobexDate`, `IsRollWindow`. `IsRth()` is not used for the RTH test (§2).
- **M-DAILY.** Not used. `NeedsDaily` stays `false` and `DailyConfig.dataStream` is left at its default; Data3 serves only `ThreeCap` through `AdvDataStream = 3`.
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`. The `NewsExitMinutes` entry window is a private `newsWindow()` helper as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`. `minutesToNews()` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:783–787`) and `ensureFloor()` (`:767–770`) are also strategy-private helpers copied into each strategy, like `barMinutes` and `newsWindow()`, not base APIs (I13).
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. `PriceAction` is not used and not changed. `_TodNormaliser` and `_DvpEngine` are not used.

## 4. Entry rules (long shown, traverse upward; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`); the 5-minute logic runs once per new closed Data2 bar.

**Intra-bar order (on each closed Data1 bar; Batch 7 review B2, matching `sandbox/_PS_19_PoorHighRun.Strategy.CS:505–517`).** (1) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (2) Then the Data2 guard: `if (!IsExist(2)) { logMissingData("Data2"); return; }`, before any `HtfClosedBar(2, …)` call. (3) Then detect whether a new 5-minute Data2 bar has closed and keep that result in one new-bar flag. (4) Then the setup and the entry, reusing the same new-bar flag.

1. **Day reset and levels (I2).** On the first Data1 bar of a new trading day (`tradingDayKey`, which is `GlobexDate` and changes at 18:00 ET), clear the attempt flag and every traverse state, and mark the day's levels as not yet sampled; do **not** read the composite or ATR5 at 18:00 ET. The levels are sampled once per trading day, on the first closed Data1 bar with ET close strictly after 09:30 ET (the 09:31 bar), after the Data2 guard: if `migrationProfiles(1, CompositeSessions)` has fewer than `CompositeSessions` profiles, no level today (`warmup`); else `comp = Composite(1, CompositeSessions)`; if `comp` is null or `comp.crossesRoll`, no level today (`no-composite` / `composite-crosses-roll`). ATR5 is the value at that sampling bar (not `NaN` and > 0; otherwise `warmup`). **Per-side candidates (I1):** the long candidates are every `z` in `comp.lvns` with `z.high − z.low >= LvnWidthAtrLong × ATR5`, and the short candidates every `z` with `z.high − z.low >= LvnWidthAtrShort × ATR5`; with equal defaults the two sets are the same. The levels are frozen for the day.
2. **Step 1 (long).** On a new closed RTH 5-minute bar, for a long candidate LVN not in step 1: previous closed RTH 5-minute close `< z.low` and this close `> z.low` (strict). **First RTH bar of the day (I11a):** on the first RTH 5-minute bar of the trading day (close 09:35 ET), the "previous closed RTH 5-minute close" is the previous trading day's last RTH 5-minute close (16:00 ET on ES, or that day's early-close end), carried across the overnight session; if no such close exists, step 1 cannot start on that bar. **Restart (I11c):** after an LVN's traverse ends (`traverse-expired`, `traverse-failed`, `through-far-edge`, `opening-block`, or a signal that was skipped), that LVN is "not in step 1" again and can start a new step 1 on a later bar, while the day's attempt is unused. Record the LVN edges and start its bar count at 0. If this close is already beyond the midpoint, step 2 can still complete only on a later bar.
3. **Step 2 (locked, §14 item 2).** On each later closed RTH 5-minute bar, add 1 to the count. If the count exceeds `MidBarsLong` (3), the traverse ends (`traverse-expired`). If a counted close is `< z.low` (back below the near edge), the traverse ends (`traverse-failed`). If a counted close is `> (z.low + z.high) / 2` and `< z.high`, it is the signal. A counted close `>= z.high` ends the traverse (`through-far-edge`): the target would be behind the entry. **Same-bar tie (I11b):** if two or more LVNs (either side) complete step 2 on the same 5-minute bar, trade the one whose midpoint is nearest to the signal close; if still tied, the wider LVN; if still tied, the one with the lower `z.low`. The others end their traverse and may restart later (step 1 restart rule).
4. **Opening block.** The shared 09:30–09:45 block applies (Prog §7.6a): no entry on a Data1 bar with ET close before 09:45. Step 1 or step 2 on a 5-minute bar closing before 09:45 still updates the traverse state, but a signal before 09:45 is not entered and ends that traverse (`opening-block`); it does not consume the day's attempt (locked, §14 item 4), and that LVN may restart step 1 later (I11c).
5. **Entry.** Market order `PS15LE` (`m_le`) at the close of the signal's Data1 bar, filled at the next bar's open. The planned entry is the 5-minute signal close.
6. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), after the entry cut-off (`entryOpen()` false), while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`).
7. **Attempts (locked, §14 item 5).** One attempt per trading day, both sides together. Consumed when the entry is sent, or by a `size-0` / `no-target` / `stop-beyond-entry` / gate skip at the signal.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = `z.low − StopBufferTicksLong × tick` (1), "back across the near edge", widened to `m_floorTicks` ticks from the planned entry when shorter. `PS15LS`. If the stop is not at least 1 tick below the planned entry, skip `stop-beyond-entry`. | Cat. PS-15 "back across the near edge, ≥ floor" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()` as PS-19 (`sandbox/_PS_19_PoorHighRun.Strategy.CS:767–770`); the widening uses the stored `m_floorTicks`, never `optionalCostFloor(1)` on every `widen()` as the port does (`:225–231`). A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target (locked, §14 item 3)** | Limit `PS15LT` at `z.high − TargetOffsetTicksLong × tick` (2). `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)`. | Cat. PS-15 "far edge of the LVN (next HVN edge − 2 ticks)" |
| **No target behind entry** | If the target is not at least 1 tick above the planned entry, skip `no-target`. | port `:217` |
| **Break-even** | None. `GxConfig.BreakEven = EBreakEven.Off`. | Cat. PS-15 |
| **Time stop** | None beyond the session flatten. `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`. | Cat. PS-15 |
| **Session flatten** | 15:55 ET (GX `FlatBy`, `GxConfig.FlatByHHMM = -1`, early-close aware). The port uses `flatByExchangeHhmm(m_flatOverride)` (`:247`); the rebuild uses `-1` as the other rebuilds. | Prog §7.6 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1` (a no-op under `ETargetMode.SingleTarget`, set explicitly for consistency; N2), `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "PS15"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. `exitPlan` on the signal bar with planned entry = signal close. | Prog §7.1 |
| **Orders** | Entry: market `PS15LE` (`m_le`) / `PS15SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557–7572`): `PS15LS` / `PS15SS`, `PS15LT1` / `PS15ST1` (unused), `PS15LT` / `PS15ST`, `PS15LX` / `PS15SX`, `PS15LF` / `PS15SF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (mechanical mirror, traverse downward)
| Item | Short rule |
|---|---|
| Step 1 | Previous closed RTH 5m close `> z.high` and this close `< z.high`. |
| Step 2 | A later counted close `< (z.low + z.high) / 2` and `> z.low`, within `MidBarsShort` bars; a close `> z.high` ends it (`traverse-failed`); a close `<= z.low` ends it (`through-far-edge`). |
| Entry | Market `PS15SE` next bar. |
| Stop | `z.high + StopBufferTicksShort × tick`, cost-floored. `PS15SS`. |
| Target | `z.low + TargetOffsetTicksShort × tick` (2). Skip `no-target` if not at least 1 tick below the planned entry. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 3`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)`, on the signal bar.
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-15 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** RTH 5-minute closes; entries not before 09:45 ET and not after the flat-by cut-off.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`. PS-15 is intraday, and only RTH 5-minute closes update the traverse, so no Globex entry is possible.
- **Flatten.** 15:55 ET; early closes from `_CmeHolidays`.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new entries; `NewsExitMinutes` (default 0 = off) through `newsWindow()`.
- **Holidays.** A no-RTH day produces no completed RTH profile; the composite counts completed RTH sessions.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day; a composite across a splice gives no setup. Because `profileCrossesRoll` stays `true` for every merged profile that starts before the splice, the 5-session composite gives no setup until `CompositeSessions` completed sessions after a roll have replaced the pre-roll profiles (N7). Traverse state lives within one trading day and is cleared at the day reset, so it cannot span a splice.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `CompositeSessions` | int | 5 | sessions | 2–60 | Fixed (Cat. PS-15) | Sessions in the composite |
| `LvnWidthAtrLong` / `LvnWidthAtrShort` | double | 0.5 | × ATR5 | > 0; sweep {0.5, 1.0} | Sweep axis (Cat. PS-15) | Minimum LVN width |
| `MidBarsLong` / `MidBarsShort` | int | 3 | 5-minute bars | 1–12 | Fixed (Cat. PS-15) | Bars after step 1 allowed for the midpoint close |
| `StopBufferTicksLong` / `StopBufferTicksShort` | int | 1 | ticks | ≥ 0 | Fixed | Stop beyond the near edge |
| `TargetOffsetTicksLong` / `TargetOffsetTicksShort` | int | 2 | ticks | ≥ 0 | Fixed (Cat. PS-15) | Target inside the far edge |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
```

Registered sweep = `LvnWidthAtrLong` / `LvnWidthAtrShort` ∈ {0.5, 1.0} → 2 cells (Cat. PS-15).

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `CompositeSessions` and the session / sizer inputs are shared. **Side-agnostic candidates (I1):** `LvnWidthAtrLong` selects the long candidate LVNs and `LvnWidthAtrShort` the short candidate LVNs (§4 step 1).

## 9. Logging
Prog §8, prefix `PS-15`. Per-line `File.AppendAllText` through the base trace.
- `PS-15 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `CompositeSessions`, `LvnWidthAtr`, `Side`.
- `PS-15 LEVEL day() compositeSessions() lvns() candidates() atr5() crossesRoll()` once per session.
- `PS-15 STEP1 side() time() lvnLow() lvnHigh() close()` at Verbose; `PS-15 SIGNAL side() time() close() mid() stop() target() bars()` and `journalArm` / `logSignal("PS-15", …)` for every signal, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `no-composite`, `composite-crosses-roll`, `traverse-expired`, `traverse-failed`, `through-far-edge`, `opening-block`, `no-target`, `stop-beyond-entry`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `entry-cutoff`.
- `PS-15 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:405`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-15).** **Mandatory comparison to the same entry rule in HVN zones** (the K4 null), run offline as the control. A2-44 fast-crossing arm reported as a later comparison.
- **Off-MC tests** (new `tests/Ps15Tests`, PS-25 / PS-07 layout): pure `internal static class _Ps15Rules` outside `#if !PS15_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: composite needs 5 sessions; `crossesRoll` skip; width at exactly 0.5 × ATR5 accepted; step 1 requires previous close outside; midpoint close on the crossing bar does not signal; midpoint close on the 3rd later bar signals, on the 4th expires; close back below the near edge ends it; close at or beyond the far edge ends it; target = far edge − 2 ticks; `no-target`; stop; cost floor; opening block; one attempt per day; day reset clears traverse state; first RTH bar uses the previous day's last RTH 5m close; same-bar tie-break; restart after an ended traverse; per-side width; levels sampled at 09:31; ATR5 halt and missing-bar guards; short mirror; ATR `NaN` in warm-up. Source checks in `tests/SandboxCompile/Program.cs`: `PortfolioFamily`, no-cost-row Warning once, order names.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 5-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-15 kill (traverse-to-target rate no higher than in the HVN control). `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_15_LVNTraverseAfter.Strategy.CS` in place (§14 item 8); keep `[IOGMode(IOGMode.Disabled)]`; drop `Gate`, `ExitMode` (`EGxPreset`), `honorExit()`, `RestingEntry` / `sandboxBook()`. Never add the file to `PLStudies.csproj`.
- [ ] Data2 = 5-minute read through `HtfClosedBar(2, …)`; `IsExist(2)` guard after `exitBar()` and before the first `HtfClosedBar(2,`; daily ADV on Data3; `DevelopingSource = Own`, `OwnProfileWindow = Rth` in `Create()` and re-applied in `StartCalc` before `base.StartCalc()`; ATR5 closed-bar loop, `NaN` in warm-up; RTH test by ET close time, not `IsRth()`; once-per-run `ensureFloor()`; event calendar in `Create()`; `newsWindow()`.
- [ ] Composite count, levels sampled at 09:31 ET, per-side candidate LVNs, step 1 / step 2 state per LVN, first-RTH-bar previous close, same-bar tie-break, restart, expiry, opening block, short mirror (§4, §5a).
- [ ] Market entries `PS15LE` / `PS15SE`; `exitPlan` on the signal bar; stop; target far edge − 2 ticks with `FinalTargetUnit = ETriggerUnit.Points`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxConfig.FlatByHHMM = -1`; time stops 0.
- [ ] `Side` (nested `ESide`); Long/Short pairs; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; `proposeSize` on the entry path; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Replace `hostGate(bool buy)` / `entryCutoff()` with exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`. PS-15 moves from `cutHosts` to `cutOwn` (`:381`).
- [ ] `SandboxCompile` counts in the PS-15 PR (live on `main` @ `0e0d1ae`, counting run): `:203` 81 (`>= 81`), `:233` 88 (`>= 88`), `:256` 35 (`>= 35`), `:381` `cutHosts` / `cutOwn` 75 / 39, `:445` 83 (`>= 83`), `:982` / `:983` `flatBy` / `gx` == 137, `:986` `mf` 12 (`>= 12`), `:1058` `holds == 35 && byHeader == 11`, `:1317` `gateHosts` 88, `cutHosts` 75, `d2Hosts` 102 (`>= 100`), `:1352` `sideWired` / `sideHosts` 12 / 14. Recompute at PR time. Dropping `Gate` / `hostGate` / `entryCutoff()` removes PS-15 from `:203`, `:233`, `:1317` `gateHosts` and `cutHosts`. Dropping `sandboxBook()` removes it from `:445` but not `:256` (the port sets `m_resting.On = false` only, `:187`). Unchanged: `flatBy` / `gx` (the port already selects `ESessionExit.FlatBy` and calls `exitBar()`), `d2Hosts` (guard stays), `:1352`. **Threshold arithmetic:** `:203`, `:233`, `:256`, `:445` and `:1317` `gateHosts` / `cutHosts` are exactly at threshold on `0e0d1ae`; the PR that takes a count below its threshold lowers it, naming the strategy.
- [ ] Add a dedicated PS-15 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, Data2 read through `HtfClosedBar(2,`, no host exit orders, event calendar enabled, RTH test not `IsRth()`, ATR5 through `HtfClosedBar(2,` and no `averageTrueRange(`, `IsExist(2)` guard after `exitBar()`, `ensureFloor` once, composite session count checked).
- [ ] Existing invariants: `NoEntryMinutesBeforeFlat` input, constructor default 25 and header §17 lines; `:855` Own source re-applied; `:960` `exitBar()` before any `arm(` / entry; `:405` Journal guard; sizer probe `:690–707` with `AdvDataStream = 2`.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Level: composite (5-session) LVN with width ≥ 0.5 × ATR5. Signal: a 5m close beyond the LVN's near edge, then beyond its midpoint, within 3 bars. Entry: market at the next bar. Stop: back across the near edge, ≥ floor. Target: far edge of the LVN (next HVN edge − 2 ticks). Flat by 15:55 ET. Short mirror.

## 14. Locked decisions (Ettienne, 2026-12-27)

**0 open questions remain.** All nine items are **Locked (Ettienne, 2026-12-27)** with the recommended default, by Ettienne's confirmation of 2026-12-27, "I'll merge 264", given after the Batch 8 §14 recommended defaults (10 / 9 / 9) were presented for his review and Coder's re-check of Rev 1.1 (`fc4935b`) passed; that confirmation covers the Batch 8 scope (A2-45, A2-46, PS-15, build-order rows 24–26).
1. **Level — Locked (Ettienne, 2026-12-27): every LVN of the 5-session composite with width ≥ 0.5 × ATR5** (ATR5 = simple mean of 14 closed 5-minute true ranges, 24-hour bars, sampled with the levels at 09:31 ET; width tested per side with `LvnWidthAtrLong` / `LvnWidthAtrShort`, I1), each tracked separately, the first to complete step 2 traded; composite used only when 5 sessions exist and it does not cross a roll splice. Alternative: the port's single widest LVN. (§4 steps 1–3.)
2. **Signal timing — Locked (Ettienne, 2026-12-27): the midpoint close must come on a later 5-minute bar than the near-edge cross, within the next 3 closed 5-minute bars**; a close back below the near edge or at/through the far edge ends the traverse. Alternative: allow the crossing bar itself if it closes beyond the midpoint. (§4 steps 2–3.)
3. **Target — Locked (Ettienne, 2026-12-27): far edge − 2 ticks** (catalogue "next HVN edge − 2 ticks"). Alternative: the port's far edge. (§5.)
4. **Entry window — Locked (Ettienne, 2026-12-27): shared rules**, no entry before 09:45 ET, entries end at the flat-by cut-off; a signal before 09:45 ends that traverse without using the day's attempt. The catalogue names no window. (§4 step 4.)
5. **Attempts — Locked (Ettienne, 2026-12-27): one attempt per trading day**, both sides together, as the port. (§4 step 7.)
6. **Short side — Locked (Ettienne, 2026-12-27): mechanical mirror, `Side` default `Both`**, as the port. (§5a.)
7. **Stop — Locked (Ettienne, 2026-12-27): near edge − 1 tick, widened to the cost floor** (port). (§5.)
8. **File — Locked (Ettienne, 2026-12-27): rebuild in place.** Rebuild `sandbox/_PS_15_LVNTraverseAfter.Strategy.CS` in place, keeping the file and class name. (Current code.)
9. **A2-44 — Locked (Ettienne, 2026-12-27): not built in this rebuild**; record the post-crossing fast-LVN continuation as a later variant and as a comparison arm in the test plan. (§1.)

## 15. Sources
Cat. PS-15, merged A2-44, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.45 §3–§8, §7.6a; `specs/strategies/15-ps-22-composite-lvn-edge-rejection.md`; `specs/m-port-spec.md`; `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-15), `recheck-vs-stack.md`; the *Strategy-planning phase* Page queue row 26; code on `origin/main` @ `0e0d1ae`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_15_LVNTraverseAfter.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| 5-session composite LVN, width ≥ 0.5 × ATR5 | §3; §4 step 1; §14 item 1 |
| 5m close beyond near edge, then beyond midpoint within 3 bars | §4 steps 2–3; §14 item 2 |
| Market next bar | §4 step 5 |
| Stop back across near edge, floored | §5; §14 item 7 |
| Target far edge (next HVN edge − 2 ticks) | §5; §14 item 3 |
| Sweep width {0.5, 1.0} ATR5 | §8.1 |
| HVN control, kill | §10; §11 |
| GX configuration, `SandboxCompile` counts | §5; §12 |
