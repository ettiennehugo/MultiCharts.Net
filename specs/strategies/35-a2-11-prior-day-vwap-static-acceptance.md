# A2-11 · Prior-day VWAP static-level acceptance — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `MinTargetRLong` / `MinTargetRShort` (1.0) are R multiples, not percentages.

**Rev 1.3 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.3 locks the Batch 11 scope (SW-06, VW-08, A2-11, build-order rows 33–35) and all 9 A2-11 §14 recommended defaults with Ettienne's approval of 2026-12-27 ("Lock all 19 remaining §14 defaults and mark PR #273 ready for merge"): every §14 item is marked **Locked (Ettienne, 2026-12-27)**, and the body's former PROPOSED markers for those items now read locked; **0 open questions remain.** No rule changes from Rev 1.2. The overview citation is rev 1.57. Docs only.

**Rev 1.2 (draft), Sunday 27 Dec 2026 (CT).** Rev 1.2 folds in Coder's re-check of Batch 11 Rev 1.1 (Draft PR #273, `d6968af`, base `origin/main` @ `cd7c8ab`; A2-11: optional note O3), checked against the live code on `cursor/batch11-specs` @ `d6968af`. The locked §14 items (1, 7, 8) are unchanged; the other six were open with their recommended defaults at that revision; Rev 1.3 locks them. **O3:** `m_pdFirstBar` is recorded as `Bars.FullSymbolData.Current`, the bar numbering `ResetBars` stores (`_CustomSignal.Strategy.CS:4377`, `:4429`, `:4461`) and `profileCrossesRoll` compares (`_VolumeProfileFuturesBase.Strategy.CS:623`), not `Bars.CurrentBar`. Docs only.

**Rev 1.1 (draft), Sunday 27 Dec 2026 (CT).** Rev 1.1 folds in Coder's technical review of Batch 11 Rev 1.0 (Draft PR #273, `dc8d861`, base `origin/main` @ `cd7c8ab`; A2-11: 0 blockers, gaps G9–G11, nit N4), checked against the live code on `cursor/batch11-specs` @ `dc8d861`, and records Ettienne's card answers of 2026-12-27. **Locked (Ettienne, 2026-12-27):** §14 items 1 (prior-day RTH VWAP, pdVWAP), 7 (`Side = Both`, short mirror) and 8 (prior-day midpoint and prior POC controls run offline). The other six §14 items (2, 3, 4, 5, 6, 9) were open with their recommended defaults at that revision; Rev 1.3 locks them. **G9:** §3 now states `NeedsDaily = false` (the daily series Data3 is read by `ThreeCap` through `AdvDataStream = 3`; if M-DAILY is enabled, `DailyConfig.dataStream = 3`), and §12 asks the header §8 line "Further series: Not applicable" (port `:45`) to declare Data3 = 1-day (`AdvDataStream`), as PS-06 does (`tests/SandboxCompile/Program.cs:1689`). **G10:** `pd-crosses-roll` is detected by recording the prior day's first RTH value bar number and testing `ResetBars` (`_CustomSignal.Strategy.CS:4518`); a 15-minute Data2 bar starts at or after 09:30 when `endTime − 15 min >= 09:30`, because `HtfClosedBar` returns the bar's end time (`:4037–4040`). **G11:** an `event-blackout` or `news` skip on the trigger bar does not consume the day's attempt. **N4:** the rebuild drops the port's `FlatBy = new TimeSpan(15, 55, 0)` (`:198`); GX `FlatByHHMM = -1` governs. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 11 spec for A2-11 (build-order row 35 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after VW-08), written for Coder's technical review and Ettienne's §14 decisions. The Batch 11 scope (SW-06, VW-08, A2-11, rows 33–35) follows Ettienne's "Yes" of 2026-12-27 to drafting the Batch 11 strategy specs; its scope confirmation was pending at Rev 1.0; Ettienne locked the Batch 11 scope and all 27 §14 recommended defaults on 2026-12-27 ("Lock all 19 remaining §14 defaults and mark PR #273 ready for merge"). Checked against `origin/main` @ `cd7c8ab` (after PR #272 merged the PS-06 rebuild and PR #271 merged the locked Batch 10 specs, overview rev 1.53): `specs/trading-idea-catalogue.md` (A2-11; §2.1 units; §2.2 HL entry; §2.3 controls), `specs/strategies/00-programme-overview.md` rev 1.55, `specs/strategies/31-vw-06-poc-vwap-skew-pullback.md` (local RTH VWAP accumulator, 5-minute HL, `trigger-passed`), `/workspace/educator-notes/sandbox-studies/batch-00.md` (A2-11 port review) and `recheck-vs-stack.md` (A2-11 reset notes), `results/sandbox/slot-results.csv` (A2-11 native run), and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_VpVwapEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_A2_11_PriorDayVwap.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–10 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; the intra-bar order day reset → `exitBar()` → unfilled-entry disarm → `!IsExist(2)` guard → new-bar detection → setup, with the unfilled-entry disarm before any early return, `sandbox/_PS_19_PoorHighRun.Strategy.CS:513–514`; multi-bar state reset at the day change and in `StartCalc`; `DailyConfig.dataStream` stated explicitly; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `GxInvalidate` cleared when flat; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; `profileCrossesRoll(e)` for roll exclusion of Own profiles; the event calendar enabled in `Create()` with `newsWindow()`; once-per-run `ensureFloor()`; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). A2-11 enters at market, so no resting-stop `trigger-passed` guard applies. Rules the sources did not settle were marked **PROPOSED** and listed in §14; the locking revision marks them locked by Ettienne's approval of 2026-12-27. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** Only as an acceptance level. Once price holds above yesterday's average transaction price, yesterday's buyers are in profit and there is less overhead supply (Cat. A2-11, "Why it might work").
- **Source.** VW · A2, from Telonics (pdVWAP reach-first 51.18%, the only static anchor) (Cat. A2-11).
- **Evidence.** **B (0)** for the level; the acceptance entry is untested · Lit: Indep (null) + A2 · original A2 grade: C (Cat. A2-11).
- **Question this host answers:** does the acceptance entry at pdVWAP beat the same rule at the prior-day midpoint and at the prior POC (A2's controls)? **Kill:** pdVWAP does not beat both (Cat. A2-11 "Test").
- **Frequency (est.):** 3–6 per month (Cat. A2-11).
- **Sweep (Cat. A2-11):** acceptance bars ∈ {2, 3} → 2.

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 15m acceptance, 5m HL, 1m trigger (Cat. A2-11). ES first; NQ as replication.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 15-minute** (same symbol, same template; owner rule "Data2 = native timeframe", port header `:42–44`), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The port reads closed Data2 15-minute bars (`newNativeBar()`, `nativeBar(0, …)`, `HtfClosedBar(2, …)`, `:225`, `:236`, `:296–304`), and `tests/SandboxCompile/Program.cs:319` pins `HtfClosedBar(2,` in `A2_11`. **Locked (Ettienne, 2026-12-27) (§14 item 3):** keep Data2 = 15-minute and the `if (!IsExist(2)) { logMissingData("Data2"); return; }` guard (`:223`), placed after `exitBar()` and the unfilled-entry disarm and before any `HtfClosedBar(2, …)` call, new-bar detection included. `d2Hosts` is unchanged (§12). The 5-minute HL bars are built from Data1 (port `step5`, `:284–290`).
- **Signal stream.** 15-minute acceptance from Data2; 5-minute HL bars and the 1-minute trigger from Data1. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`, `_VolumeProfileFuturesBase.Strategy.CS:377`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373`). The port gates on `IsRth()` (`:235`). A 15-minute Data2 bar counts for acceptance only when its ET close is strictly after 09:30 and at or before the RTH value end, and its ET start is at or after 09:30 (so a bar spanning the open is not counted). **Start time (Rev 1.1, G10b):** `HtfClosedBar(2, 0, out time, …)` returns the bar's **end** time (`_CustomSignal.Strategy.CS:4037–4040`), so the start test is `sessionClock(time) − 15 min >= 09:30 ET` (the RTH start of the instrument).
- **Data.** 1m · W-M; skip the first session after a splice (Cat. A2-11).

## Current code on `main` (checked on `origin/main` @ `cd7c8ab`)
`sandbox/_A2_11_PriorDayVwap.Strategy.CS` (class `_A2_11_PriorDayVwap`, base `_VolumeProfileFuturesBase`, 356 lines) is a sandbox port with later shared fixes (Coder 2026-11-22 Data2 15-minute reads, flat-by cut-off and `NoEntryMinutesBeforeFlat`; the #159 sizer). It is **not** a full-spec build. Educator review status: **bug** ("`m_wasComplete` not reset; 15m/5m buckets carry into the new day; hostGate unused", `batch-00.md`); the recheck notes `m_wasComplete` is reset in `StartCalc` now (`tests/SandboxCompile/Program.cs:280` pins `m_wasComplete = false` in `StartCalc`). No file derives from it or names the class outside its own file and the `tests/SandboxCompile/Program.cs` lists (`SizerBatch1`, `:483`). Native run (`results/sandbox/slot-results.csv`, `_Test17`, @ES 2023-01-03 to 2024-12-31): 29 trades, net −3218, PF 0.494.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| pdVWAP | Prior trading day's RTH VWAP (from the first RTH value bar to the RTH value end), latched at that day's RTH value end (§14 item 1) | `CurrentVwap1` (`Vwap1Type = EVwapType.Session`, `:213`) latched when `Session.rthComplete` first becomes true (`:229`); the Session slot resets at the chart session start (18:00 ET on a 24h chart, `_VpVwapEngine.Function.CS:178–183`), so it includes overnight bars |
| Open filter | `Session.rthOpen < pdVWAP` (strict) | `s.rthOpen >= m_pd` returns (`:234`) |
| Acceptance | `AcceptBars` (2; sweep {2, 3}) **consecutive** closed RTH 15-minute Data2 bars closing > pdVWAP (§14 item 2) | `m_15c > m_pd` count, reset otherwise (`:317–322`), any Data2 bar after `IsRth()` |
| HL | After acceptance, the first completed RTH 5-minute bar whose low is above pdVWAP and above the prior 5-minute bar's low (§14 item 4) | same (`:328`) |
| Trigger | 1-minute close > HL bar high → market next bar (§14 item 5) | `Bars.Close[0] > m_hlHigh` → market (`:239`, `:256`) |
| Stop | HL low − 1 tick, widened to the cost floor | same (`:241–243`) |
| Target | Nearer of prior RTH high and prior VAH above the entry, only if ≥ `MinTargetRLong` (1.0) × risk; else skip (§14 item 6) | same, ≥ 1 R (`:247–253`) |
| Exit | Flat-by 15:55 ET | `ESessionExit.FlatBy`, `FlatByHHMM = -1` (`:272–273`) |
| Short side | Mirror below pdVWAP, `Side` default `Both` (§14 item 7) | long only |
| Rolls | Skip the first session after a splice and roll-window days (`IsRollWindow(day) || rollOn(1)`); prior profile across a roll → `profileCrossesRoll(prior)` | `rollOn(1)` (`:234`) |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| Entry cut-off | `entryOpen()` with `NoEntryMinutesBeforeFlat` (25) | `hostGate` / `entryCutoff()` with `NoEntryMinutesBeforeFlat` (`:340`) |
| PortfolioFamily | `"A2"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (§14 item 9)
- Keep the file and class name `sandbox/_A2_11_PriorDayVwap.Strategy.CS` / `_A2_11_PriorDayVwap` and rebuild it in place. No derived class depends on it.
- Drop the port's `FlatBy = new TimeSpan(15, 55, 0);` (`:198`) (Rev 1.1, N4): GX `GxConfig.FlatByHHMM = -1` governs the flat-by. Replace `hostGate(bool buy)` / `entryCutoff()` with the own-entry `entryOpen()` pattern; drop `Gate` (`EEntryGate`, `entryGateNeeds`), `ExitMode` (`EGxPreset`, `honorExit()`) and the unused host exit orders `m_lx`, `m_lxStp`, `m_lxLmt` (`:200–202`; exits belong to GX).
- Keep `HtfClosedBar(2,` reads (`tests/SandboxCompile/Program.cs:319`) and `m_wasComplete = false` in `StartCalc` (`:280`), or update those checks in the same PR, naming A2-11.

## 3. Engines
- **Prior-day RTH VWAP (strategy-local accumulator, Locked (Ettienne, 2026-12-27) §14 item 1).** Σ(p × v) / Σ v over the RTH value bars (ET close strictly after the RTH start, at or before the RTH value end) of the current trading day; p = (H + L + C) / 3, v = `max(1, Volume)`. At the day's RTH value end (`Session.rthComplete` first true, `_VolumeProfileFuturesBase.Strategy.CS:395`, `:479`), the value is stored as the next trading day's pdVWAP, with the day's trading key. A day with no RTH bars leaves pdVWAP unchanged from the last RTH day. `StartCalc` clears the accumulator, the stored pdVWAP and `m_wasComplete`.
- **Prior RTH profile.** `PriorRthProfile()` (`_VolumeProfileFuturesBase.Strategy.CS:551–556`) gives the prior VAH; `DevelopingSource = Own`, `OwnProfileWindow = Rth` set in `Create()` and re-applied in `StartCalc` before `base.StartCalc()` (port `:195`, `:214`). `PriorRthProfile()` does not set `crossesRoll`, so roll exclusion calls `profileCrossesRoll(prior)` (`_VolumeProfileFuturesBase.Strategy.CS:619–626`) directly; a prior profile across a roll makes the prior VAH unusable (the prior RTH high is still usable).
- **Prior RTH high / low.** `Session.priorRthHigh`, `Session.priorRthLow` (`_VolumeProfileFuturesBase.Strategy.CS:396`).
- **15-minute closes.** Closed Data2 bars through `HtfClosedBar(2, 0, …)` (`_CustomSignal.Strategy.CS:4037`), M-MTF closed-bar rule (`htfBarZeroClosed`, `:4024`; `HtfClosedIndex`, `:4033`), detected once per new Data2 bar.
- **5-minute bars.** Built from Data1: bars ending at ET minutes divisible by 5, RTH value bars only, reset each trading day.
- **M-DAILY (ADV20).** `ThreeCap` reads ADV20 from the daily series Data3 (`AdvDataStream = 3`). **Rev 1.1 (G9):** `NeedsDaily = false`; no rule reads M-DAILY. If a daily value is logged and M-DAILY is enabled, set `NeedsDaily = true` and `DailyConfig.dataStream = 3` in `Create()` and re-apply both before `base.StartCalc()`.
- **F-SESS.** `Session.rthOpen` (`_VolumeProfileFuturesBase.Strategy.CS:392`, set `:461`), `sessionClock`, `tradingDayKey` (`:374`), `GlobexDate`, `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`. `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`; `minutesToNews()` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:783`), `ensureFloor()` (`:767`) and `barMinutes(int ds)` (`:798`) are strategy-private helpers copied into the file.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION is not used.

## 4. Entry rules (long shown, acceptance above pdVWAP; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar; matching `sandbox/_PS_19_PoorHighRun.Strategy.CS:503–517`).** (0) Day reset (step 1). (1) Update the RTH VWAP accumulator and latch pdVWAP at the RTH value end; update the 5-minute builder. (2) Set `GxMinutesToNews = minutesToNews()`; if flat, set `GxInvalidate = false` (the host clears it when flat, `_CustomSignal.Strategy.CS:7534–7536`); run `exitBar()`. (3) Unfilled-entry disarm: a market entry sent on the previous bar that did not fill → `exitDisarm()` when `GxArmed` while flat, logged `unfilled` — **before** any early return (`sandbox/_PS_19_PoorHighRun.Strategy.CS:513–514`). (4) `if (!IsExist(2)) { logMissingData("Data2"); return; }`. (5) New closed 15-minute Data2 bar detection (once per Data1 bar). (6) Setup and entry.

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), clear the acceptance count, accepted flag, HL flag, 5-minute builder state, prior 5-minute low and the day's attempt flag. `StartCalc` clears the same state plus the pdVWAP latch.
2. **Open filter.** `Session.rthOpen < pdVWAP` (strict; Cat. A2-11 "the open is below pdVWAP"). Otherwise no long setup today (`open-not-below`, Info once). pdVWAP not yet known → `warmup`.
3. **Acceptance.** On each new closed RTH 15-minute Data2 bar, count consecutive closes `> pdVWAP` (strict); a close `<= pdVWAP` resets the count. When the count reaches `AcceptBars` (2), acceptance is latched for the day.
4. **HL.** After acceptance, on each completed RTH 5-minute bar built from Data1, the first bar whose low is strictly above pdVWAP **and** strictly above the previous completed RTH 5-minute bar's low is the HL bar; store its low and high (§14 item 4).
5. **Trigger and entry.** After the HL, the first closed RTH 1-minute Data1 bar with `Bars.Close[0] >` HL bar high is the trigger. Planned entry = that close. Compute the stop and target (§5), check every gate of step 6, the sizer (q ≥ 1), `stop-beyond-entry` and `no-target`, then `exitPlan` and send market `A211LE` (`m_le`) through `(entryOpen() ? m_le : null)?.Send(m_q)`; it fills at the next bar's open. Entries only from 09:45 ET (Prog §7.6a).
6. **Gates.** No entry on a roll-window day or the first session after a splice (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), when `entryOpen()` is false, while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`).
7. **Attempts.** One attempt per trading day, both sides together. Consumed when the entry is sent, or by a `size-0` / `no-target` / `stop-beyond-entry` / `side-off` / gate skip at the entry. **News exception (Rev 1.1, G11):** an `event-blackout` or `news` (`newsWindow()`) skip on the trigger bar does **not** consume the day's attempt; a later trigger the same day may still enter once the blackout or news window has passed.
8. **HL invalidation (Locked (Ettienne, 2026-12-27), §14 item 4).** If a completed 5-minute bar closes below pdVWAP after the HL and before the trigger, the HL is cancelled; a new HL may form while acceptance stays latched.
9. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | HL low − 1 tick, widened to `m_floorTicks` ticks from the planned entry when shorter. `A211LS`. If the stop is not at least 1 tick below the planned entry, skip `stop-beyond-entry`. | Cat. A2-11 "HL − 1 tick (floored)" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()`; the widening uses the stored `m_floorTicks`, never `optionalCostFloor(1)` on every bar as the port does (`:242`). A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | The nearer of `Session.priorRthHigh` and the prior VAH that is above the planned entry; if only one is above, that one; if none, skip `no-target`. If target − planned entry < `MinTargetRLong` (1.0) × (planned entry − stop), skip `no-target`. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)`. | Cat. A2-11 "the nearer of prior-day high / prior VAH if ≥ 1 R away, else skip" |
| **Session flatten** | `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (15:55 ET, early-close aware). | Prog §7.6 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Cat. A2-11 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 0`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "A211"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: market `A211LE` (`m_le`) / `A211SE` (`m_se`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557`): `A211LS` / `A211SS`, `A211LT1` / `A211ST1` (unused), `A211LT` / `A211ST`, `A211LX` / `A211SX`, `A211LF` / `A211SF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (acceptance below pdVWAP; mirror; Locked (Ettienne, 2026-12-27) §14 item 7)
| Item | Short rule |
|---|---|
| Open filter | `Session.rthOpen > pdVWAP` (strict). |
| Acceptance | `AcceptBars` consecutive closed RTH 15-minute closes `< pdVWAP`. |
| LH | First completed RTH 5-minute bar whose high is strictly below pdVWAP and strictly below the previous 5-minute bar's high. |
| Trigger | 1-minute close `<` LH bar low → market `A211SE`. |
| Stop | LH high + 1 tick, cost-floored. `A211SS`. |
| Target | The nearer of `Session.priorRthLow` and the prior VAL below the entry, ≥ `MinTargetRShort` × risk. `A211ST`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 3`, the daily series on Data3, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) on the trigger bar.
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "A2"; } }`. A2-11 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Acceptance and entries in RTH; entries from 09:45 ET until the entry cut-off.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks the entry; `NewsExitMinutes` (default 0 = off) through `newsWindow()` and `GxConfig.NewsExitMinutes`.
- **Holidays.** A no-RTH day produces no pdVWAP update; the next RTH day uses the last RTH day's VWAP. Early closes move the flat-by and the RTH value end.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol); skip the first session after a splice and roll-window days (Cat. A2-11 "skip the first session after a splice"); pdVWAP from a session across a splice is not used (`pd-crosses-roll`). **Detection (Rev 1.1, G10a):** record the Data1 bar number of the prior RTH day's first RTH value bar as `m_pdFirstBar = Bars.FullSymbolData.Current` (Rev 1.2, O3: the `FullSymbolData` numbering that `ResetBars` stores, `_CustomSignal.Strategy.CS:4377`, `:4429`, `:4461`, and that `profileCrossesRoll` compares, `_VolumeProfileFuturesBase.Strategy.CS:623`; not `Bars.CurrentBar`) when pdVWAP is latched; pdVWAP crosses a roll when some `ResetBars` entry `r` (`_CustomSignal.Strategy.CS:4518`, roll bars plus late-splice bars) satisfies `m_pdFirstBar < r <= Bars.FullSymbolData.Current`, the test `profileCrossesRoll` uses (`_VolumeProfileFuturesBase.Strategy.CS:621–625`). `IsRollWindow(day)` is an acceptable coarser fallback but also flags the session before a roll (`:3500`).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `AcceptBars` | enum `EAcceptBars { Two, Three }` | Two | 15-minute bars | Two, Three | Sweep axis (Cat. A2-11) | Consecutive acceptance closes |
| `MinTargetRLong` / `MinTargetRShort` | double | 1.0 | R | > 0 | Fixed (Cat. A2-11) | Minimum target distance in R |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
public enum EAcceptBars { Two, Three }                         // default Two (port)
```

Registered sweep = `AcceptBars` ∈ {Two, Three} → 2 cells (Cat. A2-11), per side (Prog §7.9 item 12). The control runs (prior-day midpoint, prior POC instead of pdVWAP) are offline controls, not inputs, unless Coder prefers a typed `ELevelSource` input (§14 item 8).

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `AcceptBars` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `A2-11`. Per-line `File.AppendAllText` through the base trace.
- `A2-11 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `AcceptBars`, `Side`.
- `A2-11 LEVEL day() pdVwap() rthOpen() priorHigh() priorLow() priorVah() priorVal()` once per session at the RTH open.
- `A2-11 ACCEPT side() time() count()` and `A2-11 HL side() time() low() high()`.
- `A2-11 SIGNAL side() time() entry() stop() target()` and `journalArm` / `logSignal("A2-11", …)` for every entry, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `open-not-below`, `pd-crosses-roll`, `no-target`, `stop-beyond-entry`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `position-open`, `unfilled`, `entry-cutoff`.
- `A2-11 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. A2-11).** The same rule at the prior-day midpoint and at the prior POC (A2's controls). **Kill:** pdVWAP does not beat both. Report longs and shorts separately (K-DR). A2 generic kill also applies (Cat. §2.3).
- **Off-MC tests** (new `tests/A211Tests`, PS-25 / PS-07 layout): pure `internal static class _A211Rules` outside `#if !A211_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: pdVWAP from RTH bars only; latch at RTH value end; open equal to pdVWAP → no setup; two consecutive 15-minute closes, non-consecutive reset; close equal to pdVWAP resets; 15-minute bar spanning 09:30 not counted; HL above pdVWAP and prior low; HL cancelled by a 5-minute close below pdVWAP; trigger close above HL high; stop HL − 1 tick and floor widening; target nearer of prior high / VAH; target exactly 1 R accepted; no target above → skip; prior profile across roll → VAH unusable; pdVWAP across a roll (`pd-crosses-roll`) via `ResetBars`; 15-minute start test from the end time − 15 min; event-blackout / news skip keeps the day's attempt; first session after splice skipped; unfilled market entry disarms GX; day reset and `StartCalc` reset; short mirror. Source checks in `tests/SandboxCompile/Program.cs`: `PortfolioFamily`, no-cost-row Warning once, order names, `HtfClosedBar(2,`, `m_wasComplete = false` in `StartCalc`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 15-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. A2-11 kill (pdVWAP does not beat both controls) and the A2 generic kill. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_A2_11_PriorDayVwap.Strategy.CS` in place (§14 item 9); keep `[IOGMode(IOGMode.Disabled)]`; drop `Gate`, `entryGateNeeds`, `ExitMode` (`EGxPreset`), `honorExit()`, `hostGate`, `entryCutoff()` and the unused host exit orders. Never add the file to `PLStudies.csproj`.
- [ ] Drop the port's `FlatBy = new TimeSpan(15, 55, 0);` (`:198`) (N4); `NeedsDaily = false` (G9); header §8: change "Further series: Not applicable" (`:45`) to "Data3 = 1-day (AdvDataStream)." so the Data lines read "Chart: Data1 = 1-minute. Data2 = 15-minute. Data3 = 1-day (AdvDataStream).", as PS-06 (`tests/SandboxCompile/Program.cs:1689`). `DevelopingSource = Own`, `OwnProfileWindow = Rth` in `Create()` and re-applied in `StartCalc` before `base.StartCalc()`; `StartCalc` clears pdVWAP state, `m_wasComplete`, 5-minute and 15-minute state; keep Data2 = 15-minute and the `IsExist(2)` guard after `exitBar()` and the unfilled-entry disarm; RTH test by ET close time, not `IsRth()`; once-per-run `ensureFloor()`; event calendar in `Create()`; `newsWindow()`.
- [ ] pdVWAP accumulator, open filter, acceptance, HL, trigger, market entry, stop, target, short mirror (§3–§5a).
- [ ] `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `GxInvalidate = false` when flat.
- [ ] `Side` (nested `ESide`), `AcceptBars` (nested `EAcceptBars`); Long/Short pairs; `PortfolioFamily` = `"A2"`; roll gate `IsRollWindow(day) || rollOn(1)`; `profileCrossesRoll(prior)`.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; `proposeSize` on the entry path; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Keep `NoEntryMinutesBeforeFlat` (input, constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`. A2-11 moves from `cutHosts` to `cutOwn` at `:384`.
- [ ] `SandboxCompile` counts on `main` @ `cd7c8ab` (counting run, 6073 checks passed): `:203` gate hosts found 78 (`>= 78`), `:233` gate hosts wired 85 (`>= 85`), `:256` resting-book `books` 32 (`>= 32`), `:384` `cutHosts` / `cutOwn` 72 / 42 (`>= 70` / `>= 35`), `:448` `sandboxBook` windows 80 (`>= 80`), `:985–986` `flatBy` / `gx` == 138, `:1058` `maxHold1 == 3`, `:1061` `holds == 35 && byHeader == 11`, `:1321` `gateHosts` 85 (`>= 85`), `cutHosts` 72 (`>= 72`), `d2Hosts` 103 (`>= 100`). Recompute at PR time. **A2-11 effect:** dropping `Gate` / `hostGate` / `entryCutoff()` removes A2-11 from `:203` (78 → 77), `:233` (85 → 84), `:1321` `gateHosts` (85 → 84) and `cutHosts` (72 → 71), and moves it from `cutHosts` to `cutOwn` at `:384` (`cutOwn` 42 → 43). The port has no `sandboxBook()`, so `:256` and `:448` are unchanged. The `logMissingData("Data2")` guard stays, so `d2Hosts` is unchanged. The port already selects `ESessionExit.FlatBy` (`:272`), so `flatBy` / `gx` stay 138. `holds` unchanged. **Exactly at their floors on `cd7c8ab`:** `:203` (78), `:233` (85), `:256` (32), `:448` (80), `:1321` `gateHosts` (85) and `cutHosts` (72). The A2-11 rebuild takes `:203`, `:233` and `:1321` `gateHosts` and `cutHosts` below their floors. The PR that takes a count below its floor lowers it, naming the strategy. The Batch 6 rebuilds still to land (PS-09, PS-20) and the Batch 10 rebuilds will shift these counts, so recompute on the `main` of the day.
- [ ] Add a dedicated A2-11 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, order names, `HtfClosedBar(2,`, unfilled-entry disarm before the `IsExist(2)` guard, `GxInvalidate` cleared when flat, `ensureFloor` once, no host exit orders, event calendar enabled, RTH test not `IsRth()`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: RTH open below pdVWAP (prior RTH VWAP). Acceptance: `AcceptBars` consecutive 15-minute closes above pdVWAP. HL: first 5-minute higher low above pdVWAP. Entry: market on a 1-minute close above the HL bar high. Stop: HL − 1 tick, ≥ floor. Target: nearer of prior-day high / prior VAH if ≥ 1 R. Flat 15:55 ET. Short mirror.

## 14. Locked decisions (Ettienne, 2026-12-27)

**0 open questions remain.** All 9 items are **Locked (Ettienne, 2026-12-27)** with the recommended default: the items Ettienne answered on his 2026-12-27 card, and the rest by his approval of 2026-12-27, "Lock all 19 remaining §14 defaults and mark PR #273 ready for merge", which covers the Batch 11 scope (SW-06, VW-08, A2-11, build-order rows 33–35) and all 27 Batch 11 §14 recommended defaults (10 / 8 / 9).
1. **pdVWAP — Locked (Ettienne, 2026-12-27): the prior trading day's RTH VWAP (RTH value bars only), latched at that day's RTH value end.** Alternative: the chart Session-slot VWAP as the port, which includes overnight bars on a 24h chart. (§3.)
2. **Acceptance — Locked (Ettienne, 2026-12-27): `AcceptBars` consecutive closed RTH 15-minute Data2 closes strictly beyond pdVWAP.** (§4 step 3.)
3. **Data2 — Locked (Ettienne, 2026-12-27): keep Data2 = 15-minute (read by the port; pinned by `SandboxCompile` `:319`), daily series on Data3, `AdvDataStream = 3`.** Alternative: build 15-minute bars from Data1 and drop Data2. (§2.)
4. **HL — Locked (Ettienne, 2026-12-27): the port's definition (first completed RTH 5-minute bar whose low is above pdVWAP and above the prior 5-minute low); cancelled by a completed 5-minute close back below pdVWAP.** Alternative: fractal HL (Cat. §2.1). (§4 steps 4, 8.)
5. **Trigger — Locked (Ettienne, 2026-12-27): market on the first closed 1-minute close above the HL bar high.** (§4 step 5.)
6. **Target — Locked (Ettienne, 2026-12-27): nearer of prior RTH high and prior VAH above entry, ≥ 1.0 R, else skip.** (§5.)
7. **Short side — Locked (Ettienne, 2026-12-27): mechanical mirror below pdVWAP, `Side` default `Both`.** Alternative: long only as the port. (§5a.)
8. **Controls — Locked (Ettienne, 2026-12-27): prior-day midpoint and prior POC controls run offline with the same rules.** Alternative: typed `ELevelSource { PdVwap, PriorMid, PriorPoc }` input. (§8.1, §10.)
9. **File — Locked (Ettienne, 2026-12-27): rebuild in place**, keeping `sandbox/_A2_11_PriorDayVwap.Strategy.CS` and the class name. (Current code.)

## 15. Sources
Cat. A2-11, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.57 §3–§8, §7.6a, §7.9; `specs/strategies/31-vw-06-poc-vwap-skew-pullback.md`; `/workspace/educator-notes/sandbox-studies/batch-00.md` (A2-11); `/workspace/educator-notes/sandbox-studies/recheck-vs-stack.md`; `results/sandbox/slot-results.csv`; the *Strategy-planning phase* Page queue row 35; code on `origin/main` @ `cd7c8ab`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_VpVwapEngine.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_A2_11_PriorDayVwap.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Open below pdVWAP | §4 step 2 |
| 2 consecutive 15m closes above pdVWAP | §4 step 3; §14 item 2 |
| First 5m pullback HL above pdVWAP | §4 step 4; §14 item 4 |
| 1m break of structure | §4 step 5; §14 item 5 |
| Stop HL − 1 tick, floored | §5 |
| Target nearer of prior-day high / prior VAH if ≥ 1 R, else skip | §5; §14 item 6 |
| Skip first session after a splice | §7 |
| Controls prior-day midpoint and prior POC; kill | §10; §11; §14 item 8 |
| `SandboxCompile` counts | §12 |
