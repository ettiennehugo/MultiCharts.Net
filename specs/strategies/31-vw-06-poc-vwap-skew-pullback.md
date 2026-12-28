# VW-06 · POC–VWAP skew pullback — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `SkewSigmaLong` / `SkewSigmaShort` (0.5), `PullbackSigmaLong` / `PullbackSigmaShort` (0.25) and `StopSigmaLong` / `StopSigmaShort` (1.5) are σ multiples, not percentages.

**Rev 1.3 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.3 locks the Batch 10 scope (SW-05, VW-06, PS-21, build-order rows 30–32) and all eight VW-06 §14 recommended defaults with Ettienne's approval of 2026-12-27 ("271 looks good, can I merge it?"): every §14 item is marked **Locked (Ettienne, 2026-12-27)**, and the body's former PROPOSED markers for those items now read locked; **0 open questions remain.** No rule changes from Rev 1.2. The overview citation is rev 1.53. Docs only.

**Rev 1.2 (draft), Sunday 27 Dec 2026 (CT).** Rev 1.2 records Coder's Rev 1.1 re-check of Draft PR #271 (`2138e9f`), optional note R3, checked against `_PriceActionEngine.Function.CS` on `origin/main` @ `734dac8`. R3 asked to change the pivot-label citation `:474–476` to `:472–474`. The label rule is on `:474` (`prevSame = pivot(layer, isHigh, 0)`) and `:476` (the `HL` / `LH` assignment); `:472–473` are the `addPivot` signature and its opening brace. The citation is therefore widened to `:472–476`, which covers both ranges, rather than moved to `:472–474`. No rule changes. The 8 §14 items stay open with their recommended defaults. Docs only.

**Rev 1.1 (draft), Sunday 27 Dec 2026 (CT).** Rev 1.1 folds in Coder's technical review of Draft PR #271 (`4fe1420`; VW-06: 0 blockers, gaps G1, G2, G7 and G8, nit N5), checked against the live code on `cursor/batch10-specs` @ `4fe1420` (base `origin/main` @ `734dac8`). **G1 / N5:** the `SandboxCompile` citations are corrected to `:384` (`cutHosts` / `cutOwn`), `:448` (`sandboxBook` windows) and `:1320` (`gateHosts` / `cutHosts` / `d2Hosts`). **G2:** §12 lists every assertion exactly at its floor on `734dac8` and VW-06's effect on each (`:203`, `:233`, `:256`, `:448`, `gateHosts` and `cutHosts` each fall by 1). **G7:** §2 no longer says a missing Data2 reaches the runtime guard; `PriceActionConfig.dataStream = 2` calls `requireDataStream` (`_CustomSignal.Strategy.CS:4587`, `:5490–5495`), which throws at startup when Data2 is not on the chart. **G8:** the pullback test compares `p.price` with the RTH VWAP and σ of the **confirmation bar**, and the HL / LH label may be relative to an overnight or prior-session pivot, while the pivot's own extreme must be in the current RTH session. The 8 §14 items stay open with their recommended defaults (item 5 updated). Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 10 spec for VW-06 (build-order row 31 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after SW-05), written for Coder's technical review and Ettienne's §14 decisions. The Batch 10 scope (SW-05, VW-06, PS-21, rows 30–32) follows Ettienne's "Yes" of 2026-12-27 to drafting the Batch 10 strategy specs; it was not yet confirmed as a scope at Rev 1.0; Ettienne approved the Batch 10 scope and specs on 2026-12-27 ("271 looks good, can I merge it?"). Checked against `origin/main` @ `734dac8` (after PR #269 merged the locked Batch 9 Rev 1.2 specs and PR #270 merged the TS-06 rebuild): `specs/trading-idea-catalogue.md` (VW-06; §2.1 units; §2.2 HL entry), `specs/strategies/00-programme-overview.md` rev 1.49, `specs/strategies/21-vw-03-sigma-band-expansion-continuation.md` (local RTH VWAP accumulator, sample alignment), `specs/strategies/27-ps-10-developing-poc-migration-join.md` (confirmed-HL buy-stop, `trigger-passed` on the current Data1 close, pending-stop lifecycle), `/workspace/educator-notes/sandbox-studies/batch-03.md` (VW-06 port review), and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PriceActionEngine.Function.CS`, `_VpVwapEngine.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_VW_06_POCVWAPSkew.Strategy.CS`, `sandbox/_VW_03_BandExpansionContinuation.Strategy.CS`, `sandbox/_VW_01_TrendDayFirst.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_10_DevelopingPOCMigration.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–9 review lessons are built in (RTH bars tested by explicit ET close time, never `IsRth()`; the intra-bar order day reset → `exitBar()` → `!IsExist(2)` guard → pending-stop resend → new-bar detection → setup; multi-bar state reset at the day change; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()` with `newsWindow()`; once-per-run `ensureFloor()`; the pending-stop lifecycle with `exitDisarm()`; the `trigger-passed` guard on `Bars.Close[0]`; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). Rules the sources did not settle were marked **PROPOSED** and listed in §14; the locking revision marks them locked by Ettienne's approval of 2026-12-27. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** When the developing POC sits above VWAP, the *mode* of business is above the *mean*. Most volume accepted higher prices, so dips below VWAP are cheap relative to where business is being done (Cat. VW-06, "Why it might work").
- **Source.** Levy (P-profile: buying below VWAP when value is skewed up); author's operationalisation (Cat. VW-06).
- **Evidence.** **E/H** · untested · Lit: Book (Cat. VW-06).
- **Question this host answers:** does buying a 5-minute HL at or below VWAP − 0.25σ, only when the developing POC is ≥ 0.5σ above VWAP after 11:00, do better than the same entry without the skew filter? **Kill:** the skew filter adds < 0.05 R (Cat. VW-06 "Test").
- **Frequency (est.):** 2–5 per month (Cat. VW-06). **Fails when:** the skew is a stale morning artefact (Cat. VW-06).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 5m (Cat. VW-06). ES first; NQ as replication.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 5-minute** (same symbol, same template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` as **Data3**, so the research chart sets `AdvDataStream = 3` (the input default stays 0 = not set, Prog §7.8.1). The port's header declares "Data2 = 5-minute" (`:42`) but builds 5-minute bars from Data1 with `((int)tod.TotalMinutes) % 5 != 0` and `lbBar(i)` ring reads (`:198–202`). The rebuild reads closed 5-minute Data2 bars with `HtfClosedBar(2, …)` and keeps the `if (!IsExist(2)) { logMissingData("Data2"); return; }` guard after `exitBar()` (the port has it at `:197`, after the position checks). The guard only helps once the study is running. **Rev 1.1 (G7):** the rebuild enables PRICEACTION on Data2 (`PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;`, §3), and starting PRICEACTION calls `requireDataStream("PriceActionConfig.dataStream", PriceActionConfig.dataStream)` (`_CustomSignal.Strategy.CS:4587`), which throws `ArgumentException` at startup when `MaxDataStream >= 1 && stream > MaxDataStream` (`:5490–5495`). A chart without Data2 therefore stops at startup with that exception; the `IsExist(2)` guard is kept after `exitBar()` as the shared pattern, but a missing Data2 does not reach it.
- **Signal stream.** 5-minute closes, pivots, VWAP and σ samples come from Data2 / the Data1 accumulator. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_CmeSessionClock.Function.CS:373`). The RTH VWAP accumulator and the developing RTH profile use bars with ET close in (09:30, 16:00] (early close: the `_CmeHolidays` RTH end). The port uses `IsRth()` (`:191`, `:193`).
- **Data.** 1m · W-M; developing profile approximate on 1m, parity-checked in W-T (Cat. VW-06 "Data").

## Current code on `main` (checked on `origin/main` @ `734dac8`)
`sandbox/_VW_06_POCVWAPSkew.Strategy.CS` (class `_VW_06_POCVWAPSkew`, base `_VolumeProfileFuturesBase`, 284 lines) is a 2026-11-15 sandbox port with later shared fixes (Coder 2026-11-22 flat-by entry cut-off and `NoEntryMinutesBeforeFlat`; the #159 sizer; the 2026-12-20 no-cost-row rule in `widen()`). It is **not** a full-spec build. Educator review status: **minor gaps** ("almost exact. No short for the opposite skew. Session vs RTH VWAP", `batch-03.md`). No file derives from it or names the class outside its own file and the `tests/SandboxCompile/Program.cs` batch lists. No slot result for it was found in `results/sandbox/slot-results.csv`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Developing profile | Own RTH developing profile `RthProfile()` (`DevelopingSource = Own`, `OwnProfileWindow = Rth`) (§14 item 1) | `RangeProfileAfter(1, m_open, Bars.Time[0])` from the first `IsRth()` bar (`:199`) |
| VWAP and σ | Local RTH accumulator from the first bar with ET close > 09:30, as VW-03 (§14 item 2) | `CurrentVwap1` / `CurrentVwapSigma1` with `Vwap1Type = EVwapType.Session` (`:174`, `:194`), which resets at 18:00 ET on a Globex chart |
| Skew filter | dev POC − VWAP ≥ `SkewSigmaLong` × σ (0.5; sweep {0.5, 1}), tested at the HL's confirmation bar (§14 item 3) | `dev.poc - vwap < 0.5 * sig` (`:200`) |
| Start time | 5-minute bars with ET close strictly after 11:00 (§14 item 4) | `tod < m_rthStart + 90 min` (`:196`) |
| Pullback HL | First confirmed layer-0 PRICEACTION pivot low on Data2 labelled `EPivotLabel.HL` with `p.price <= VWAP − PullbackSigmaLong × σ` (§14 item 5) | 5-minute low > previous 5-minute low, and that low ≤ VWAP − 0.25σ (`:201–203`) |
| Entry | Buy-stop 1 tick above the confirming 5m bar's high, valid 2 five-minute bars; `trigger-passed` if the current Data1 close is at or above the trigger (§14 item 6) | buy-stop 1 tick above the 5m high, resting book (`:204`, `:207`) |
| Stop | VWAP − 1.5σ at the arm, widened to the cost floor | same (`:205`) |
| Target | Developing POC at the arm, frozen | `dev.poc` (`:207`) |
| Short side | Mechanical mirror, `Side` default `Both` (§14 item 7) | long only |
| Session flatten | 15:55 ET (GX `FlatBy`, `FlatByHHMM = -1`) | `FlatBy`, `-1` (`:229–230`) |
| Attempts | One attempt per trading day | `m_done` per day |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`) | `rollOn(1)` (`:193`) |
| News | Tier-1 `EventBlackout` with the calendar enabled; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"VW"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (§14 item 8)
- Keep the file and class name `sandbox/_VW_06_POCVWAPSkew.Strategy.CS` / `_VW_06_POCVWAPSkew` and rebuild it in place. No derived class depends on it.
- Replace `hostGate(bool buy)` / `entryCutoff()` with the own-entry `entryOpen()` pattern; replace `sandboxBook()` / `RestingEntry` with the direct pending-stop resend (§5); drop `Gate` (`EEntryGate`, `entryGateNeeds`) and `ExitMode` (`EGxPreset`, `honorExit()`); drop `RangeProfiles.enabled`, `requireRing(1, 2000, …)` and `lbBar`, which the Data2 reads replace.

## 3. Engines
- **F-DEV (developing RTH profile).** `VpExtra RthProfile()` (`_VolumeProfileFuturesBase.Strategy.CS:527–530`) returns the developing Own RTH profile, `DevelopingExtra(DevProfileDataStream)` (`_VolumeProfileBase.Strategy.CS:973`), when `OwnProfileWindow == EOwnProfileWindow.Rth` and `DevelopingSource == EDevelopingSource.Own`, else `null`. `DevelopingSource` and `OwnProfileWindow` are `[Input]`s, so `Create()` sets `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` and `StartCalc` re-applies both **before** `base.StartCalc()` (`tests/SandboxCompile/Program.cs:858`). Use only a profile with `poc > 0`; otherwise skip `no-profile`.
- **F-VWAP (RTH).** A local RTH accumulator inside the strategy, built as VW-03's (spec 21 §3): Σ(p × v), Σ(p² × v), Σ v over Data1 bars with ET close time in (09:30, 16:00], p = (H + L + C) / 3, v = `max(1, Volume)`; VWAP = Σpv / Σv, σ = sqrt(max(0, Σp²v / Σv − VWAP²)) (engine formula, `_VpVwapEngine.Function.CS:349`). `VwapAnchor = ChartSession` uses `CurrentVwap1` / `CurrentVwapSigma1` (`_VolumeProfileBase.Strategy.CS:1832,1838`) as the comparison cell; `Vwap1Type` is an `[Input]` (`:508`), so for that cell set `Vwap1Type = EVwapType.Session; Vwap1DataStream = 1;` in `StartCalc` before `base.StartCalc()` only when `VwapAnchor == ChartSession` (as VW-03). **Sample alignment (VW-03 I3):** each 5-minute sample takes VWAP and σ from the accumulator snapshot stored on the Data1 bar whose time equals the Data2 bar's close time.
- **M-MTF (Data2 closes).** `HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v)` (`_CustomSignal.Strategy.CS:4037`) with the M-MTF closed-bar rule (`htfBarZeroClosed`, `:4024`; `HtfClosedIndex`, `:4033`). Typed `EBarState` compares only. A new 5-minute bar is detected by a change of `t`.
- **M-PA (5-minute pivots).** PRICEACTION engine on Data2: `PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;` in `Create()` and again in `StartCalc` after `sizerNeeds`, as `sandbox/_PS_07_OpenDrive.Strategy.CS:576–577,588`. Layer-0 `NewPivotLow` / `NewPivotHigh` (`_PriceActionEngine.Function.CS:195–196`) and `LastLow(0)` / `LastHigh(0)` (`:295–296`) with `_Pivot.price`, `label` (`EPivotLabel { None, HH, LH, HL, LL }`, `:26`), `extremeTime`, `confirmTime` (`:139–151`); read through `PriceActionEngine` (`_CustomSignal.Strategy.CS:491`) once per new engine commit. **Labels (Rev 1.1, G8):** a new pivot is labelled against the previous pivot of the same side and layer (`prevSame = pivot(layer, isHigh, 0)`; a low is `HL` when `price > prevSame.price`, a high `LH` when `price < prevSame.price`, `_PriceActionEngine.Function.CS:472–476`). The engine keeps its pivots across sessions and resets them only on a roll (`OnRoll`, `:252`), so the previous pivot low / high may be an overnight or prior-session pivot. `extremeTime` (`:145`) is the time of the pivot's own extreme bar. A pivot is used only from its confirmation bar (Prog §3 rule 6). `PriceAction` is not changed.
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`: `Create()` enables the calendar as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`; `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`; `minutesToNews()`, `ensureFloor()` and `barMinutes(int ds)` copied from `sandbox/_PS_19_PoorHighRun.Strategy.CS:783,767,798`.
- **M-DAILY.** Not used. `NeedsDaily` stays `false`; Data3 serves only `ThreeCap` through `AdvDataStream = 3`.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown, upward skew; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`); the 5-minute logic runs once per new closed Data2 bar.

**Intra-bar order (on each closed Data1 bar; Batch 7 review B2, matching `sandbox/_PS_19_PoorHighRun.Strategy.CS:503–517`).** (0) First the day reset (step 1), before `exitBar()` and the pending-stop resend. (1) Update the RTH VWAP accumulator on RTH value bars and store its snapshot with this bar's time. (2) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (3) Then `if (!IsExist(2)) { logMissingData("Data2"); return; }`. (4) Then the pending-stop fill check and resend (§5), then detect whether a new 5-minute Data2 bar has closed, keeping one new-bar flag. (5) Then the setup and the arm, reusing the same new-bar flag.

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), clear the accumulator, the attempt flag and any pending stop (`exitDisarm()` when `GxArmed` while flat).
2. **Window.** Only new closed RTH 5-minute bars with ET close time **strictly after** `SkewStartHHMM` (1100) are evaluated (Cat. VW-06 "after 11:00"), so the first is the 11:05 bar (§14 item 4). Entries also stop at the entry cut-off (`entryOpen()` false).
3. **Pullback HL.** On a new PRICEACTION commit with `NewPivotLow` and `p = LastLow(0)`, `p.label == EPivotLabel.HL` and `p.confirmTime` ET strictly after 11:00: read `dev = RthProfile()` and the VWAP / σ snapshot of the confirming bar (§3); skip `warmup` if σ is not > 0 or `dev` is unusable.
   - **Reference bars (Rev 1.1, G8).** Both tests use the developing profile, VWAP and σ as of the **confirmation bar** (the Data2 bar whose time equals `p.confirmTime`), not as of the pivot's extreme bar (`p.extremeTime`): the HL is only known at confirmation, so values at the extreme bar would judge the setup with information from before the signal existed, and the arm, stop and target are all taken at the confirmation bar. `p.price` itself is the extreme's price. The HL's own extreme must be in the current RTH session: `p.extremeTime` on the current trading day with ET close strictly after 09:30 and at or before the RTH value end; otherwise the pivot is ignored (`hl-outside-rth`, Verbose, no attempt consumed). The previous pivot low that gives the `HL` label may be overnight or from an earlier session, because PRICEACTION labels against its previous same-side pivot and does not reset at the session boundary (§3). The short mirror uses the same rules for the LH.
   - **Skew (§14 item 3).** `dev.poc − vwap >= SkewSigmaLong × σ` (0.5; sweep {0.5, 1}), tested at the HL's confirmation bar, not latched. Otherwise `no-skew` (Verbose).
   - **Pullback (§14 item 5).** `p.price <= vwap − PullbackSigmaLong × σ` (0.25), inclusive. Otherwise `no-pullback` (Verbose); a later HL may still qualify. `p.price` is compared with the VWAP and σ of the confirmation bar (above).
   - **First pullback.** The first HL that meets both tests is the day's signal. HLs that fail a test do not consume the attempt.
4. **Arm.** The confirming 5-minute bar is the Data2 bar whose time equals `p.confirmTime`, found by `HtfClosedBar(2, k, …)` (search k ≤ 12, else skip `no-confirm-bar`, Verbose, no attempt consumed), not assumed to be `HtfClosedBar(2, 0)` (as PS-10 §4 step 5). Planned entry = high of that bar + 1 tick. **Trigger already passed:** before arming, if the current Data1 close `Bars.Close[0] >= trigger`, do not arm; skip `trigger-passed` (consumes the day's attempt). Compute the stop and target (§5), check every gate of step 5, the sizer (q ≥ 1), `no-target` and `stop-beyond-entry`, then `exitPlan` and the first `Send` of buy-stop `VW06LE` (`m_leStp`) in the same `CalcBar`.
5. **Gates.** No arm on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), after the entry cut-off (`entryOpen()` false), while a position is open, when the day's attempt is used, or when `Side` blocks the side (`side-off`). Gates are checked at the arm and on every resend bar.
6. **Attempts.** One attempt per trading day, both sides together. Consumed when the stop is first armed, or by a `size-0` / `no-target` / `stop-beyond-entry` / `trigger-passed` / `side-off` / gate skip at the arm; a cancelled or expired stop does not give it back.
7. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = `vwap − StopSigmaLong × σ` (1.5), VWAP and σ at the arm bar, frozen. `VW06LS`. Widened to `m_floorTicks` ticks from the planned entry when shorter. If the stop is not at least 1 tick below the planned entry, skip `stop-beyond-entry`. | Cat. VW-06 "VWAP − 1.5σ, floored" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()`. A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Limit `VW06LT` at `dev.poc` read at the arm bar, frozen. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)`. | Cat. VW-06 "developing POC" |
| **No target behind entry** | If `dev.poc` is not at least 1 tick above the planned entry, skip `no-target`. | port `:206` |
| **Break-even** | None. `GxConfig.BreakEven = EBreakEven.Off`. | Cat. VW-06 |
| **Time stop** | None beyond the session flatten. `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`. | Cat. VW-06 |
| **Session flatten** | 15:55 ET (GX `FlatBy`, `GxConfig.FlatByHHMM = -1`, early-close aware). | Prog §7.6 |
| **Pending stop-entry lifecycle** | As PS-10 §5. On each pending bar, first the fill check: while flat, `armed && !GxArmed` means the stop filled and was stopped out on the same bar; the attempt is used. Then `proposeSize`; `exitPlan` again whenever `q != m_restQty || !GxArmed`. Re-send on each closed Data1 bar through `(entryOpen() ? m_leStp : null)?.Send(trigger, m_q)`. **Cancel** on a 5-minute close below the HL (`c < p.price`, `hl-broken`), on expiry after `EntryValidBarsLong` (2) new closed 5-minute bars (`expired`), or on a blocking gate at a resend bar: stop re-sending and call `exitDisarm()` when `GxArmed` (`_CustomSignal.Strategy.CS:8119`). | PS-10 §5; §14 item 6 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "VW06"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. `exitPlan` with planned entry = the stop trigger. | Prog §7.1 |
| **Orders** | Entry: buy-stop `VW06LE` (`m_leStp`) / sell-stop `VW06SE` (`m_seStp`), `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557–7572`): `VW06LS` / `VW06SS`, `VW06LT1` / `VW06ST1` (unused), `VW06LT` / `VW06ST`, `VW06LX` / `VW06SX`, `VW06LF` / `VW06SF`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (Locked (Ettienne, 2026-12-27): mechanical mirror, downward skew, §14 item 7)
| Item | Short rule |
|---|---|
| Skew | `vwap − dev.poc >= SkewSigmaShort × σ` at the LH's confirmation bar. |
| Pullback | First confirmed layer-0 pivot high labelled `EPivotLabel.LH`, confirmed after 11:00, with `p.price >= vwap + PullbackSigmaShort × σ`. |
| Entry | Sell-stop `VW06SE` (`m_seStp`) 1 tick below the confirming 5-minute bar's low, valid `EntryValidBarsShort` bars; skip `trigger-passed` if `Bars.Close[0] <= trigger`; cancel on a 5-minute close above the LH. |
| Stop | `vwap + StopSigmaShort × σ`, cost-floored. `VW06SS`. |
| Target | `dev.poc`; skip `no-target` if not at least 1 tick below the planned entry. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 3`). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) at the arm and on every pending bar.
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** `protected override string PortfolioFamily { get { return "VW"; } }`. VW-06 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** RTH 5-minute closes; arms only on HLs confirmed after 11:00 ET and before the flat-by cut-off. The 09:30–09:45 block (Prog §7.6a) is always met.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_x : null)?.Send(`.
- **Flatten.** 15:55 ET; early closes from `_CmeHolidays`.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks new arms and resends; `NewsExitMinutes` (default 0 = off) through `newsWindow()`.
- **Holidays.** A no-RTH day has no developing RTH profile and no RTH VWAP; no setup.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true` (`Off` on a non-futures symbol); no arm on a roll-window day. The developing RTH profile and the RTH VWAP live within one RTH session, so no level spans a splice; all state is cleared at the day reset.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `VwapAnchor` | enum `EVw06VwapAnchor { RthLocal, ChartSession }` | RthLocal | — | RthLocal, ChartSession | Comparison cell | RTH VWAP or chart-session VWAP |
| `SkewStartHHMM` | int | 1100 | ET HHMM | 0931–1530; invalid HHMM throws `ArgumentException` in `StartCalc` | Fixed (Cat. VW-06) | HLs must be confirmed strictly after this time |
| `SkewSigmaLong` / `SkewSigmaShort` | double | 0.5 | × σ | > 0; sweep {0.5, 1} | Sweep axis (Cat. VW-06) | Minimum POC–VWAP skew |
| `PullbackSigmaLong` / `PullbackSigmaShort` | double | 0.25 | × σ | ≥ 0 | Fixed (Cat. VW-06) | Pullback depth beyond VWAP |
| `StopSigmaLong` / `StopSigmaShort` | double | 1.5 | × σ | > 0 | Fixed (Cat. VW-06) | Stop distance from VWAP |
| `EntryValidBarsLong` / `EntryValidBarsShort` | int | 2 | 5-minute bars | 1–12 | Fixed | Life of the pending stop |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                    // default Both
public enum EVw06VwapAnchor { RthLocal, ChartSession }             // default RthLocal
```

Registered sweep = `SkewSigma` ∈ {0.5, 1} → 2 cells (Cat. VW-06), per side (Prog §7.9 item 12). `VwapAnchor = ChartSession` and the no-skew-filter arm are comparison cells, not sweep cells.

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `VwapAnchor`, `SkewStartHHMM` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `VW-06`. Per-line `File.AppendAllText` through the base trace.
- `VW-06 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `SkewSigma`, `VwapAnchor`, `Side`.
- `VW-06 PIVOT side() time() price() label() devPoc() vwap() sigma() skew()` at Verbose; `VW-06 SIGNAL side() time() trigger() stop() target() skew()` and `journalArm` / `logSignal("VW-06", …)` for every arm, traded or skipped.
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `warmup`, `no-profile`, `no-skew`, `no-pullback`, `no-confirm-bar`, `hl-outside-rth`, `trigger-passed`, `no-target`, `stop-beyond-entry`, `hl-broken`, `expired`, `roll-window`, `news`, `event-blackout`, `side-off`, `size-0`, `attempt-used`, `entry-cutoff`. `no-skew` and `no-pullback` are Verbose per pivot and Info once per day.
- `VW-06 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with invariant formatting.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. VW-06).** K-FL on VWAP, plus the same entry without the skew filter. **Kill:** the skew filter adds < 0.05 R.
- **Off-MC tests** (new `tests/Vw06Tests`, PS-25 / PS-07 layout): pure `internal static class _Vw06Rules` outside `#if !VW06_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: accumulator excludes the 09:30 bar; sample alignment; pivot confirmed at 11:00 rejected, at 11:05 accepted; pullback compared with the confirmation bar's VWAP / σ, not the extreme bar's; HL whose extreme is before 09:30 or on a prior day ignored (`hl-outside-rth`); HL labelled against an overnight previous pivot low accepted; skew exactly 0.5σ accepted; skew not latched; pullback exactly VWAP − 0.25σ accepted; HL label required; confirming bar by `p.confirmTime`; trigger = confirming high + 1 tick; `trigger-passed` on the current Data1 close, including `k >= 1`; stop VWAP − 1.5σ and floor widening; `no-target`; expiry after 2 bars; `hl-broken`; one attempt per day; day reset before the resend; `side-off` consumes the attempt; short mirror. Source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 5-minute (Data2) + daily (Data3, `AdvDataStream = 3`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. VW-06 kill (the skew filter adds < 0.05 R over the same entry without it). `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_VW_06_POCVWAPSkew.Strategy.CS` in place (§14 item 8); keep `[IOGMode(IOGMode.Disabled)]`; drop `Gate`, `entryGateNeeds`, `ExitMode` (`EGxPreset`), `honorExit()`, `RestingEntry` / `sandboxBook()`, `RangeProfiles.enabled`, `requireRing` / `lbBar`. Never add the file to `PLStudies.csproj`.
- [ ] `DevelopingSource = Own`, `OwnProfileWindow = Rth` in `Create()` and re-applied in `StartCalc` before `base.StartCalc()`; `RthProfile()`; local RTH VWAP accumulator with snapshot alignment; PRICEACTION on Data2; Data2 through `HtfClosedBar(2, …)`; `IsExist(2)` guard after `exitBar()`; RTH test by ET close time, not `IsRth()`; once-per-run `ensureFloor()`; event calendar in `Create()`; `newsWindow()`.
- [ ] Day reset before `exitBar()` and the resend; 11:00 window; skew and pullback at the confirmation bar; confirming bar by `p.confirmTime`; buy-stop with `trigger-passed` on `Bars.Close[0]`; stop; target; pending lifecycle with `exitDisarm()`; short mirror (§4, §5, §5a).
- [ ] Explicit GX fields; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()`; `GxConfig.FlatByHHMM = -1`.
- [ ] `Side` (nested `ESide`); Long/Short pairs; `PortfolioFamily` = `"VW"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; `proposeSize` on the entry path; `Contracts.UserSpecified`; `RollDetection = ERollDetection.Table`; `optionalCostFloor(1)`.
- [ ] Replace `hostGate(bool buy)` / `entryCutoff()` with exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; send every entry through `(entryOpen() ? m_leStp : null)?.Send(` / `(entryOpen() ? m_seStp : null)?.Send(`.
- [ ] `SandboxCompile` counts on `main` @ `734dac8` (6039 checks passed): `:203` 79 (`>= 79`), `:233` 86 (`>= 86`), `:256` 33 (`>= 33`), `:384` `cutHosts` / `cutOwn` 73 / 42 (`>= 70` / `>= 35`), `:448` 81 (`>= 81`), `:985–986` `flatBy` / `gx` == 138, `:1320` `gateHosts` 86 (`>= 86`), `cutHosts` 73 (`>= 73`), `d2Hosts` 103 (`>= 100`). **VW-06 effect:** dropping `Gate` / `hostGate` / `entryCutoff()` removes VW-06 from `:203` (79 → 78), `:233` (86 → 85), `:1320` `gateHosts` (86 → 85) and `cutHosts` (73 → 72), and moves it from `cutHosts` to `cutOwn` at `:384` (`cutOwn` 42 → 43). Dropping `sandboxBook()` removes it from `:448` (81 → 80) **and** `:256` (33 → 32) (the port sets `m_resting.On = true`, `:207`). `flatBy` / `gx` unchanged (the port already selects `FlatBy`); `d2Hosts` unchanged (the guard stays). **Exactly at their floors on `734dac8`:** `:203` (79), `:233` (86), `:256` (33), `:448` (81), `:1320` `gateHosts` (86) and `cutHosts` (73). The VW-06 rebuild takes all six below their floors. The PR that takes a count below its floor lowers it, naming the strategy. The Batch 6 rebuilds (PS-06, PS-09, PS-20) land before Batch 10 and will shift these counts, so recompute on the `main` of the day.
- [ ] Add a dedicated VW-06 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, Data2 through `HtfClosedBar(2,`, PRICEACTION on Data2, `RthProfile()`, no `CurrentVwap1` in the default path, no host exit orders, event calendar enabled, `ensureFloor` once, `exitDisarm()` on cancel, `trigger-passed`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: developing (Own RTH) POC − RTH VWAP ≥ 0.5σ (sweep 1σ); after 11:00 ET. Entry: the first confirmed 5m HL with price ≤ VWAP − 0.25σ; buy-stop 1 tick above the confirming bar, valid 2 bars (`trigger-passed` if the current Data1 close is already at or above it). Stop: VWAP − 1.5σ, ≥ floor. Target: developing POC. Flat by 15:55 ET. Short mirror.

## 14. Locked decisions (Ettienne, 2026-12-27)

**0 open questions remain.** All eight items are **Locked (Ettienne, 2026-12-27)** with the recommended default, by Ettienne's approval of 2026-12-27, "271 looks good, can I merge it?", which covers the Batch 10 scope (SW-05, VW-06, PS-21, build-order rows 30–32) and all 26 Batch 10 §14 recommended defaults (9 / 8 / 9).
1. **Developing profile — Locked (Ettienne, 2026-12-27): the Own RTH developing profile `RthProfile()`.** Alternative: the port's `RangeProfileAfter`. (§3.)
2. **VWAP anchor — Locked (Ettienne, 2026-12-27): local RTH VWAP and σ from the first bar with ET close > 09:30**, as VW-03; `ChartSession` is a comparison cell. Alternative: the port's chart-session VWAP (includes overnight). (§3.)
3. **Skew test — Locked (Ettienne, 2026-12-27): dev POC − VWAP ≥ 0.5σ (sweep {0.5, 1}), tested at the HL's confirmation bar, not latched.** (§4 step 3.)
4. **Start time — Locked (Ettienne, 2026-12-27): only HLs confirmed on 5-minute bars closing strictly after 11:00 ET.** (§4 step 2.)
5. **Pullback — Locked (Ettienne, 2026-12-27): a confirmed 5-minute pivot low labelled HL with `p.price <= VWAP − 0.25σ` (inclusive), the first that qualifies. Rev 1.1 (G8): VWAP and σ are those of the confirmation bar; the HL's own extreme must be in the current RTH session, but the previous pivot low behind the HL label may be overnight or from an earlier session.** Alternative: the port's two-bar low comparison. (§4 step 3.)
6. **Entry order — Locked (Ettienne, 2026-12-27): buy-stop 1 tick above the confirming 5-minute bar, valid 2 bars, cancelled on a 5-minute close below the HL, `trigger-passed` on `Bars.Close[0]`**, one attempt per day. Alternative: market next bar. (§4 step 4, §5.)
7. **Short side — Locked (Ettienne, 2026-12-27): mechanical mirror (downward skew, LH at or above VWAP + 0.25σ), `Side` default `Both`** (source and port long-only). Alternative: long only. (§5a.)
8. **File — Locked (Ettienne, 2026-12-27): rebuild in place**, keeping `sandbox/_VW_06_POCVWAPSkew.Strategy.CS` and the class name. (Current code.)

## 15. Sources
Cat. VW-06, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.53 §3–§8, §7.6a, §7.9; `specs/strategies/21-vw-03-sigma-band-expansion-continuation.md`; `specs/strategies/27-ps-10-developing-poc-migration-join.md`; `/workspace/educator-notes/sandbox-studies/batch-03.md` (VW-06); the *Strategy-planning phase* Page queue row 31; code on `origin/main` @ `734dac8`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PriceActionEngine.Function.CS`, `_VpVwapEngine.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_VW_06_POCVWAPSkew.Strategy.CS`, `sandbox/_VW_03_BandExpansionContinuation.Strategy.CS`, `sandbox/_PS_07_OpenDrive.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Developing POC − VWAP ≥ 0.5σ; after 11:00 | §4 steps 2–3; §14 items 3–4 |
| Price ≤ VWAP − 0.25σ, then a 5m HL | §4 step 3; §14 item 5 |
| Stop VWAP − 1.5σ, floored | §5 |
| Target developing POC | §5 |
| Sweep skew {0.5σ, 1σ} | §8.1 |
| K-FL on VWAP, no-skew comparison, kill | §10; §11 |
| GX configuration, `SandboxCompile` counts | §5; §12 |
