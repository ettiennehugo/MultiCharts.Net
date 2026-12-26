# VW-01 · Trend-day first VWAP pullback — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Percent input defaults in §8 are fractions, as in PS-02 §8.

**Rev 1.9 (draft), Friday 25 Dec 2026 (CT)** — records that **PR #237** (`35039dc`, merged 2026-12-21) completed the full-spec rebuild of `sandbox/_VW_01_TrendDayFirst.Strategy.CS` to this spec (rev 1.8 rules; commits `9fba93a` rebuild and `5f8ca43` `TimeSpan` format fix and old-segment R close on add fills), including per-input header §17 blocks, off-MC `tests/Vw01Tests/` 110/110, and the native MultiCharts .NET64 verification on EttienneMiniPC (`PLTR` 5-minute, `FixedContracts` = 2, 2024: one startup no-cost-row `Warning`, kept running, 2 closed trades; `@ES` 5-minute + Daily, 2024: `floorTicks(14)`, ADV20 from Data2, `ThreeCap` skips at Info and 3 closed short trades with `FixedContracts` = 2; 0 compile errors, 0 runtime errors). **Trailing-start trigger aligned to `_GenericExit`:** in `TargetMode = Trail`, shared `_GenericExit` `ETrailStart.AtTrigger` (`TrailStartUnit` `RMultiple`, `TrailStartValue` 1.0) starts the trail on the closed bar's **close** (long: close ≥ entry + 1 R; short: close ≤ entry − 1 R; GX spec §4.4), while §5 / §5a said the bar's high / low. Ettienne asked for the spec to be aligned on 2026-12-25, the same close-based alignment he confirmed for PS-01 on 2026-12-21, so shared `_GenericExit` stays unchanged and §5 / §5a now say close. The "Current code on `main`" section, §6, §8.0, §9, §12 and §14 item 8 are updated to the rebuilt code; the rev 1.8 notes that described the catalogue port are replaced, and the rev 1.8 changelog entry below is kept as history. Docs only.

**Rev 1.8 (draft), Monday 21 Dec 2026 (CT)** — aligned with `origin/main` @ `47e07d0` (after #226, #227, #229 and #230) so Coder can review the spec against the code, in the style of PS-02 spec 01 rev 1.10 / 1.11. `sandbox/_VW_01_TrendDayFirst.Strategy.CS` on `main` is the 2026-11-15 catalogue port with later shared fixes, **not** the full-spec rebuild that Ettienne confirmed on 2026-11-22 (`specs/batch1-full-spec-plan.md`, decision 3; only PS-02 has been rebuilt, #172). This revision keeps the approved target rules (§§1–13) and records what the code does today in the new **Current code** section after §2, in the §6 sizing rewrite, the §8 code-input table and the §14 code-gap items. Changes: target file name corrected to `_VW_01_TrendDayFirst`; §2 data layout; cost floor `optionalCostFloor(1)` (#230) and the superseded 1%-equity skip (§5, §5a); §6 rewritten for the #159 shared three-cap sizer, `AdvDataStream` and the M-PORT `MinOfProposed` default (#226) and add legs (#227); §8 code inputs (9 `[Input]`s); §9 logging as coded; §12 checklist status; §14 new items on the code gaps and the resolved no-cost-row rule (Ettienne 2026-12-20). Docs only.

**Rev 1.7 (draft), 11 Nov 2026 (EST)** — owner short-side answers applied (Ettienne 2026-11-11 09:52 ET: *"1. Yes, flag it and don't trade it.  2. Yes, and big-winner rule applies to it.  3. Accept them for now and we can clarify them using testing - note that in the signals that testing needs to confirm the short side trades. 4. Get their own values.  5. Yes, trail the whole position, log an info message.  6. Make it an input setting using an enum  7. Yes keep it the same - we might have to change it later on for the short side so make a note of that."*): own-mirror short accepted pending test confirmation (§5a note, §10, §12); Long/Short input pairs (§8.2); T1 already passed at fill ⇒ skip T1, trail all, Info line (Prog §7.2a).

**Rev 1.6 (draft), 11 Nov 2026 (EST)** — short side (down trend day) written out rule by rule in new §5a (Ettienne 2026-11-11 09:36 ET: *"Please review the strategies thoroughly and make sure that where shorts are involved, we have clarity around handling the short scenario's."*); conventions in Prog §7.9. No owner-approved rule changed in meaning.

**Rev 1.5 (draft), 10 Nov 2026 (EST)** — add inputs (`AddMode` etc., default None) per Prog §7.7, owner-approved 22:06 ET.

**Rev 1.4 (draft), 10 Nov 2026 (EST)** — §8.1 Variants added: every true variation is selectable via Inputs, default = primary (owner, 20:31 ET). Multi-value inputs are typed C# enums, not ints or strings (owner, 20:34 ET; Prog §3 rules 8–9).

**Rev 1.3 (draft), 10 Nov 2026 (EST)** — Kindle check of Keller B1 Ch 4.3 (VWAP Setup 1, Loc ~1307–1358) and Dale VP Setup #2 applied (Kindle locations / pages; quotes read from page images, may differ slightly). Rev 1.1: costs, 2 contracts, news exit, holdout. Batch 1, build order #3. Shared rules: [00-programme-overview.md](00-programme-overview.md) (*Prog §x*). Catalogue: § VW-01; definitions §2.2 (trend day, HL entry). Target file: `sandbox/_VW_01_TrendDayFirst.Strategy.CS`, class `_VW_01_TrendDayFirst` (rev 1.8: the file on `main`; earlier revisions named `_VW_01_TrendDayVwapPullback`, which does not exist). Stage: sandbox. Acceptance policy: `catalogue-default`.

## 1. Purpose and edge (with sources)
- **Mechanism.** On a day already classified as a trend day, session VWAP is the benchmark execution algorithms are measured against. Buy-side algorithms that are behind schedule buy at or below VWAP, and day traders who faded the trend cover there (Cat. VW-01). Keller B1 Part IV, setup 1: on a trend day, take the first or second VWAP touch, stop modestly beyond, target new extremes. Keller's day-type meter: repeated crossings or a flat VWAP mean balance; a one-sided sloping VWAP means trend.
- **Keller B1 Ch 4.3, VWAP Setup 1 (Kindle Loc ~1307–1358), checked 2026-11-10:**
  - "qualified trend session (one-sided, price sustained on one side of a sloping VWAP); entry at the first/second VWAP touch, stop modestly beyond (through the value building on the far side), target new extremes."
  - "qualify the day/context first". The day type is read from crossings, slope and range expansion, and labelled 30–60 minutes into the session (Drill 4.3).
  - Failure: "the pullback that accepts across VWAP and builds volume there is… the day changing type: exit, don't average."
  - Skip touches that sit in an LVN vacuum.
  - VWAP is cumulative from the session open.
  - Keller's grade: mechanism A, composite B.
  - Checked, not specified in Keller B1 Ch 4.3: any numeric thresholds, the touch definition, stop size in ticks or σ, a trailing rule, and RTH vs full-session VWAP.
- **Dale, *Volume Profile: The Insider's Guide to Trading*, Setup #2 Trend (pp. 81–89):**
  - Mark the heaviest level of a volume cluster formed in a pause inside a strong trend.
  - Enter on the first touch in the trend direction, "no need for any sort of confirmation". Stop in the LVN beyond the cluster. No trailing rule.
  - pp. 98/100: intraday SL/PT about 10–20% of the average daily ATR (swing 0.5–4× daily ATR).
  - This is the catalogue's **PS-12 / DV-04** trend-cluster pullback (Dale limit variant, Example 34, manual §3.38). It is cross-referenced here as a **future alternative** to VW-01's pullback concept (cluster level instead of VWAP; limit, no HL confirmation). It is not a new batch-1 strategy and does not change VW-01.
  - The 10–20% daily-ATR band is logged as a stop-size stratifier (`stopPctDailyAtr`), not used as a rule.
- **Evidence and the bar to clear.** Grade **B (0)** for generic VWAP touches and **D** for this conditional setup; untested. Telonics (Oct 2026): VWAP bounce rate 50.2% over 21,541 touches, and shuffling volume left 14 of 14 measurements unchanged. RipBacktest (Oct 2026): ES VWAP trend-following PF 0.89 after costs (Cat. §0 item 2). VW-01 is admissible only as a *conditional* setup that must beat a volume-shuffled VWAP and a distance-matched SMA. If it cannot, the catalogue reframes it as "trend-day pullback, any average".

## 2. Instruments and timeframes
@ES, then @NQ; CL/GC later (Cat. VW-01). Data1 = @ES 5-minute, dxFeed continuous unadjusted, 24h Globex template. Classification and HL on 5m. Warm-up: 20 sessions (ATR5 and engines); trading days start after the first full RTH session.

**RTH VWAP (important).** The F-VWAP `Session` slot resets at the chart session start (18:00 ET on a Globex chart, manual §5.10), but the catalogue's trend-day definition is RTH-anchored ("since 09:45"). **PROPOSED – owner to confirm** (Keller says VWAP is cumulative from the session open but does not say RTH or full session; checked: not specified in Keller B1 Ch 4.3): the strategy keeps a local RTH VWAP accumulator. It resets on the first RTH bar (09:30 ET bar), accumulates typical price (H + L + C) / 3 × volume per closed 5m bar, and computes σ as the volume-weighted standard deviation of typical price (the same definition as M-AVWAP σ, Cat. §2.2). Alternative: run Data1 on a day-session (RTH) template and use the `Session` slot; Selected by `VwapAnchor` (§8.1) and written in the CFG line. The same accumulator also produces the two control series (§10).

## Current code on `main` (rev 1.9, checked on `origin/main` @ `35039dc`)
The file on `main` is `sandbox/_VW_01_TrendDayFirst.Strategy.CS` (class `_VW_01_TrendDayFirst`, base `_VolumeProfileFuturesBase`). **Rev 1.9: it is now the full-spec rebuild of this spec.** PR #237 (`35039dc`, merged 2026-12-21; commits `9fba93a` rebuild and `5f8ca43` `TimeSpan` `hh\:mm` format fix after a native `FormatException`, plus the old-segment R close in `onAddFill`) replaced the 2026-11-15 catalogue port, completing the 2026-11-22 decision 3 full-spec rebuild for VW-01 (`specs/batch1-full-spec-plan.md`). PS-02 (#172), PS-01 (#235) and VW-01 are rebuilt; AV-02, AV-01 and OF-01 remain. The rebuild was checked off-MC (`tests/Vw01Tests/` 110/110) and natively in MultiCharts .NET64 on EttienneMiniPC: `PLTR` 5-minute, `FixedContracts` = 2, 2024, one startup `Warning` (no cost row, `floorTicks(0)`), kept running, 11 trend days classified, 8 touches, 2 closed trades (one positive-R `FLATBY` after a T1 partial and trail, one negative-R `INVALIDATE` after declassification); `@ES` 5-minute + Daily, 2024, `floorTicks(14)`, ADV20 from Data2 Daily, 15 trend days, 10 touches, `ThreeCap` skipped all 4 setups at Info (`AdvWarmup` 1, `Allocation` 3), and `FixedContracts` = 2 closed 3 short trades (two positive-R after T1 partials and trailing, one negative-R `STOP`); 0 compile errors, 0 runtime errors, 0 exceptions. The code's `RulesVersion` string (`spec03-rev1.8`) and header still name spec rev 1.8; rev 1.9 changes no trading rule except the written Trail-mode trailing-start price (below), which now matches what GX does.

| Item | Target (this spec) | Code on `main` (PR #237 rebuild) |
|---|---|---|
| Data | §2: Data1 = 5-minute | Data1 = 5-minute, or Data1 = 1-minute with Data2 = 5-minute. Classification, episodes, LVN skip and HL/LH trigger run on closed 5-minute signal bars; pending-entry resend, sizing and the GX exit bar run on every closed Data1 bar. `ThreeCap` needs the daily series on `AdvDataStream` (§6) |
| VWAP | Local RTH VWAP accumulator (`VwapAnchor = RthLocal`, PROPOSED) or the `Session` slot on an RTH template | `VwapAnchor` enum `EVwapAnchor { RthLocal, ChartSession }`, default `RthLocal` (local RTH accumulator with σ); `ChartSession` uses the F-VWAP `Session` slot |
| Trend-day classifier | From `ClassifyHHMM` 10:30: (a) ≤ 1 close below VWAP since 09:45, (b) slope > 0.15 × ATR5 per bar, (c) developing POC migration ≥ 0.5 × ATR5; sticky unless declassified | Same three legs on the 5-minute signal series: `MaxClosesThroughVwapLong/Short` 1, `SlopeAtrPerBarLong/Short` 0.15 with ATR5 = `averageTrueRange(s, 14)`, `PocMigrationAtrLong/Short` 0.5; sticky unless declassified by accept-across |
| Touch / episode | Touch episodes, `TouchMode`, `EpisodeMaxBars`, LVN skip | Coded: `TouchMode` enum `ETouchMode { FirstOrSecond, FirstOnly, SecondOnly }`, `TouchBandSigmaLong/Short` 0.25, `EpisodeMaxBarsLong/Short` 6, `LvnSkip` default true |
| Trigger / entry | Confirmed 5m HL; buy-stop = confirming bar high + 1 tick | Same: PRICEACTION layer-0 `EPivotLabel.HL` (short `EPivotLabel.LH`) on the 5-minute signal series; the resting entry stop `VW01LE` / `VW01SE` is re-sent on every closed Data1 bar while pending |
| Sides | Long and short (`Side`, §5a) | Long and short: `Side` enum `ESide { Both, LongOnly, ShortOnly }`, default `Both`; short side marked `SHORT SIDE UNCONFIRMED` |
| Initial stop | Farther of VWAP − 1 σ and HL − 1 tick, floored | Same, with `StopSigmaLong/Short` 1.0, widened to `optionalCostFloor(1)` resolved once at startup behind `m_floorResolved` (#230) |
| Target | Half at the frozen RTH session high, runner trailed on VWAP (EX-04) | Embedded GX: `TargetMode = SessionHigh` → `ScaleOutThenRunner`, 50% at the frozen RTH session extreme (`VW01LT1` / `VW01ST1`), runner trailed on RTH VWAP −/+ `TrailOffsetTicksLong/Short` (EX-04, GX `ETrailMode.BarExtreme` fed by `GxTrailLow` / `GxTrailHigh`, `ETrailStart.AfterT1`); T1 already passed → T1 skipped, whole position trails (`ETrailStart.Immediately`, `VW01 Info: T1-SKIPPED`); `TargetMode = Trail` → no fixed target, `ETrailStart.AtTrigger`, `RMultiple` 1.0 |
| Trailing start (Trail mode) | +1 R on the closed bar's **close** (rev 1.9) | Shared `_GenericExit` `ETrailStart.AtTrigger`: closed bar close ≥ entry + 1 R (short: close ≤ entry − 1 R) starts the trail |
| Invalidation | `AcceptAcrossExit`: 2 closes across VWAP with ≥ median volume | Coded: `AcceptAcrossExit` default true, `AcceptAcrossClosesLong/Short` 2, via `GxInvalidate`; declassifies the day |
| Session exit | FlatBy 15:55 ET | GX `SessionExit = FlatBy`, `FlatByHHMM` from `FlatHHMM` 1555 (early-close aware) |
| Entry cut-off | 15:30 ET | `EntryEndHHMM` 1530 and `NoEntryMinutesBeforeFlat` 25 |
| One trade per day | Yes | `m_done` after a fill; roll-window days skipped |
| News / events | Blackout, `NewsExitMinutes` | Tier-1 `EventBlackout` holds off arming; `NewsExitMinutes` input (default 0 = off) passed to GX |
| Adds | `AddMode` default None | `AddMode` enum `EAddMode { None, OnNewPullback }`, default `None`; `MaxAdds`, `AddContracts`, `AddMinRLong/Short`, `AddStopMode`; adds armed with `portfolioArmAdd` |
| Rule inputs | §8 typed inputs and §8.2 Long/Short pairs | 44 `[Input]`s (plus inherited `TraceLevel`), including the Long/Short pairs; each documented in header §17 |
| Sizing | #159 ThreeCap | `sizerNeeds(...)` in `StartCalc`; `proposeSize(m_side, m_trigger, m_structuralStop, m_widened)` on every closed Data1 bar while the entry stop is pending; q < 1 → skip `risk-budget` and day done |
| Event tags | `logSignal("VW01", …)` | Coded on armed HL/LH triggers and side-off skips; ctx carries the P2-VWAP and SMA control values, b and `stopPctDailyAtr` |

## 3. Engines
| Need | Engine / member |
|---|---|
| RTH VWAP + σ, slope | Local accumulator (above) |
| Developing RTH POC (classifier) | F-DEV Own RTH profile: `DevelopingSource = EDevelopingSource.Own`, `OwnProfileWindow = EOwnProfileWindow.Rth`, `RthProfile()` / `DevelopingExtra(1).poc`, read at each closed bar |
| IB (09:30–10:30) | F-SESS `SessionStats` (`ibHigh`, `ibLow`, `ibComplete`) |
| ATR5 | `averageTrueRange(Bars, 14)` |
| HL trigger | PRICEACTION layer 0, `EPivotLabel.HL` |
| Session, news, roll, cost floor, sizing, journal | As PS-02 §3 |

## 4. Entry rules (long shown; the short side on a down trend day is written out in §5a)
1. **Classification time** C = `ClassifyHHMM` (default 10:30 ET; sweep {10:30, 11:00}). 10:30 is 60 minutes in, inside Keller's 30–60 minute labelling window (Ch 4.3, Drill 4.3). The 11:00 catalogue arm is 90 minutes in, outside Keller's window. It stays in the registered sweep, but swapping it for 10:00 (30 minutes in) is **PROPOSED – owner to confirm**. From C onward, a bar may classify the day as a **trend-up day** when all three hold (Cat. §2.2):
   a. Since 09:45, at most one 5m close below RTH VWAP.
   b. VWAP slope over the last 30 minutes = (VWAP_t − VWAP_{t−6 bars}) / 6 > 0.15 × ATR5 per bar.
   c. Developing RTH POC now − developing POC at IB completion (10:30) ≥ 0.5 × ATR5.
   Once classified, the day stays classified unless **the day changes type** (Keller Ch 4.3): an accept-across-VWAP event (§5 Invalidation) declassifies the day for the rest of the session, so no new episode can start. Apart from that the proxy is not re-checked. Keller's rule settles the rev 1.1 sticky-classification question; the numeric accept-across rule stays **PROPOSED**.
2. **Touch episode:** after classification, the first 5m bar whose low ≤ VWAP + 0.25 σ starts touch episode #1 (touch band **PROPOSED**; checked: not specified in Keller B1 Ch 4.3).
   - `TouchMode = FirstOrSecond` (**primary**, Keller: "first/second VWAP touch"): episode 1 may trade. If it ends without a fill (failed, timed out or LVN-skipped), episode 2 may trade. There is still one trade per day.
   - `FirstOnly` and `SecondOnly` reproduce the catalogue's `TouchNumber` (1, 2).
   - An episode ends when the HL buy-stop fills, a 5m close < VWAP − 1 σ (failed), or `EpisodeMaxBars` = 6 bars pass with no fill (the count stays **PROPOSED**; checked: not specified in Keller B1 Ch 4.3).
   - A new episode needs a bar whose low is > VWAP + 0.25 σ in between.
   - **LVN skip** (`LvnSkip`, default on; Keller Ch 4.3): if, at the episode's first bar, VWAP lies inside an LVN node `[low, high]` of the developing RTH profile (`DevelopingExtra(1).lvns`), the episode is skipped (reason `lvn-touch`) and counts as a used touch.
3. **Trigger:** within the episode, a PRICEACTION layer-0 pivot low confirmed with `EPivotLabel.HL`. Buy-stop `VW01LE` = confirming bar high + 1 tick (Cat. §2.2 HL entry).
4. **Order life:** re-sent each bar until filled, the episode fails (close < VWAP − 1 σ), or 15:30 ET (**PROPOSED – owner to confirm**).
5. **Not on:** a declassified day (accepted across VWAP), before 10:30 / C, after 15:30, a roll-window day, `EventBlackout`, an early-close day after its entry cut-off, or once the day's trade is used.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Keller: "stop modestly beyond (through the value building on the far side)". VWAP − 1 σ is the proxy for the far-side value, so the stop is the farther of (VWAP − 1 σ at the trigger bar) and (HL − 1 tick), then floored. The 1 σ count stays **PROPOSED** (checked: not specified in Keller B1 Ch 4.3). Floored at the cost floor from the planned entry (ES 14 ticks, NQ 19). **Max:** none (rev 1.8: the old "widened risk > 1% equity → skip" is superseded; the #159 shared sizer measures qR on the widened stop and skips only when q = 0, §6). **Rev 1.8, cost floor:** `optionalCostFloor(1)` (#230): a symbol with no cost row logs one startup `Warning` and keeps the stop unchanged. The stop price is frozen at entry (it does not follow VWAP). | Cat. VW-01; Keller B1 Ch 4.3; Cat. §2.1 |
| **Targets** | `TargetMode = SessionHigh` (primary): T1 = the RTH session high at the moment of entry (frozen), limit `VW01LT1`. With q ≥ 2, ⌊q/2⌋ exit at T1 and the runner is trailed (EX-04 below). With q = 1, `SingleLotMode` (default ExitAtT1). If the fill is already at or above T1, T1 is skipped and the whole position trails, with the Info line `VW01 Info: T1-SKIPPED …` (Prog §7.2a, **Owner-approved 2026-11-11 09:52 ET**: *"Yes, trail the whole position, log an info message."*). `TargetMode = Trail` (sweep arm): no fixed target; the whole position is trailed. | Cat. VW-01 ("session high, then trail"; sweep {session high, trail}); Keller Ch 4.3 "target new extremes" supports the session high plus a runner going for new extremes. The half-and-trail split is **PROPOSED – owner to confirm** (checked: not specified in Keller B1 Ch 4.3, trailing not stated) |
| **Minimum reward** | None (the catalogue sets none); b = (T1 − entry) / R is journaled so the E(b) report (EX-08) can show it. | Cat. VW-01; EX-08 |
| **Break-even** | None specified. Do not add. | Cat. VW-01 |
| **Trailing (EX-04 on RTH VWAP)** | Activation: after T1 fills (SessionHigh mode), or once a closed bar's **close** ≥ entry + 1 R (Trail mode, **PROPOSED – owner to confirm**). This is shared `_GenericExit` `ETrailStart.AtTrigger` (`TrailStartUnit` `RMultiple`, `TrailStartValue` 1.0; GX spec §4.4: long close ≥ entry + d). **Rev 1.9:** earlier revisions said a closed bar's high; Ettienne asked on 2026-12-25 for the spec to follow the close-based GX rule, as PS-01 did on 2026-12-21, so shared `_GenericExit` stays unchanged. Rule: stop = max(stop, VWAP − 2 ticks), updated each closed bar (one-way, Prog §7.3); **plus** exit at market on the first 5m close < VWAP − 2 ticks. | Cat. EX-04 (A2-03 primary arm form, session-VWAP arm); GX spec §4.4 |
| **Time stop / max hold** | Intraday. FlatBy 15:55 ET; early close: close − 5 min. No overnight. | Cat. §2.1 |
| **Invalidation: day changes type** | `AcceptAcrossExit` (default on; Keller Ch 4.3: "accepts across VWAP and builds volume there… exit, don't average"): `AcceptAcrossCloses` = 2 consecutive 5m closes below VWAP, each with volume ≥ the median 5m RTH volume so far today → `VW01LX` market next bar, reason `INVALIDATION`, and the day is declassified. The numbers (2 closes, median volume) are **PROPOSED** (checked: not specified in Keller B1 Ch 4.3). Applies before T1; after the trail activates, the tighter VWAP-loss close (above) usually fires first. No averaging down, ever (Prog §7.7). | Keller B1 Ch 4.3; Cat. VW-01; EX-04 |
| **Adds** | `AddMode` (`EAddMode`, default **None**: Keller and the catalogue do not add; Keller's "exit, don't average" forbids adding to a loser). With `OnNewPullback`: a new VWAP touch episode after T1 prints a confirmed 5m HL (buy-stop above it) while the position is open and the last close is ≥ average entry + `AddMinR` × R (the current 1R, re-based on each add fill: Prog §7.7, PR #118 §3a, owner-approved 22:35 ET); `AddContracts` 1 per add, at most `MaxAdds` (2); the stop for the whole position is raised per `AddStopMode` (default `RaiseToAddLow` = that HL − 1 tick, one-way). Adds join the runner. An add that fails the open-risk check is skipped (`SKIP add-risk`). Chart only until M-PORT supports adds (Prog §7.7). **Rev 1.8:** M-PORT add legs are built (#227); adds need MM `AddPolicy = AllowWithinCap` (default `Refuse`). **Owner-approved 2026-11-10 22:06 ET** | Prog §7.7 |
| **Re-entry** | One trade per day in every `TouchMode`. `FirstOrSecond` moves to episode 2 only if episode 1 produced no fill. No re-entry after any fill. | Keller B1 Ch 4.3; Cat. VW-01 sweep |
| **News** | Entry blackout: no entry while `EventBlackout` (−2/+10 min, tier-1). **News exit:** `NewsExitMinutes` (int minutes; default 0 = off, **PROPOSED – owner to confirm** the default). When > 0, at the last bar close before release − N (rule `0 < MinutesTo(EEventTier.T1) < N + bar minutes`, Prog §7.6) the strategy flattens with `VW01LX`, reason `NEWS`, stops arming entries until release + 10 min, and the setup's attempt is used. When ≤ 0, an open trade holds through the release with its stop. | Owner 2026-11-10; Cat. §2.1; Prog §7.6 |
| **Holiday / roll** | As Prog §7.6. Classification still runs on a blackout or news-window bar, but no entry is armed. | Prog §7.6 |
| **Orders and fills** | Buy-stop entry; stop `VW01LS`; T1 limit `VW01LT1` (trade-through); market exits `VW01LX`. Magnifier 1m; stop-first on unresolved bars. | Prog §4, §7.1 |
| **MM interaction** | As PS-01 (pending stop: arm every bar). `PortfolioFamily = "VW"`. | Prog §7.5 |
| **Same-bar precedence** | MM force-close → stop → T1 → news exit → FlatBy → accept-across / VWAP-loss close → trail update. | Prog §7.4 |

### 5a. Short side, rule by rule (down trend day)
Source status: the catalogue says "short mirrors on a down trend day" but writes only the long numbers; the Keller B1 Ch 4.3 check (rev 1.3) was read for the long case. The numeric short rules below are **PROPOSED (mirror; source long-only)**, with the same numbers as the long. The owner-approved items (touch sweep `FirstOrSecond`, accept-across declassification, adds default `None` and the add mechanics) keep their meaning and are applied to the short by mirroring only. Conventions: Prog §7.9. `side = −1` in every log line.
**Short side unconfirmed** (**Owner-approved 2026-11-11 09:52 ET**, answer 3: *"Accept them for now and we can clarify them using testing - note that in the signals that testing needs to confirm the short side trades."*): these own-mirror short rules are accepted for now. The implemented signal must say so in its header and short branch, and testing must confirm the short trades (Prog §7.9 item 11; §10 and §12 below).

| Item | Short rule |
|---|---|
| Classification (from C) | **Trend-down day** when all three hold: (a) since 09:45, at most one 5m close **above** RTH VWAP; (b) VWAP slope over the last 30 min **< −0.15 × ATR5** per bar; (c) developing RTH POC now − developing POC at IB completion **≤ −0.5 × ATR5**. A day can be classified up or down, never both: the first classification wins for the session. An accept-across event declassifies it. |
| Touch episode | First 5m bar whose **high ≥ VWAP − 0.25 σ** starts an episode. Ends on the sell-stop fill, a 5m close **> VWAP + 1 σ** (failed) or `EpisodeMaxBars`. A new episode needs a bar whose **high < VWAP − 0.25 σ** in between. `TouchMode` and the LVN skip (VWAP inside a developing LVN) are side-blind. ("VWAP touch from below" = the rally up to VWAP.) |
| Trigger and entry | A layer-0 pivot **high** confirmed with **`EPivotLabel.LH`**; **sell-stop** `VW01SE` = confirming bar **low − 1 tick**. Order life as the long (to 15:30 ET or a failed episode). |
| Initial stop | The **farther** (higher) of **VWAP + 1 σ** at the trigger bar and **LH + 1 tick**, widened **upward** to entry + cost floor; the shared sizer resizes on the widened stop (rev 1.8). Frozen at entry. `VW01SS`. |
| Targets | `SessionHigh` mode, short: T1 = the **RTH session low** at the moment of entry (frozen), buy-to-cover limit `VW01ST1`; ⌊q/2⌋ there, runner trailed. If entry ≤ that low at the fill, T1 is skipped and the whole position trails, with the Info line `VW01 Info: T1-SKIPPED …` (Prog §7.2a, **Owner-approved 2026-11-11 09:52 ET**: *"Yes, trail the whole position, log an info message."*). `Trail` mode as the long. The enum member keeps its name `SessionHigh` (= "the session extreme in the trade direction"). |
| Break-even | None (as the long). |
| Trailing (EX-04) | Activation after T1, or once a closed bar's **close ≤ entry − 1 R** (Trail mode, PROPOSED). Shared `_GenericExit` `ETrailStart.AtTrigger` (GX spec §4.4: short close ≤ entry − d). **Rev 1.9:** earlier revisions said the bar's low; Ettienne asked on 2026-12-25 for the close-based GX rule, so shared `_GenericExit` stays unchanged. Stop = **min(stop, VWAP + 2 ticks)** each closed bar, capped one tick above the last close; plus market exit on the first 5m close **> VWAP + 2 ticks**. |
| Invalidation (day changes type) | `AcceptAcrossCloses` = 2 consecutive 5m closes **above** VWAP, each with volume ≥ the median 5m RTH volume so far → `VW01SX`, `INVALIDATION`, day declassified. No averaging up, ever. |
| Adds (`OnNewPullback`) | A new touch episode after T1 prints a confirmed 5m **LH** (sell-stop below it) while the last close is **≤ average entry − `AddMinR` × R**; the whole-position stop is **lowered** to that **LH + 1 tick** (`RaiseToAddLow` meaning for shorts, Prog §7.7), never raised; R re-base with `side = −1`; order names `VW01SA1`, `VW01SA2`. Same `MaxAdds`, `AddContracts`, risk check and chart-only rule. |
| Time / session / news / holiday / roll | Side-blind; exits `VW01SX`. |
| MFE / MAE / risk %, reports | Prog §7.9 items 2 and 8. Report up-day and down-day trades separately. |
| Short-specific notes | Down trend days in ES/NQ are rarer and more volatile than up trend days, so the classifier fires less often and σ is wider on shorts; the counts per side are reported, never pooled to hide a weak side. |

## 6. Sizing, risk and M-PORT
**Rev 1.8: rewritten to the code on `main` and to the shared rules after #226 / #227.** Sizing is the #159 shared three-cap sizer (Prog §7.8.1), on the chart and in Portfolio Trader alike. The earlier text (`Contracts` = 2 fixed, "future %-risk sizing") is superseded (Prog §7.8.3).
- **Inputs (code names):** `SizingMode` (`ESizingMode { ThreeCap, FixedContracts }`, default `ThreeCap`), `AllocationPct` (0 = class default: 0.5 futures, 0.3 stocks / ETFs), `RiskPct` (default 0.01, range (0, 1]; PS-02 names the same sizer input `RiskFractionPct`), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics mode only), `AdvDataStream` (0 = not set). Passed with `sizerNeeds(SizerInputs.Of(...))` as the first statement of `StartCalc`.
- **Size:** `q = proposeSize(side, entry, stop)` = min(qA, qR, qV) on the cost-floor-widened stop. `AdvDataStream` names the separate daily series for ADV20; 0, a missing series, a series that is not 1-day, or Data1 stops `ThreeCap` at StartCalc with a `SIZE Error`. All caps use floor.
- **Zero:** q < 1 skips the entry (the sizer's rate-limited `size 0 (<cap>)` line) and ends the day (`m_done = true`). There is no separate 1%-equity skip (Prog §7.8.1 item 5, D-10 decision D13).
- **Mechanics mode:** `SizingMode = FixedContracts` trades `FixedContracts` with no caps.
- **Arming / M-PORT:** **rev 1.9:** the PR #237 rebuild calls `proposeSize(m_side, m_trigger, m_structuralStop, m_widened)` on **every closed Data1 bar** while the entry stop is pending, and `proposeSize` arms M-PORT through `portfolioArm` on each of those bars; the resting entry stop is re-sent on every closed Data1 bar. VW-01 overrides `PortfolioFamily` = `"VW"`. `_PortfolioRiskManager` has four inputs (`TotalRiskCapPct` 0.1, `TieBreakSeed` 1, `AddPolicy` default `Refuse`, `ClusterCapPct` 0 = profile; #227); its default sizing is `MinOfProposed` = min(armed q, book size, book allocation) since #226 (Ettienne 2026-12-17). **Rev 1.9:** the PR #237 rebuild codes `AddMode = OnNewPullback` adds (default `None`), armed with `portfolioArmAdd`; they need the MM `AddPolicy = AllowWithinCap` (default `Refuse`; #227, Prog §7.7); the §5 "Chart only until M-PORT supports adds" text is superseded.

## 7. Session, news, holiday and roll handling
RTH 09:30–16:00 ET VWAP; Prog §7.6.

## 8. Native inputs (header §17)
### 8.0 Inputs in the code on `main` (rev 1.9)
**Rev 1.9:** after PR #237 (`35039dc`, merged 2026-12-21), `sandbox/_VW_01_TrendDayFirst.Strategy.CS` on `main` has 44 `[Input]`s (plus the inherited base `TraceLevel`), each documented in header §17. The rev 1.8 table of the catalogue port's 9 inputs (`Gate`, `ExitMode` and the sizer / `NoEntryMinutesBeforeFlat` inputs) is superseded.

The rebuilt inputs, in declaration order: `Side` (enum `ESide { Both, LongOnly, ShortOnly }`), `ClassifyHHMM`, `TouchMode` (enum `ETouchMode`), `LvnSkip`, `AcceptAcrossExit`, `AcceptAcrossClosesLong/Short`, `VwapAnchor` (enum `EVwapAnchor { RthLocal, ChartSession }`), `TargetMode` (enum `ETargetMode { SessionHigh, Trail }`), `TouchBandSigmaLong/Short`, `StopSigmaLong/Short`, `SlopeAtrPerBarLong/Short`, `PocMigrationAtrLong/Short`, `MaxClosesThroughVwapLong/Short`, `EpisodeMaxBarsLong/Short`, `TrailOffsetTicksLong/Short`, `AddMode` (enum `EAddMode`), `MaxAdds`, `AddContracts`, `AddMinRLong/Short`, `AddStopMode`, `SingleLotMode`, `EntryEndHHMM`, `FlatHHMM`, `NewsExitMinutes`, `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream`, `ControlArm`, `AcceptancePolicy`, `MaxSingleTradeNetProfitPct`, `OutlierRemovalPct`, `NoEntryMinutesBeforeFlat`.

These are the §8 rule inputs and §8.2 Long/Short pairs below, which the port had only as hard-coded values. The tables below remain the spec's input definitions; percent inputs are fractions from 0 to 1.

### 8.1 Target inputs (spec rev 1.7)
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide` | Both | — | enum | Fixed | Direction filter |
| `ClassifyHHMM` | int | 1030 | ET clock | {1030, 1100} | Tuned | Earliest classification time |
| `TouchMode` | enum `ETouchMode { FirstOrSecond, FirstOnly, SecondOnly }` | FirstOrSecond | — | enum | Tuned (sweep {FirstOrSecond, FirstOnly}) | Which VWAP touch may be traded (Keller Ch 4.3) |
| `LvnSkip` | bool | true | — | on/off | Fixed (Keller Ch 4.3) | Skip touches where VWAP sits in a developing LVN |
| `AcceptAcrossExit` | bool | true | — | on/off | Fixed (Keller Ch 4.3) | Exit and declassify when price accepts across VWAP |
| `AcceptAcrossCloses` | int | 2 | 5m closes | 1–4 | Fixed (**PROPOSED**) | Closes across VWAP with ≥ median volume |
| `VwapAnchor` | enum `EVwapAnchor { RthLocal, ChartSession }` | RthLocal | — | enum | Fixed (**PROPOSED**) | RTH accumulator (§2) or the F-VWAP `Session` slot (with an RTH session template) |
| `TargetMode` | enum `ETargetMode { SessionHigh, Trail }` | SessionHigh | — | enum | Tuned | Target arm |
| `TouchBandSigma` | double | 0.25 | σ | fixed | Fixed | Touch zone above VWAP |
| `StopSigma` | double | 1.0 | σ | fixed | Fixed | VWAP − kσ structural stop |
| `SlopeAtrPerBar` | double | 0.15 | × ATR5 per 5m bar | fixed | Fixed (Cat. §2.2) | Trend-day slope threshold |
| `PocMigrationAtr` | double | 0.5 | × ATR5 | fixed | Fixed (Cat. §2.2) | Trend-day POC migration |
| `MaxClosesThroughVwap` | int | 1 | closes | fixed | Fixed (Cat. §2.2) | One-sidedness since 09:45 |
| `EpisodeMaxBars` | int | 6 | 5m bars | 3–12 | Fixed (**PROPOSED**) | Touch episode length |
| `TrailOffsetTicks` | int | 2 | ticks | fixed | Fixed (EX-04) | VWAP trail offset |
| `AddMode` | enum `EAddMode { None, OnNewPullback }` | None | — | enum | Fixed per registration | Allow adds (Prog §7.7) |
| `MaxAdds` / `AddContracts` / `AddMinR` | int / int / double | 2 / 1 / 1.0 | adds / contracts / R | 0–4 / 1–5 / 0.5–3 | Fixed (**PROPOSED**) | Add limits and the in-profit gate |
| `AddStopMode` | enum `EAddStopMode { RaiseToAddLow, KeepCurrent }` | RaiseToAddLow | — | enum | Fixed | Stop handling on an add fill |
| `SingleLotMode`, `EntryEndHHMM` 1530, `FlatHHMM` 1555, `NewsExitMinutes` 0, `RiskFractionPct`, `ControlArm`, `AcceptancePolicy`, `MaxSingleTradeNetProfitPct`, `OutlierRemovalPct` | as PS-02 §8 | | | | | |

Registered sweep = 2 × 2 × 2 = 8 (Cat. VW-01, touch axis now {FirstOrSecond, FirstOnly}, **Owner-approved 2026-11-10 20:31 ET** (Ettienne: *"These changes are fine"*); `SecondOnly` stays selectable but is not swept). Primary: 10:30, FirstOrSecond, SessionHigh.

### 8.1 Variants (true variations, all selectable via Inputs; default = primary)

A variant is an alternative rule, not a different value of a swept number (Prog §3 rules 8–9). Every variant below is a native `[Input]`. A true on/off switch is a `bool`. Every multi-value choice is a **typed C# enum** declared below, with named members only: no integer codes, no strings. The default is always the primary rule, and it is set in the constructor, never by member order. Enum `[Input]`s are already used by compiled repo studies (`_CustomSignal.TraceLevel` and others, Prog §3 rule 9). Whether the chart and Portfolio Trader optimizers can sweep an enum input is **not yet verified**; Coder checks it on the MiniPC (Prog §9). Inputs marked *sweep axis* are also part of the registered sweep. Controls (`ControlArm`) and the offline evaluator setting (`AcceptancePolicy`) are not trading variants and are not listed.

| Variant | Input | Type | Values | Default (primary) | What it changes | Source |
|---|---|---|---|---|---|---|
| Touch selection | `TouchMode` | enum `ETouchMode` | `FirstOrSecond`, `FirstOnly`, `SecondOnly` | `FirstOrSecond` | *Sweep axis* {0, 1}, owner-approved 20:31 ET. Which VWAP touch episode may trade; one trade per day in all modes | Keller B1 Ch 4.3; Cat. VW-01 |
| Target structure | `TargetMode` | enum `ETargetMode` | `SessionHigh`, `Trail` | `SessionHigh` | *Sweep axis.* Trail = no fixed target, EX-04 trail activates at +1 R | Cat. VW-01; Keller Ch 4.3 |
| LVN touch skip | `LvnSkip` | bool | true / false | true | false = trade touches even when VWAP sits in a developing LVN | Keller B1 Ch 4.3 |
| Day-changes-type exit | `AcceptAcrossExit` (closes `AcceptAcrossCloses`) | bool | true / false | true | false = no accept-across exit and classification never lapses (rev 1.1 sticky rule) | Keller B1 Ch 4.3 |
| VWAP anchor | `VwapAnchor` | enum `EVwapAnchor` | `RthLocal`, `ChartSession` | `RthLocal` (**PROPOSED**) | Which VWAP/σ series the rules use | §2; Keller Ch 4.3 (not specified) |
| Adds | `AddMode` (with `MaxAdds`, `AddContracts`, `AddMinR`, `AddStopMode`) | enum `EAddMode`; int; int; double; enum `EAddStopMode` | `None`, `OnNewPullback`; 0–4; ≥ 1; R; `RaiseToAddLow`, `KeepCurrent` | `None` / 2 / 1 / 1.0 / `RaiseToAddLow` | Adds to a winner on the spec's own trigger; raises the whole-position stop | Prog §7.7; owner 22:06 ET |
| Single-contract handling | `SingleLotMode` | enum `ESingleLotMode` | `ExitAtT1`, `RunnerOnly` | `ExitAtT1` | When q = 1: exit at T1, or hold the single contract as a runner | Owner 2026-11-10; Prog §7.2 |

**Enum declarations** (nested `public enum` types in the strategy class; the input property uses the enum type, e.g. `[Input] public EStopMode StopMode { get; set; }`):

```csharp
// Shared enums (Prog §3 rule 9), declared identically in every batch-1 file:
// ESide, ESingleLotMode, EControlArm, EAcceptancePolicy
public enum EAddMode { None, OnNewPullback }              // default None (source does not add)
public enum EAddStopMode { RaiseToAddLow, KeepCurrent }     // default RaiseToAddLow
public enum ETouchMode { FirstOrSecond, FirstOnly, SecondOnly } // default FirstOrSecond
public enum ETargetMode { SessionHigh, Trail }       // default SessionHigh
public enum EVwapAnchor { RthLocal, ChartSession }    // default RthLocal
```

**Future variants (not built in batch 1, no input yet):** Dale VP Setup #2 cluster pullback (limit at the heaviest cluster level, stop in the LVN beyond) is catalogue **PS-12 / DV-04** (Example 34), a separate strategy, not a VW-01 input. The volume-shuffled VWAP and distance-matched SMA are controls (`ControlArm`), not variants.

### 8.2 Long / Short input pairs (**Owner-approved 2026-11-11 09:52 ET**, answer 4: *"Get their own values."*; Prog §7.9 item 12)
Each input below is replaced by a Long/Short pair. Wherever §4, §5, §5a, §8 or §8.1 name the single input, longs read the `…Long` member and shorts the `…Short` member. Short defaults equal the long defaults at first (**PROPOSED**), so the first run is symmetric; sweeps run per side (Prog §7.9 item 12, optimizer note). Inputs not listed stay single (side-blind).
| Single input (replaced) | Pair | Type | Default long / short | Range |
|---|---|---|---|---|
| `TouchBandSigma` | `TouchBandSigmaLong` / `TouchBandSigmaShort` | double | 0.25 / 0.25 | as the single input it replaces |
| `StopSigma` | `StopSigmaLong` / `StopSigmaShort` | double | 1.0 / 1.0 | as the single input it replaces |
| `SlopeAtrPerBar` | `SlopeAtrPerBarLong` / `SlopeAtrPerBarShort` | double | 0.15 / 0.15 | as the single input it replaces |
| `PocMigrationAtr` | `PocMigrationAtrLong` / `PocMigrationAtrShort` | double | 0.5 / 0.5 | as the single input it replaces |
| `MaxClosesThroughVwap` | `MaxClosesThroughVwapLong` / `MaxClosesThroughVwapShort` | int | 1 / 1 | as the single input it replaces |
| `EpisodeMaxBars` | `EpisodeMaxBarsLong` / `EpisodeMaxBarsShort` | int | 6 / 6 | as the single input it replaces |
| `AcceptAcrossCloses` | `AcceptAcrossClosesLong` / `AcceptAcrossClosesShort` | int | 2 / 2 | as the single input it replaces |
| `TrailOffsetTicks` | `TrailOffsetTicksLong` / `TrailOffsetTicksShort` | int | 2 / 2 | as the single input it replaces |
| `AddMinR` | `AddMinRLong` / `AddMinRShort` | double | 1.0 / 1.0 | as the single input it replaces |

## 9. Logging
Prefix `VW-01`. `VW-01 CLASSIFY <date> side() t() closesThrough() slope() pocMig() atr5()` once per day when it classifies (and `VW-01 NOCLASS <date>` at 15:30 for unclassified days, so trend-day frequency is measurable). Episode lines `VW-01 TOUCH n() t() vwap() sigma()`. Exit lines carry R, MFE and MAE (Prog §8). Extra fields: `stopPctDailyAtr` (Dale band; = R / M-DAILY `Atr20d`, `NeedsDaily = true`), `declassified` and `accept-across` lines. Skip reasons: `lvn-touch`, `declassified`, `no-trend-day`, `episode-failed`, `episode-timeout`, `event-blackout`, `roll-window`, `risk-budget`, `after-cutoff`. `logSignal("VW01", …)` on every armed HL, with ctx carrying the P2-VWAP and SMA control values at the same bar.


**Rev 1.9, code on `main`:** the PR #237 rebuild logs with prefix `VW-01`: `CFG` (`VW-01 CFG v(spec03-rev1.8)`), `CLASSIFY`, `NOCLASS`, `TOUCH`, `DECLASSIFY`, `SKIP <reason>`, `T1`, `TRAIL`, `ADD`, `NEWS-EXIT` and `EXIT` (with R, MFE, MAE, b and `stopPctDailyAtr`), plus `VW01 Info: T1-SKIPPED` and `logSignal("VW01", …)` with the P2-VWAP and SMA control values. On a symbol with no cost row it logs one startup `Warning` and keeps running.
## 10. Test plan
- Windows and costs: Prog §4–5; validation ends 31 Dec 2024 (fixed cut 2025-01-01, Prog §5.1, owner-approved).
- **Controls (Cat. VW-01, mandatory):** (a) **volume-shuffled VWAP**: the same rules run on a VWAP whose bar volumes are permuted within the session so far (seeded, deterministic; like M-AVWAP's P2 twin); (b) **distance-matched SMA**: an SMA whose length is chosen so its average distance from price over the development period equals VWAP's. The length is frozen before any performance read. (c) K-RT on classified trend days only. Run controls as separate `ControlArm` runs or as logged shadow events. **Kill:** real VWAP ≤ either fake VWAP.
- **Gates:** G0-a, G0-b (the VW-08 VWAP canary suite must be ≈ 0 or negative before VW-01 is read). Not a prior-session level, so G0-d does not apply.
- Report trend-day frequency per year (the catalogue estimates 2–5 trades per month per instrument; this is a catalogue estimate, not data).
- **Short-side confirmation (Prog §7.9 item 11, owner-approved 09:52 ET):** the smoke run must produce short fills; review the first 20 short trades (or all if fewer) bar by bar against §5a (setup, trigger, order type and price, stop, T1, trail, exit reason); record `short-confirmed(<date>, n=<k>)` in the run sheet before any development read.

## 11. Acceptance criteria
Prog §6 + the VW-01 kill. `catalogue-default`.

## 12. Implementation checklist
**Rev 1.9 status:** PR #237 (`35039dc`, merged 2026-12-21) completed the full-spec rebuild (decision 3 of 2026-11-22), with `tests/Vw01Tests/` 110/110 and the native MultiCharts .NET64 smoke runs on EttienneMiniPC (see "Current code on `main`"). The boxes below are ticked for the rebuilt code; the §10 test plan, controls and acceptance gates, and the 20-trade short review, are still to be run.

- [x] RTH VWAP/σ accumulator (and P2/SMA shadows) with an off-MC unit test against a hand-computed session.
- [x] Classifier state machine (holds unless declassified by accept-across), episode machine with `TouchMode` and the LVN skip (`DevelopingExtra(1).lvns`), HL trigger.
- [x] Stop = farther of VWAP − 1σ and HL − 1 tick, floored; T1 at the frozen session high; EX-04 trail.
- [x] Early-close/event/roll handling; one trade per day.
- [x] Off-MC tests: classifier edge cases (exactly one close through), episode reset, trail monotonicity.
- [x] `NewsExitMinutes` input and rule (Prog §7.6; PS-02 §12), with off-MC tests for the window edge (`MinutesTo` = N + B is not reached, N + B − ε is).
- [x] Native compile + smoke as PS-02.
- [x] Header and short-branch comment `// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)` until the 20-trade short review is recorded.
- [x] Long/Short input pairs per §8.2 (short defaults = long defaults); `T1-SKIPPED` rule and Info line (Prog §7.2a) where the spec has a T1.

## 13. Header mapping
Trigger: after 10:30 ET on a day classified as a trend day (one-sided VWAP, VWAP slope > 0.15 ATR5/bar, POC migrated ≥ 0.5 ATR5), the first (or, if that one does not fill, the second) pullback to VWAP + 0.25 σ, not inside a developing LVN, that prints a confirmed 5m HL → buy-stop above it. Management: stop at the farther of VWAP − 1 σ and HL − 1 tick (floored); half off at the session high; runner trailed at VWAP − 2 ticks. Exit: stop, T1, 2 high-volume 5m closes below VWAP (the day changed type), a 5m close below VWAP − 2 ticks after T1, or flat 15:55 ET.

## 14. Open questions for Ettienne
1. RTH VWAP via a local accumulator (proposed) or an RTH session template? (Keller: not specified.)
2. Classification sweep {10:30, 11:00}: 11:00 is outside Keller's 30–60 minute window. Swap to {10:00, 10:30}?
3. Touch episode limit of 6 bars; order valid until 15:30; touch band 0.25 σ; stop at 1 σ; accept-across rule (2 closes, ≥ median volume). (Touch sweep {FirstOrSecond, FirstOnly}: owner-approved 2026-11-10 20:31 ET.)
4. "Session high, then trail" read as half at the session high, runner trailed on VWAP; Trail arm activates at +1 R.
5. Prog §10 batch-wide items.
6. ~~**Short side (rev 1.6, §5a):** accept the PROPOSED down-trend-day mirror with identical numbers (one close above VWAP, slope < −0.15 ATR5, POC shift ≤ −0.5 ATR5, touch band, 1 σ stop, 2-close accept-across)? Keller Ch 4.3 should be checked for an explicit down-trend wording.~~ **Owner-approved 2026-11-11 09:52 ET**: accepted for now; testing must confirm the short trades (§5a note, §10).
7. ~~If T1 (session low) is already at or above a short's entry (or the session high at or below a long's entry), skip T1 and trail the whole position? PROPOSED: yes.~~ **Owner-approved 2026-11-11 09:52 ET**: skip T1, trail the whole position, Info line (Prog §7.2a).
8. ~~**Rev 1.8, full-spec rebuild still pending:** the code on `main` is the catalogue port. Should Coder rebuild VW-01 to this spec (decision 3 of 2026-11-22, `specs/batch1-full-spec-plan.md`), as PS-02 was rebuilt, or keep the port for now?~~ **Rev 1.9: resolved by PR #237** (`35039dc`, merged 2026-12-21), which rebuilt VW-01 to this spec (long and short, RTH VWAP, POC-migration leg, touch episodes with `TouchMode` and LVN skip, confirmed PRICEACTION HL/LH, half-and-runner with the VWAP trail, accept-across exit, adds, rule inputs and Long/Short pairs, news handling).
9. ~~Cost floor on a symbol with no cost row~~ **Resolved (Ettienne, 2026-12-20):** all signals log one startup `Warning` and keep running with stops unchanged; VW-01 uses `optionalCostFloor(1)` since #230.
10. ~~**Trailing-start trigger price (rev 1.9):** in `TargetMode = Trail`, §5 / §5a said the closed bar's high / low, while shared `_GenericExit` `ETrailStart.AtTrigger` uses the closed bar's close.~~ **Aligned (Ettienne, 2026-12-25):** VW-01 follows the close-based GX rule (long: close ≥ entry + 1 R; short: close ≤ entry − 1 R); `_GenericExit` stays unchanged.

## 15. Sources
Cat. VW-01, §0 items 2 (Telonics, RipBacktest), §2.2, EX-04, EX-08, VW-08; Keller, *Volume Profile & Order Flow: The Complete Institutional Reference* (Book 1) Ch 4.3 VWAP Setup 1 and Drill 4.3 (Kindle Loc ~1307–1358; also `kindle-notes/keller-b1-parts3-4.md`); Dale, *Volume Profile: The Insider's Guide to Trading*, Setup #2 Trend pp. 81–89 and pp. 98/100; Cat. PS-12 / DV-04 and engines manual §3.38 (Example 34); engines manual §5.1, §5.10, §4.7 (σ definition and P2 twin), §4.8; Strategy-planning Page (build order item 3).
