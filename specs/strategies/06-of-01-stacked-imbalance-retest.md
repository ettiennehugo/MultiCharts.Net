# OF-01 · Stacked-imbalance origin: first retest continuation — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Percent input defaults and ranges in §5, §8 and §8.2 are fractions, as in PS-02 §8.

**Rev 1.7 (draft), Monday 21 Dec 2026 (CT)** — aligned with `origin/main` @ `47e07d0` (after #226, #227, #229 and #230) so Coder can review the spec against the code, in the style of PS-02 spec 01 rev 1.10 / 1.11. `sandbox/_OF_01_StackedImbalanceRetest.Strategy.CS` on `main` is still the engines-manual **Example 38 port** (ported 2026-11-15, with later shared fixes), **not** the full-spec rebuild that Ettienne confirmed on 2026-11-22 (`specs/batch1-full-spec-plan.md`, decision 3; only PS-02 has been rebuilt, #172). This revision keeps the approved target rules (§§1–13) and records what the code does today in the new **Current code** section after §2, in the §6 sizing rewrite, the §8 code-input table and the §14 code-gap items. Changes: §2 data layout and the Trade Volume requirement for bid/ask footprints; cost floor `optionalCostFloor(1)` (#230); the stop-band percentages written as fractions (`StopMinAtrPct` 0.10, `StopMaxAtrPct` 0.20, PR #200) in §5, §8 and §8.2; §6 rewritten for the #159 shared three-cap sizer, `AdvDataStream` and the M-PORT `MinOfProposed` default (#226); §8 code inputs (8 `[Input]`s); §9 logging as coded; §12 checklist status; §14 new items on the code gaps and the resolved no-cost-row rule (Ettienne 2026-12-20). Docs only.

**Rev 1.6 (draft), 11 Nov 2026 (EST)** — owner short-side answers applied (Ettienne 2026-11-11 09:52 ET: *"1. Yes, flag it and don't trade it.  2. Yes, and big-winner rule applies to it.  3. Accept them for now and we can clarify them using testing - note that in the signals that testing needs to confirm the short side trades. 4. Get their own values.  5. Yes, trail the whole position, log an info message.  6. Make it an input setting using an enum  7. Yes keep it the same - we might have to change it later on for the short side so make a note of that."*): own-mirror short accepted pending test confirmation (§5a note, §10, §12); Long/Short input pairs (§8.2); T1-SKIPPED rule (Prog §7.2a).

**Rev 1.5 (draft), 11 Nov 2026 (EST)** — short side (selling stacks) written out rule by rule in new §5a; explicit `Side` input added (default `Both`, as the other batch-1 specs) (Ettienne 2026-11-11 09:36 ET: *"Please review the strategies thoroughly and make sure that where shorts are involved, we have clarity around handling the short scenario's."*); conventions in Prog §7.9. No owner-approved rule changed in meaning.

**Rev 1.4 (draft), 10 Nov 2026 (EST)** — §8.1 Variants added: every true variation is selectable via Inputs, default = primary (owner, 20:31 ET). Multi-value inputs are typed C# enums, not ints or strings (owner, 20:34 ET; Prog §3 rules 8–9).

**Rev 1.3 (draft), 10 Nov 2026 (EST).** Rev 1.3 replaces the unsourced variant B (HigherLow) with **variant K (Keller 6.3)**, from Keller B1 Ch 6.3 (Kindle Loc ~1896; quotes read from page images, may differ slightly). It adds the zone-age and escaped-balance options and logs R/MFE/MAE. Rev 1.2 refines the rules from Trader Dale, *ORDER FLOW: Trading Setups (The Insider's Guide To Trading)*, as read by Ettienne in the Kindle reader. Page numbers are the reader's labels, ±2. The holdout is owner-approved (18 months, OF-01 only). Where the book differs from rev 1.1, the book is followed by default ("per Dale p.X"), and the rev 1.1 rule survives only as a named variant where useful. Rev 1.1: 2 contracts, news exit, costs. Batch 1, build order #6. **Data-gated** on bid/ask tick availability only (§10).

Shared rules: [00-programme-overview.md](00-programme-overview.md) (*Prog §x*). Catalogue: § OF-01. Reference code: manual Example 38 (`_Ex38StackedImbalanceRetest`; limit arm, 1 R target, placeholders). Owner shell: `_StackedImblContLELX.Strategy.CS` (header text only, empty methods). Target file: `sandbox/_OF_01_StackedImbalanceRetest.Strategy.CS`, class `_OF_01_StackedImbalanceRetest`. Stage: sandbox. Acceptance policy: `catalogue-default`.

## 1. Purpose and edge (with sources)
- **Mechanism.** Three or more consecutive diagonal imbalances on one side mean aggressive traders lifted the offer (or hit the bid) through several prices. If they are still positioned, the first return to that zone is defended (Cat. OF-01; Dale p.76).
- **Trader Dale, *Order Flow: Trading Setups*, Setup #4 Stacked Imbalances (pp.74–76, plus the stop, take-profit and trailing chapters):**
  - **Imbalance (pp.74–76):** buying = Ask ≥ 300% of the Bid one price below (diagonal); selling = Bid ≥ 300% of the Ask one price above.
  - **Stack (pp.74–76):** ≥ 3 consecutive imbalances ("Imbalance cluster size 3"). "Minimal Imbalance Volume" = 0, so there is **no volume floor**.
  - **Zone:** the whole highlighted stacked cluster. The box is drawn "until tested".
  - **Move away:** "at least one or two whole footprints (candles) above or below it", on a **30-minute** footprint chart.
  - **Entry:** directly when price returns to the zone (no extra trigger).
  - **First test only:** "Trade only the first hit (first test)… don't attempt to trade one trading level more than once."
  - **Context:** best "within a trend or before a trend begins"; a strong one-way move is enough.
  - **Trades Filter** (e.g. 25+ contracts on 6E): a visual noise filter, not a setup requirement.
  - **Stops (p.136):** beyond the far edge of the zone (below support / above resistance), or behind the heavy-volume area. Band 10–20% of daily ATR: *"If your SL method points you to a SL that would be outside of this range (either too tight or too wide), then it is best to either skip the trade or use a fixed SL somewhere within the 10–20% range."*
  - **Targets (pp.124–128):** take profit a little before the next heavy-volume area: *"It is safer to take your profit a bit sooner — just a little bit before the heavy volume area."* If that area is too close for an acceptable risk/reward, skip the trade. Unfinished business can stretch the target slightly (p.83).
  - **Trailing (pp.129–131):** trail only while aggressive participants are on your side. For a long, each new buying imbalance in the trade's direction lets the stop move up (5-minute footprints). Stop trailing or exit on warning signs: opposite-side imbalances, absorption or limit orders against the trade, a price/delta divergence, especially near strong S/R or heavy volume.
  - Dale gives no win rates or statistics.
- **Keller B1 Ch 6.3, Stacked-Imbalance Continuation (Kindle Loc ~1896), checked 2026-11-10:**
  - Qualified stack: "≥3 consecutive same-side diagonal imbalances with real volume and real travel".
  - Entry: on the pullback to the origin, enter only on "renewed same-side aggression" (a fresh imbalance, or delta reasserting). Stop beyond the origin's far side.
  - Targets: the stack's extreme, then the next structure (nPOC, poor extreme, HVN edge).
  - Filters:
    - the stack escaped a balance edge or an LVN corridor, not formed mid-value;
    - a corrective pullback with fading opposing delta is good; an opposing qualified stack driving the pullback means stand down;
    - first retest only;
    - full size only on a confirmed trend day, at most a scalp in balance;
    - freshness decays (a stack from 3 hours ago is stale).
  - Chained origins become trailing-stop rungs.
  - Checked, not specified in Keller B1 Ch 6.3: numbers for "real volume" and "real travel", the aggression test, stop buffer, and the age cut-off beyond the 3-hour example.
  - Dale stays the **primary**. Keller's rules form **variant K** (§4 step 7). Keller's escaped-balance and freshness filters are also available as options on the primary.
- **Owner shell `_StackedImblContLELX`:** stop entry after a bullish close that holds the zone low, or a mid-zone limit on the 2nd/3rd test; RR 1.5–3. These are different rules (Dale trades the first test only) and remain a possible later registration (open question 6).
- **Evidence:** grade **E/D**, untested, book only. No statistics are claimed.

## 2. Instruments, timeframes and engine support
- @ES first, then @NQ. CL/GC later (Cat.).
- **Zone timeframe `ZoneTfMinutes` = 30** (per Dale's 30-minute footprints). **Management timeframe = 5 minutes** (per Dale p.129–131: trailing on 5m footprints).
- **Engine fact (checked on `main` @ 47ffda2):** footprints exist only for the **Data1** bars (`_VolumeProfileFuturesBase.Footprint(barsAgo)` / `StackedImbalances(barsAgo, …)` index Data1). There is no multi-bar aggregation and no Data2 footprint.
- **Chart layout (PROPOSED – owner to confirm):** Data1 = **@ES 5-minute** (dxFeed continuous unadjusted, `OrderFlowEnabled = true`, `FlowCfg.McBidAsk = _OrderFlow.EMcBidAsk.Prefer`) for orders, trailing and warnings. The 30m zone footprint is built by a strategy-local aggregator that sums the bid/ask ladder rows of the six Data1 5m footprints in each 30m bucket (Globex-aligned :00/:30). The stack test then runs on that aggregate.
  - **VERIFY / open implementation item (carried from rev 1.1):** can a `_OrderFlow.FootprintBar` (or an equivalent row list) be constructed from summed rows, so the public static `_OrderFlow.Stacked(fp, ratio, minVol, minStack, excludeExtremes)` can be reused? If not, Coder adds a small sandbox helper that applies the same diagonal rule (base-class-spec §VPF-5 definition) to the summed rows.
  - Test it against the T6 vector and against a native 30m chart's `StackedImbalances` on the same day.
- **Fallbacks, labelled deviations:**
  - (a) Data1 = 30m chart with native 30m footprints for zones. The 5m trailing then uses 30m footprints (deviation from Dale p.129–131).
  - (b) `ZoneTfMinutes = 5`: zones from native 5m footprints (the rev 1.1 behaviour).
- Bar Magnifier: tick detail inside the verified tick window.

## Current code on `main` (rev 1.7, checked on `origin/main` @ `47e07d0`)
The file on `main` is `sandbox/_OF_01_StackedImbalanceRetest.Strategy.CS` (class `_OF_01_StackedImbalanceRetest`, base `_VolumeProfileFuturesBase`), the engines-manual Example 38 port of 2026-11-15 with later shared fixes (zone life until first retest or roll, ETH tracking with RTH-only entries, sell-stack close filter, rolls `Table`, shared sizer #159 / T-SR2, `NoEntryMinutesBeforeFlat`, cost floor #216, #230). It is **not** the full-spec version of this spec: the 2026-11-22 decision 3 (Confirmed by Ettienne, `specs/batch1-full-spec-plan.md`) asks for the full-spec rebuild, and only PS-02 has been rebuilt (#172). The sections below (§§1–13) stay the **target** rules; this section and the "rev 1.7" notes say what the code does today.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Data | Data1 = 5-minute; 30m zones from a strategy-local aggregator of six 5m footprints | Header "Chart:" comment (L154): Data1 = 1-minute, Data2 = 5-minute. A new zone is looked for only on a new closed Data2 (5-minute) bar (`takeNative()`), but `StackedImbalances(0, …)` reads the footprint of the current **Data1 1-minute** bar. So zones are 1-minute footprint stacks, not 30m or 5m (fallback b). Bid/ask footprints need the chart set to Build Volume On = Trade Volume |
| Zone | Every separate run of ≥ 3 stacked 300% imbalances on a 30m bar; several runs = several zones | `StackedImbalances(0, ratio 3.0, minVol 10, minStack 3)`; the **first** run in `s.Runs` that passes the side and close filter becomes the single zone (`m_zone`); only one zone at a time |
| Volume floor | `minVol` 1 (no floor, Dale) | `minVol = 10`, marked PLACEHOLDER for P70 in the header and `Of01Config` |
| Close-location filter | `CloseTopFrac` 0 = off | Always on: buy stack needs the Data2 5-minute close in the top 30% of the Data2 bar range, sell stack in the bottom 30% (`closeTopFrac = 0.30`) |
| Flow quality | ≤ High | `s.Quality > _OrderFlow.FlowQuality.High` → skip |
| Zone life | Until first test, roll, or `ZoneMaxSessions` 5 | Until first retest or roll (`rollOn(1)` clears the zone); `m_used` allows one trade per Globex day |
| Move away | `MinAwayBars` whole zone-TF bars beyond the zone | A Data1 high ≥ zone hi + `awayAtr` 1.0 × ATR(14) of Data1 (short: low ≤ zone lo − 1.0 × ATR) arms the zone; the rev 1.1 ATR rule, not Dale's whole-footprint rule |
| First test | First Data1 bar after arming that touches the zone edge spends the zone | Armed and low ≤ zone hi (short: high ≥ zone lo) → `m_used = true; m_zone = false`. The first retest is tracked during the evening (ETH) session too (L251), so an ETH retest consumes the zone without an entry (entries are RTH only) |
| Entry | Buy limit at zone hi from the arming bar's close | Buy limit `OF01LE` at `m_zHi` (short `OF01SE` at `m_zLo`) on every Data1 bar while armed, in RTH, before flat-by, when `entryOpen()` (`NoEntryMinutesBeforeFlat` 25). `m_resting.On` is never set `true`, so `sandboxBook()` never resends; the limit is re-sent by the zone block itself |
| Stop | Zone lo − 1 tick; Dale 10–20% daily-ATR band with Skip / ClampFixed | Zone lo − 1 tick (short zone hi + 1 tick), widened to `optionalCostFloor(1)` ticks (#230). No band, no M-DAILY |
| Target | Before the next HVN, `MinRR` skip | 1 R: `entry ± targetR × risk` (`targetR = 1.0`), the catalogue / Example 38 rule (spec variant `FixedR`) |
| Split / trail / warnings | Half at T1, aggression runner, warning freeze / exit | Full exit at the 1 R target (`OrderExit.FromAll`); local `sendExits()`, no GX; no trail, no warnings |
| Variant K | `EntryMode = KellerRenewed` | Not coded |
| Sides | `Side` default `Both` | `Side` enum `ETradeSide`, default `Both` (as spec) |
| Rule inputs | §8 typed inputs and §8.2 pairs | None: fixed `Of01Config` fields |
| Sizing | #159 ThreeCap | `sizerNeeds(...)` first in `StartCalc`; `sizeEntry()` → `proposeSize(side, entry, m_stop)` on every bar the limit is sent; q < 1 → no send |
| Header drift | — | Header §2, §4 and §22 say "GX is not built"; §4 says "Size stays 1 contract"; the header deviation note says "Zone expires at session end", but the code keeps a zone until its first retest or the roll. `m_done` is set at L318 (in `sandboxBook()` when the resting step is `Done`) and never read |

## 3. Engines
| Need | Engine / member |
|---|---|
| Imbalances and stacks | `DiagonalImbalances` / `StackedImbalances` (Data1 5m), plus the 30m aggregator (§2). `ratio` = 3.0 (= 300%, per Dale p.74–76); `minStack` = 3. `minVol` = **1**: Dale's "Minimal Imbalance Volume 0" means no floor, and the engine floors `minVol` at 1 (`Math.Max(1.0, minVol)` in `_OrderFlow.Imbalances`), so 1 is the closest legal value. A level must trade at least 1 contract. |
| Data validity (not a setup filter) | Footprints must carry real bid/ask: `FlowQuality` ≤ `High` (MC-BidAsk/Quote). TickRule/BarUpDown bars are never used: manual §5.9 pitfall and Cat. §2.1. This is a data rule, not Dale's Trades Filter. |
| Daily ATR (stop band) | M-DAILY (`NeedsDaily = true`), `DailyConfig.atrLength = DailyAtrLength` (**14, PROPOSED**; Dale says "daily ATR" without a length). The property is named `Atr20d` but returns the ATR of `atrLength`. |
| Heavy-volume target | F-HVN: `Composite(1, TargetProfileSessions).hvns` (`Node.low/high/peak`; KDE nodes). Profile choice **PROPOSED** (§5). |
| Opposite imbalance, absorption, delta (warnings) | `StackedImbalances` / `DiagonalImbalances` (sell side), `Absorption(barsAgo, _OrderFlow.Side.Buy, …)` (limit sellers absorbing at the high), `BarDelta`, `CumDelta` (Data1 5m). Absorption needs quality ≥ High. |
| Unfinished business (target stretch) | **No engine helper on main** (base-class-spec lists "unfinished auction at bar extreme" but `_VolumeProfileFuturesBase` exposes none). Not in batch 1; logged as a future arm. |
| Session / flat | F-SESS `IsRth`, F-TM `FlatBy = 15:55`, `mustFlatten()` |
| News / holiday | M-EVENT `EventBlackout`, `NewsExitMinutes` (Prog §7.6); `_CmeHolidays` |
| Roll | `RollDetection = ERollDetection.Table`; `rollOn(1)` clears zones; no entry on `IsRollWindow` days |
| Cost floor, sizing, journal, controls | M-INSTR M7 floor (ES 14 ticks); `proposeSize`; `journalArm`, `logSignal`; `ControlArm` for K-SH and K-FL |

## 4. Entry rules (long shown; the short side, selling stacks = resistance tested from below, is written out in §5a)
1. **Zone (per Dale pp.74–76):** on each closed zone-TF (30m) bar, every **separate** run of ≥ 3 consecutive buying imbalances is a zone [lo, hi] = the run's lowest and highest imbalance price. **Several runs in one bar = several zones, each tested independently** (**PROPOSED – owner to confirm**; the book does not say first, last or strongest). Optional catalogue filter `CloseTopFrac` (zone bar closes in its upper 30%): **not from Dale, default off** (variant `Cat-CloseTop`).
2. **Zone life (per Dale "until tested"):** a zone lives until its first test, a roll, or `ZoneMaxSessions` sessions (**5, PROPOSED**, to bound memory; Dale states no expiry). It does not expire at the session end. **Freshness option (Keller 6.3):** `ZoneMaxAgeMinutes` (clock minutes from the zone bar's close to the test bar). The default is 0 = off for the Dale primary; variant K registers **180** (Keller: "a stack from 3 hours ago is stale"; the exact cut is **PROPOSED**, checked: not specified in Keller B1 Ch 6.3). Prior-session zones are always older than 180 minutes, so this replaces rev 1.2's `Keller-SameSession` variant. Only RTH zone bars create zones (**PROPOSED**).
3. **Move away (per Dale p.76):** the zone is armed once `MinAwayBars` (default 1, range 1–2) complete zone-TF bars after the zone bar have their **low above zone hi**: whole footprints above it. This replaces rev 1.1's "≥ 1 × ATR5".
4. **Context filter (optional, PROPOSED definition; Dale: "within a trend or before a trend begins… a strong one-way move suffices"):** `ContextMode { Off, OneWayMove }`, default **Off**. With `OneWayMove`, the zone counts only if the zone-TF close rose ≥ `ContextAtr` (1.5, PROPOSED) × ATR14(zone TF) over the `ContextBars` (4, PROPOSED) zone-TF bars ending at the zone bar. Results are stratified by trend vs balance day either way (Keller 6.3).
   - **Escaped-balance filter option (Keller 6.3):** `EscapeFilter` (bool). When true, a buying zone qualifies only if zone lo ≥ VAH of `Composite(1, 3)` (escaped above value), or the zone overlaps an LVN node of `Composite(1, 3).lvns` or the developing RTH profile `DevelopingExtra(1).lvns`. Otherwise it is "mid-value" and is logged and spent (`mid-value`). Shorts mirror at VAL. The default is Off for the Dale primary (Dale does not require it); variant K registers it true. The composite length of 3 and the overlap test are **PROPOSED** (checked: not specified in Keller B1 Ch 6.3).
5. **First test only (per Dale p.76):** the first Data1 bar after arming whose low ≤ zone hi is the test. Only that test may trade. "Don't attempt to trade one trading level more than once." After it, the zone is spent whether or not an order filled. A test during ETH or another no-entry time also spends the zone (**PROPOSED**).
6. **Entry, primary (per Dale p.76):** a buy **limit `OF01LE` at zone hi** (the near edge), working from the arming bar's close while the zone is armed and the window is open. There is no higher-low or aggression trigger. Fills on trade-through only (Prog §4). Before sending, the stop band (§5) and the R:R skip (§5) are checked against the planned entry = zone hi; a failing zone is logged and spent.
7. **Variant K (`EntryMode = KellerRenewed`, Keller B1 Ch 6.3).** This replaces rev 1.2's unsourced variant B (HigherLow), which is withdrawn. It is a separately registered variant, never the primary.
   - **Qualified stack:** ≥ 3 imbalances as in step 1, plus Keller's "real volume" and "real travel" (numbers **PROPOSED**, checked: not specified in Keller B1 Ch 6.3):
     - real volume: `VolFloorPct` = 70 (each stacked level's volume ≥ the 70th percentile of row volumes in the zone bar; the existing catalogue filter);
     - real travel: the drive from zone hi to its extreme before the test is ≥ 1 × ATR5 (rev 1.1's move-away rule).
   - **Registered filters:** `ZoneMaxAgeMinutes` 180, `EscapeFilter = true` (steps 2 and 4).
   - **Pullback quality:** if a qualified **selling** stack (≥ 3) prints on any Data1 bar between arming and the trigger, the zone is spent (`opposing-stack`, Keller: "stand down"). A fading opposing delta on the pullback (sum of `BarDelta` on the pullback bars shrinking toward 0) is logged as a stratifier, not required.
   - **Trigger (renewed same-side aggression):** after the first test (first retest only), and within `KAggressionBars` (3, **PROPOSED**) Data1 5m bars of it, the first closed bar that holds ≥ zone lo and either prints a fresh buying diagonal imbalance (`DiagonalImbalances`, buy side) or has `BarDelta` > 0 after a negative-delta pullback bar (delta reasserting). Entry `OF01LE` is market next bar (order type **PROPOSED**, checked: not specified in Keller B1 Ch 6.3). With no trigger, the zone is spent.
   - **Stop:** zone lo − `StopBufferTicks` (beyond the origin's far side; Keller and Dale agree). The Dale stop band (§5) still applies.
   - **Size (Keller "full size only on a confirmed trend day, at most a scalp in balance"):** if the day is classified as a trend day in the trade's direction by the VW-01 classifier (VW-01 §4 step 1, shared code) at the trigger bar, q = `Contracts`. Otherwise q = 1, which exits at T1 (the "scalp" reading is **PROPOSED**). In PT the MM size is used, and on a non-trend day the whole position exits at T1.
   - **Targets:** T1 = the stack's/drive's extreme (the highest high between the zone bar and the test) − 1 tick (offset **PROPOSED**). The runner goes to the next structure above T1: the nearer of the nearest naked POC (`NakedPocs(1)`, `TrackNakedPoc = true`) and the low edge of the next HVN of `Composite(1, TargetProfileSessions)`, − `TargetOffsetTicks`. Keller's poor extreme has no engine helper on main and is not used in batch 1. The `MinRR` skip uses T1.
   - **Runner trail (chained origins):** each new qualified buying stack (≥ 3) that prints in the trade's direction after entry is a rung: stop = max(stop, that stack's lo − `TrailBufferTicks`), one-way (Prog §7.3). The Dale warning freeze/exit (§5) applies unchanged.
8. **Cancel before fill:** a closed bar with close < zone lo − 1 tick cancels the zone and the working order (a sliced origin, Keller). The zone is also cancelled at a roll, after `ZoneMaxSessions`, or past `ZoneMaxAgeMinutes` when set.
9. **Window:** entries 09:45–15:00 ET (**PROPOSED**; none in the book or catalogue). Not on roll-window days, not in `EventBlackout` or the news-exit window. One position at a time; at most one filled trade per side per session (**PROPOSED**).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Structural stop = zone lo − `StopBufferTicks` (1, PROPOSED), beyond the far edge of the zone. Optional variant `StopBasis = BehindHvn`: below the low edge of the heavy-volume node that contains or sits just below the zone. Distance d = entry − stop. | per Dale p.136 |
| **Stop band** | Band [`StopMinAtrPct`, `StopMaxAtrPct`] = [0.10, 0.20] × daily ATR (rev 1.7: fractions, PR #200; Dale p.136 "10–20%") (`DailyAtrLength` 14, PROPOSED). If d is outside the band: `StopOutOfBandMode = Skip` (**default**) skips the trade (`SKIP stop-out-of-band(tight|wide)`). `ClampFixed` replaces d with the nearest band edge (too tight → 0.10, too wide → 0.20; "a fixed SL somewhere within the 10–20% range"; nearest edge is **PROPOSED**). The cost floor (ES 14 ticks) still applies as an absolute minimum; if the floor exceeds the band, skip. The stop is frozen at entry except for the trail. | per Dale p.136; Prog §4 |
| **Target (contract 1)** | `TargetMode = DaleHvn` (**primary**): the nearest HVN above the entry in `Composite(1, TargetProfileSessions)` (5 sessions, **PROPOSED** profile choice) whose low edge is > entry + 1 tick. T1 = that HVN's low − `TargetOffsetTicks` (2, **PROPOSED**: "a little bit before the heavy volume area"). Limit `OF01LT1`. No HVN above → skip (`no-hvn`). | per Dale pp.124–128 |
| **Minimum R:R** | RR = (T1 − entry) / d. If RR < `MinRR` (1.0, **PROPOSED**) → skip (`rr-too-low`), because the heavy-volume area is too close. | per Dale pp.124–128 |
| **Unfinished business stretch** | Not implemented in batch 1 (no engine helper). Journal whether a UB level lies between T1 and the HVN, for later study. | per Dale p.83 |
| **Fallback target variant** | `TargetMode = FixedR` (`TargetR` 1.0): the catalogue / Example 38 rule, not from Dale; a named variant only. The rev 1.1 "move's high" second target is removed. | Cat. OF-01; Ex 38 |
| **Contract split (q = 2)** | Contract 1 exits at T1 (before the HVN). Contract 2 is the **aggression runner**: no fixed target; exits by the trail, a warning exit, the news exit or the session end (**PROPOSED** split). q = 1 (MM size): the single contract exits at T1 (`SingleLotMode = ExitAtT1`, owner-accepted). q ≥ 3: ⌊q/2⌋ at T1, the rest run (Prog §7.2). | Dale pp.124–131; owner 2026-11-10 |
| **Break-even** | None (not in Dale or the catalogue). | — |
| **Trailing (aggression trail)** | Active from entry for the whole open position (one shared stop). On each closed Data1 **5m** bar with a new **buying** imbalance in the trade's direction (a `DiagonalImbalances` buy imbalance at a price above the current stop and above entry; with ≥ 3 stacked, use the run): candidate = the imbalance's (or run's) lowest price − `TrailBufferTicks` (1). Stop = max(stop, candidate), one-way and capped below the last close (Prog §7.3). The exact move rule is **PROPOSED**, sourced from Dale. | per Dale pp.129–131 |
| **Warning signs: freeze** | On a closed 5m bar: `Absorption(1, _OrderFlow.Side.Buy)` = 1 for the previous bar (limit sellers absorbing at the high; the engine reports a bar as Developing until the next bar closes, so it is read one bar later), or a price/delta divergence (bar high > highest high since entry while `BarDelta` < 0). Either one **freezes** the trail: no further stop moves, journal `WARN kind(absorption|divergence) action(freeze)`. **PROPOSED**, sourced from Dale. | per Dale pp.129–131 (and Confirmations #2–#4) |
| **Warning signs: exit** | On a closed 5m bar: a **stacked selling imbalance (≥ 3)** in the bar **and** `BarDelta` < 0 → market exit of the whole remaining position (`OF01LX`, reason `FLOW-WARN`). **PROPOSED**, sourced from Dale (opposite-side imbalances plus delta). Proximity to an HVN or strong S/R is logged as a stratifier, not a condition. | per Dale pp.129–131 |
| **Time stop** | None in the book or catalogue; `TimeStopBars = 0` (off). | — |
| **Session end** | Flat at 15:55 ET (`FlatBy`); early close: flatten at close − 5 min, entry cut-off close − 60 min (Prog §7.6). Never overnight. Zones may carry over to later sessions (§4 step 2), positions never do. | Ex 38; Prog §7.6 |
| **Invalidation before fill** | Close < zone lo − 1 tick cancels the zone (§4 step 8). | Keller 6.3 |
| **Variant K exits** | Stop as the primary; T1 at the drive extreme − 1 tick; runner to the nearer of naked POC / next HVN edge; trail on chained-origin rungs instead of single imbalances; non-trend day: the whole position exits at T1. Details in §4 step 7. | Keller B1 Ch 6.3 |
| **Adds / pyramiding** | None. Dale's new imbalances move the stop; they never add size. No add input: this is a single break/retest or first-test setup, so adds are not natural here (Prog §7.7, rev 1.5). | Prog §7.7 |
| **Re-entry after a stop** | Never on that zone (per Dale p.76, first test only). Another zone may trade, subject to the session cap. | per Dale p.76 |
| **News (M-EVENT)** | Entry blackout −2/+10 min (tier-1). `NewsExitMinutes` (default 0 = off, **PROPOSED**): when > 0, at the last 5m close before release − N, flatten (`NEWS`). A working limit is not re-sent and the zone is spent. | Prog §7.6 |
| **Holiday** | No trading on full closes; early close as above. | Prog §7.6 |
| **Roll (M9)** | `rollOn(1)` clears all zones; no entries on `IsRollWindow` days. Flat daily, so no splice exposure. | Prog §7.6 |
| **Orders and fills** | Entry `OF01LE`: limit at zone hi (primary) or market next bar (variant K), `Contracts.UserSpecified`. Stop `OF01LS` (`OrderExit.FromAll`, re-sent every bar, trailed). T1 limit `OF01LT1` for contract 1 (`Contracts.UserSpecified`, qty from the actual position, Prog §7.2). Market exits `OF01LX` (`FromAll`). Limits fill on trade-through. An entry bar that also prints below the stop is resolved by the tick magnifier; if unresolved, assume entry then stop (Prog §4). | Prog §4, §7.1 |
| **MM interaction** | Prog §7.5 and the Check 7 facts: `ForceClosePosition` fills at the bar-T close; `Paused` blocks all fills; `EntryContracts` −1 = coded size, 0 blocks entries, > 0 = MM size. The MM never moves stops or targets. `PortfolioFamily = "OF"`. | Check 7 |
| **Same-bar precedence** | (1) MM force-close → (2) stop, including a trailed stop → (3) T1 limit → (4) news exit → (5) warning **exit** (`FLOW-WARN`) → (6) FlatBy / early close → (7) roll → then, still open and no market exit sent: (8) warning **freeze** check → (9) trail update (skipped if frozen) → (10) zone cancel / arm / test bookkeeping for other zones. | Prog §7.4 |

### 5a. Short side, rule by rule (selling stacks = resistance, tested from below)
Source status: the spec heading has always said "short mirrors with selling stacks", but the Dale pages checked by Ettienne (pp.74–76, 124–136) were applied in their long form, and Keller B1 Ch 6.3 is direction-neutral ("stack", "origin"). The numeric short rules below are **PROPOSED (mirror; source long-only as applied)**, same numbers as the long, until the Dale pages are re-read for the selling case (§14). Conventions: Prog §7.9. `side = −1` in every log line. Engine support: `_OrderFlow.Side.Sell`, sell-side `DiagonalImbalances` / `StackedImbalances`, and `Absorption(ago, Side.Sell)` (bids absorbing at the bar low) all exist on `main`.
**Short side unconfirmed** (**Owner-approved 2026-11-11 09:52 ET**, answer 3: *"Accept them for now and we can clarify them using testing - note that in the signals that testing needs to confirm the short side trades."*): these own-mirror short rules are accepted for now. The implemented signal must say so in its header and short branch, and testing must confirm the short trades (Prog §7.9 item 11; §10 and §12 below).

| Item | Short rule |
|---|---|
| Zone | On each closed zone-TF bar, every separate run of ≥ `MinStack` consecutive **selling** imbalances (bid side, diagonal) is a zone [lo, hi]. Several runs = several zones. `CloseTopFrac` mirror: the zone bar closes in its **lower** 30% (variant `Cat-CloseTop`, off). |
| Zone life / freshness | Identical (side-blind). |
| Move away | Armed once `MinAwayBars` complete zone-TF bars after the zone bar have their **high below zone lo** (whole footprints below). |
| Context (`OneWayMove`) | The zone-TF close **fell** ≥ `ContextAtr` × ATR14(zone TF) over `ContextBars` bars ending at the zone bar. |
| Escaped-balance filter | A selling zone qualifies only if **zone hi ≤ VAL** of `Composite(1, 3)` (escaped below value), or it overlaps an LVN node of the composite or the developing RTH profile; otherwise `mid-value`, spent. |
| First test | The first Data1 bar after arming whose **high ≥ zone lo** is the test ("tested from below"); only that test may trade; the zone is spent after it. |
| Entry (primary) | A **sell limit `OF01SE` at zone lo** (the near edge, **above** the market), working from the arming bar's close. Fills on trade-through only: a print ≥ 1 tick above zone lo (Prog §7.9 item 4). Stop band and R:R checked against planned entry = zone lo. |
| Variant K | Qualified stack mirrored (row volume ≥ 70th pct; drive from zone lo **down** to its extreme ≥ 1 × ATR5). Opposing stack = a qualified **buying** stack before the trigger → spent (`opposing-stack`). Trigger within `KAggressionBars` of the test: a closed bar that holds **≤ zone hi** and prints a fresh **selling** diagonal imbalance or has `BarDelta` **< 0** after a **positive**-delta pullback bar → **SellShort** market next bar. Size rule: full size only if the VW-01 classifier says **trend-down** day (VW-01 §5a); else q = 1. |
| Initial stop | **zone hi + `StopBufferTicks`**; `BehindHvn`: above the **high** edge of the HVN that contains or sits just **above** the zone. d = stop − entry. Stop band, `StopOutOfBandMode` and the cost floor identical. `OF01SS`. |
| Target (contract 1) | `DaleHvn`: the nearest HVN **below** the entry in `Composite(1, TargetProfileSessions)` whose **high** edge is < entry − 1 tick; T1 = that HVN's **high + `TargetOffsetTicks`** ("a little before the heavy volume"), buy-to-cover limit `OF01ST1`. None below → skip `no-hvn`. `FixedR`: entry − `TargetR` × d. Variant K: T1 = the **lowest low** between the zone bar and the test **+ 1 tick**; runner to the nearer, below, of the naked POC and the next HVN's high edge, + `TargetOffsetTicks`. |
| Minimum R:R | RR = **(entry − T1) / d**; < `MinRR` → skip. |
| Contract split | Identical. |
| Break-even | None. |
| Trailing (aggression trail) | On each closed 5m bar with a new **selling** imbalance at a price **below** the current stop and **below** entry (run if ≥ 3): candidate = the imbalance's (run's) **highest** price **+ `TrailBufferTicks`**; stop = **min(stop, candidate)**, capped one tick above the last close. Variant K rungs: each new qualified selling stack's **hi + buffer**. |
| Warning: freeze | `Absorption(1, _OrderFlow.Side.Sell)` = 1 for the previous bar (**limit buyers absorbing at the low**), or a price/delta divergence (bar **low < lowest low since entry** while `BarDelta` **> 0**) → freeze the trail. |
| Warning: exit | A stacked **buying** imbalance (≥ 3) **and** `BarDelta` **> 0** on a closed 5m bar → `OF01SX`, `FLOW-WARN`. |
| Cancel before fill | A closed bar with close **> zone hi + 1 tick** cancels the zone and the working sell limit. |
| Window / session / news / holiday / roll | Identical; "at most one filled trade per side per session" already counts sides separately. |
| Adds | None. |
| MFE / MAE / risk %, reports | Prog §7.9 items 2 and 8; buying-stack and selling-stack zones reported separately. |
| Short-specific notes | Bid-side footprint quality is the same feed (dxFeed bid/ask, verified window ≥ 2024-10-28), so no side-specific data rule. Selling stacks at the end of a liquidation leg are often exhaustion, not initiative; the context and escape filters are the stratifiers that show it. |

## 6. Sizing, risk and M-PORT
**Rev 1.7: rewritten to the code on `main` and to the shared rules after #226 / #227.** Sizing is the #159 shared three-cap sizer (Prog §7.8.1), on the chart and in Portfolio Trader alike. The earlier text (`Contracts` = 2 fixed, "The 1%-equity skip budget uses d", "future %-risk sizing") is superseded (Prog §7.8.3).
- **Inputs (code names):** `SizingMode` (`ESizingMode { ThreeCap, FixedContracts }`, default `ThreeCap`), `AllocationPct` (0 = class default: 0.5 futures, 0.3 stocks / ETFs), `RiskPct` (default 0.01, range (0, 1]; PS-02 names the same sizer input `RiskFractionPct`), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics mode only), `AdvDataStream` (0 = not set). Passed with `sizerNeeds(SizerInputs.Of(...))` as the first statement of `StartCalc`.
- **Size:** `q = proposeSize(side, entry, stop)` = min(qA, qR, qV) on the cost-floor-widened stop. `AdvDataStream` names the separate daily series for ADV20 (Data3 on the Data1 1-minute + Data2 5-minute layout); 0, a missing series, a series that is not 1-day, or Data1 stops `ThreeCap` at StartCalc with a `SIZE Error`. All caps use floor. Risk per contract = d (after the band and floor, in the target rules).
- **Zero:** q < 1 → the limit is not sent (the sizer's rate-limited `size 0 (<cap>)` line). There is no separate 1%-equity skip (Prog §7.8.1 item 5, D-10 decision D13).
- **Mechanics mode:** `SizingMode = FixedContracts` trades `FixedContracts` with no caps.
- **Arming / M-PORT:** `proposeSize` arms M-PORT through `portfolioArm` on every bar the limit is sent. OF-01 does not override `PortfolioFamily` (base default ""). `_PortfolioRiskManager` has four inputs (`TotalRiskCapPct` 0.1, `TieBreakSeed` 1, `AddPolicy` default `Refuse`, `ClusterCapPct` 0 = profile; #227); its default sizing is `MinOfProposed` = min(armed q, book size, book allocation) since #226 (Ettienne 2026-12-17). OF-01 never adds.
- **Target rebuild:** the full-spec rebuild keeps this sizer; the §5 split (contract 1 at T1, runner) uses the filled q. Variant K's "q = `Contracts`" / "q = 1" trend-day sizing reads as the sizer's q / 1.

## 7. Session, news, holiday and roll handling
§5 rows; Prog §7.6.

## 8. Native inputs (header §17)
### 8.0 Inputs in the code on `main` (rev 1.7)
The 8 `[Input]`s of `sandbox/_OF_01_StackedImbalanceRetest.Strategy.CS` on `main`, in declaration order (plus the inherited base `TraceLevel`):

| # | Input | Type | Default | Notes |
|---|---|---|---|---|
| 1 | `Side` | enum `ETradeSide { Long, Short, Both }` | `Both` | Direction filter (the spec's `ESide`) |
| 2 | `SizingMode` | enum `ESizingMode { ThreeCap, FixedContracts }` | `ThreeCap` | Shared sizer mode (§6) |
| 3 | `AllocationPct` | double | 0 (= class default) | Fraction of equity, 0 to 1 |
| 4 | `RiskPct` | double | 0.01 | Fraction of equity (0.01 = 1%) |
| 5 | `MaxAdvPct` | double | 0.2 | Fraction of ADV20 |
| 6 | `FixedContracts` | int | 2 | Mechanics mode only |
| 7 | `AdvDataStream` | int | 0 (= not set) | Daily series for ADV20; required in `ThreeCap` |
| 8 | `NoEntryMinutesBeforeFlat` | int | 25 | Minutes before the date-aware flat-by cutoff with no new entries |

None of the §8 rule inputs below (`ImbalanceRatio`, `MinStack`, `ZoneTfMinutes`, `MinAwayBars`, `EntryMode`, the stop-band inputs, `TargetMode`, `MinRR`, the trail and warning inputs, the Long/Short pairs, `NewsExitMinutes`, `ControlArm`, `AcceptancePolicy`, …) exists in the code yet; the rule values are the fixed `Of01Config` fields (`minStack` 3, `atrLength` 14, `ratio` 3.0, `minVol` 10, `closeTopFrac` 0.30, `awayAtr` 1.0, `targetR` 1.0, flat 15:55). The tables below are the **target** inputs for the full-spec rebuild. There is no `Contracts` input: the old `Contracts` 2 row is replaced by the sizer inputs.

### 8.1 Target inputs (spec rev 1.6)
Header §17 describes each input with Purpose, Default, Units, Range, Effect, Interactions, and Fixed/Tuned.
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both (owner-approved 2026-11-11 10:08 ET) | — | enum | Fixed | Direction filter (rev 1.5; shared enum, Prog §3 rule 9 and §7.9 item 1). Buying-stack zones are long, selling-stack zones short |
| `ImbalanceRatio` | double | 3.0 | Ask/Bid diagonal (3.0 = 300%) | ≥ 3.0 (engine floor) | Fixed (per Dale p.74–76) | Imbalance threshold |
| `MinStack` | int | 3 | consecutive imbalances | 3–5 | Fixed (per Dale p.74–76) | Stack length |
| `ZoneTfMinutes` | int | 30 | minutes | {5, 30} (else Error) | Fixed (per Dale; 5 = fallback b) | Footprint TF for zones |
| `MinAwayBars` | int | 1 | zone-TF bars | 1–2 | Tuned (per Dale p.76) | Whole footprints away before the test |
| `ZoneMaxSessions` | int | 5 | sessions | 1–10 | Fixed (**PROPOSED**) | Zone life bound (Dale: until tested) |
| `ContextMode` | enum `EContextMode { Off, OneWayMove }` | Off | — | enum | Fixed (**PROPOSED** definition) | Optional trend context (Dale) |
| `ContextAtr` / `ContextBars` | double / int | 1.5 / 4 | × ATR14(zone TF) / bars | 1.0–3.0 / 2–8 | Fixed (**PROPOSED**) | One-way-move definition |
| `EntryMode` | enum `EEntryMode { ZoneLimit, KellerRenewed }` | ZoneLimit | — | enum | Fixed per registration | Primary per Dale; KellerRenewed = variant K (Keller B1 Ch 6.3) |
| `KAggressionBars` | int | 3 | 5m bars | 1–6 | Fixed (**PROPOSED**) | Variant K: bars after the test to see renewed aggression |
| `ZoneMaxAgeMinutes` | int | 0 | minutes (0 = off) | 0 or 60–360 | Fixed (variant K registers 180, Keller 6.3; cut **PROPOSED**) | Freshness: zones older than this at the test are spent |
| `EscapeFilter` | bool | false | — | on/off | Fixed (variant K registers true, Keller 6.3) | Zone must have escaped value or sit in an LVN |
| `StopBasis` | enum `EStopBasis { ZoneEdge, BehindHvn }` | ZoneEdge | — | enum | Fixed | Stop beyond the zone or behind heavy volume (Dale p.136) |
| `StopBufferTicks` | int | 1 | ticks | 0–4 | Fixed (**PROPOSED**) | Beyond the far edge |
| `DailyAtrLength` | int | 14 | daily bars | 10–20 | Fixed (**PROPOSED**) | `DailyConfig.atrLength` for the band |
| `StopMinAtrPct` | double | 0.10 | fraction of daily ATR (0.10 = 10%) | 0.05–0.15 | Fixed (per Dale p.136) | Band floor |
| `StopMaxAtrPct` | double | 0.20 | fraction of daily ATR (0.20 = 20%) | 0.15–0.30 | Fixed (per Dale p.136) | Band ceiling |
| `StopOutOfBandMode` | enum `EStopBandMode { Skip, ClampFixed }` | Skip | — | enum | Tuned (per Dale p.136) | Skip, or clamp to the nearest band edge |
| `TargetMode` | enum `ETargetMode { DaleHvn, FixedR }` | DaleHvn | — | enum | Fixed per registration | Primary per Dale; FixedR = catalogue variant |
| `TargetProfileSessions` | int | 5 | sessions | 1–20 | Fixed (**PROPOSED**) | Composite used for HVNs |
| `TargetOffsetTicks` | int | 2 | ticks before the HVN | 0–8 | Fixed (**PROPOSED**) | "A little bit before" |
| `MinRR` | double | 1.0 | reward/risk | 0.5–3.0 | Fixed (**PROPOSED**) | Skip if the HVN is too close |
| `TargetR` | double | 1.0 | R | fixed | Fixed (Ex 38) | FixedR variant only |
| `TrailBufferTicks` | int | 1 | ticks | 0–4 | Fixed (**PROPOSED**) | Aggression-trail offset |
| `WarnExit` / `WarnFreeze` | bool | true / true | — | on/off | Fixed (**PROPOSED**) | Flow warning exit / trail freeze |
| `CloseTopFrac` | double | 0 | fraction of bar range (0 = off) | 0 or 0.30 | Fixed (not from Dale; catalogue variant) | Optional close-location filter |
| `VolFloorPct` | double | 0 | percentile (0 = off) | 0 or 70 | Fixed (not from Dale; catalogue variant) | Optional per-level volume floor |
| `TimeStopBars` | int | 0 | 5m bars (0 = off) | 0–24 | Fixed | Optional time stop |
| `EntryStartHHMM` 945, `EntryEndHHMM` 1500, `SingleLotMode` ExitAtT1, `NewsExitMinutes` 0, `RiskFractionPct`, `ControlArm`, `AcceptancePolicy`, `MaxSingleTradeNetProfitPct`, `OutlierRemovalPct` | as PS-02 §8 | | | | | |

**Registered configs (≤ 4 in W-T): PROPOSED – owner to confirm.**
- Rev 1.1 registered ratio {3:1, 4:1} × entry {limit, HL}. Dale fixes ratio = 300% and the direct limit entry.
- The proposed sweep is `MinAwayBars` {1, 2} × `StopOutOfBandMode` {Skip, ClampFixed} = **4**, both from Dale's own stated ranges.
- Primary cell (1, Skip) is frozen before any read.
- Variant K (Keller 6.3) and the FixedR target are separate registrations, outside the 4. Variant K is one registered cell: `ZoneMaxAgeMinutes` 180, `EscapeFilter` true, `VolFloorPct` 70, `KAggressionBars` 3.
- Replacing the catalogue's registered sweep needs the owner's OK.

### 8.1 Variants (true variations, all selectable via Inputs; default = primary)

A variant is an alternative rule, not a different value of a swept number (Prog §3 rules 8–9). Every variant below is a native `[Input]`. A true on/off switch is a `bool`. Every multi-value choice is a **typed C# enum** declared below, with named members only: no integer codes, no strings. The default is always the primary rule, and it is set in the constructor, never by member order. Enum `[Input]`s are already used by compiled repo studies (`_CustomSignal.TraceLevel` and others, Prog §3 rule 9). Whether the chart and Portfolio Trader optimizers can sweep an enum input is **not yet verified**; Coder checks it on the MiniPC (Prog §9). Inputs marked *sweep axis* are also part of the registered sweep. Controls (`ControlArm`) and the offline evaluator setting (`AcceptancePolicy`) are not trading variants and are not listed.

| Variant | Input | Type | Values | Default (primary) | What it changes | Source |
|---|---|---|---|---|---|---|
| Entry rule set | `EntryMode` | enum `EEntryMode` | `ZoneLimit`, `KellerRenewed` | `ZoneLimit` (Dale) | KellerRenewed = **variant K** (§4 step 7): real-volume/travel qualification, opposing-stack stand-down, renewed-aggression trigger (`KAggressionBars`), market entry, trend-day sizing, drive-extreme T1, nPOC/HVN runner, chained-origin trail. These Keller rules form one rule set, so they share one selector. The registered variant K cell also sets `ZoneMaxAgeMinutes` 180, `EscapeFilter` true, `VolFloorPct` 70 | Keller B1 Ch 6.3; Dale p.76 |
| Freshness | `ZoneMaxAgeMinutes` | int | 0 = off, 60–360 | 0 | Zones older than N minutes at the test are spent (replaces rev 1.2's `Keller-SameSession`) | Keller B1 Ch 6.3 |
| Escaped-balance filter | `EscapeFilter` | bool | true / false | false | Zone must sit beyond the 3-session composite VA edge or in an LVN | Keller B1 Ch 6.3 |
| Target rule | `TargetMode` | enum `ETargetMode` | `DaleHvn`, `FixedR` | `DaleHvn` | FixedR = `TargetR` R target (catalogue / Example 38) instead of just before the next HVN | Dale pp.124–128; Cat. OF-01 |
| Stop basis | `StopBasis` | enum `EStopBasis` | `ZoneEdge`, `BehindHvn` | `ZoneEdge` | Stop behind the heavy-volume node instead of beyond the zone | Dale p.136 |
| Out-of-band stop | `StopOutOfBandMode` | enum `EStopBandMode` | `Skip`, `ClampFixed` | `Skip` | *Sweep axis.* Skip the trade, or clamp the stop to the nearest 10/20% band edge | Dale p.136 |
| Trend context | `ContextMode` | enum `EContextMode` | `Off`, `OneWayMove` | `Off` | Zone counts only after a one-way move (`ContextAtr`, `ContextBars`) | Dale pp.74–76 |
| Warning exit / freeze | `WarnExit`, `WarnFreeze` | bool | true / false each | true / true | false removes the sell-stack exit, or the trail freeze on absorption/divergence | Dale pp.129–131 |
| Zone footprint TF | `ZoneTfMinutes` | int | 30, 5 | 30 | 5 = fallback (b): zones from native 5m footprints. Fallback (a), a 30m Data1 chart, is a chart layout, not an input | Dale pp.74–76; §2 |
| Close-location filter | `CloseTopFrac` | double | 0 = off, 0.30 | 0 | Zone bar must close in its upper 30% (not from Dale) | Cat. OF-01 |
| Volume floor | `VolFloorPct` | double | 0 = off, 70 | 0 | Each stacked level ≥ the 70th percentile of row volume (not from Dale; on in variant K) | Cat. OF-01; Keller 6.3 |
| Time stop | `TimeStopBars` | int | 0 = off, 1–24 | 0 | Exit after N 5m bars (no book source) | — |
| Single-contract handling | `SingleLotMode` | enum `ESingleLotMode` | `ExitAtT1`, `RunnerOnly` | `ExitAtT1` | When q = 1: exit at T1, or hold the single contract as a runner | Owner 2026-11-10; Prog §7.2 |

**Enum declarations** (nested `public enum` types in the strategy class; the input property uses the enum type, e.g. `[Input] public EStopMode StopMode { get; set; }`):

```csharp
// Shared enums (Prog §3 rule 9), declared identically in every batch-1 file:
// ESide, ESingleLotMode, EControlArm, EAcceptancePolicy
public enum EEntryMode { ZoneLimit, KellerRenewed }   // default ZoneLimit (Dale)
public enum ETargetMode { DaleHvn, FixedR }          // default DaleHvn
public enum EStopBasis { ZoneEdge, BehindHvn }       // default ZoneEdge
public enum EStopBandMode { Skip, ClampFixed }       // default Skip
public enum EContextMode { Off, OneWayMove }         // default Off
```

**Future variants (not built in batch 1, no input yet):** (1) the unfinished-business target stretch (Dale p.83; no engine helper on main); (2) the owner shell `_StackedImblContLELX` rules (stop entry after a holding close, mid-zone limit on the 2nd/3rd test; §14 item 6); (3) Keller's poor-extreme target (no engine helper).

### 8.2 Long / Short input pairs (**Owner-approved 2026-11-11 09:52 ET**, answer 4: *"Get their own values."*; Prog §7.9 item 12)
Each input below is replaced by a Long/Short pair. Wherever §4, §5, §5a, §8 or §8.1 name the single input, longs read the `…Long` member and shorts the `…Short` member. Short defaults equal the long defaults at first (**PROPOSED**), so the first run is symmetric; sweeps run per side (Prog §7.9 item 12, optimizer note). Inputs not listed stay single (side-blind). `MinStack` stays ≥ 3 on both sides (Dale).
| Single input (replaced) | Pair | Type | Default long / short | Range |
|---|---|---|---|---|
| `MinStack` | `MinStackLong` / `MinStackShort` | int | 3 / 3 | as the single input it replaces |
| `MinAwayBars` | `MinAwayBarsLong` / `MinAwayBarsShort` | int | 1 / 1 | as the single input it replaces |
| `ContextAtr` | `ContextAtrLong` / `ContextAtrShort` | double | 1.5 / 1.5 | as the single input it replaces |
| `StopBufferTicks` | `StopBufferTicksLong` / `StopBufferTicksShort` | int | 1 / 1 | as the single input it replaces |
| `StopMinAtrPct` | `StopMinAtrPctLong` / `StopMinAtrPctShort` | double | 0.10 / 0.10 | as the single input it replaces |
| `StopMaxAtrPct` | `StopMaxAtrPctLong` / `StopMaxAtrPctShort` | double | 0.20 / 0.20 | as the single input it replaces |
| `TargetOffsetTicks` | `TargetOffsetTicksLong` / `TargetOffsetTicksShort` | int | 2 / 2 | as the single input it replaces |
| `MinRR` | `MinRRLong` / `MinRRShort` | double | 1.0 / 1.0 | as the single input it replaces |
| `TargetR` | `TargetRLong` / `TargetRShort` | double | 1.0 / 1.0 | as the single input it replaces |
| `TrailBufferTicks` | `TrailBufferTicksLong` / `TrailBufferTicksShort` | int | 1 / 1 | as the single input it replaces |
| `KAggressionBars` | `KAggressionBarsLong` / `KAggressionBarsShort` | int | 3 / 3 | as the single input it replaces |

## 9. Logging
Prefix `OF-01`.
- `OF-01 ZONE t() tf(30) side() lo() hi() levels(n) ratio() bar(<zone bar time>) quality() context(<off|ok|fail>)`; one line per separate run.
- `OF-01 ARM zone(<id>) awayBars(n)`, `OF-01 TEST zone(<id>) t() filled(<y|n>)`, `OF-01 CANCEL zone(<id>) reason(sliced|expired|roll|news|eth-test)`.
- `OF-01 PLAN entry() stop() d() band(<min>-<max>) dailyAtr() mode(<ok|clamp-tight|clamp-wide>) hvn(<low>-<high> peak()) t1() rr() ub(<price|none>)`.
- Skip reasons: `stop-out-of-band(tight|wide)`, `floor-above-band`, `no-hvn`, `rr-too-low`, `quality`, `risk-budget`, `window`, `cap`, `news-window`.
- `OF-01 TRAIL stop() basis(imb <px> | stack <lo>-<hi> | rung <lo>)`; variant K adds `OF-01 KTRIG kind(imb|delta) t()`, skip reasons `mid-value`, `stale`, `opposing-stack`, `no-aggression`, and the fields `trendDay(y|n)`, `pullbackDelta()`; `OF-01 WARN kind(absorption|divergence|opp-stack) delta() action(freeze|exit) nearHvn(<y|n>)`.
- EXIT reasons add `FLOW-WARN`. Exit lines carry R, MFE and MAE (Prog §8; Keller B4 §8.4 step 9). The rest as Prog §8 (`STOP`, `TARGET`, `NEWS`, `FLATBY`, …).
- `journalArm("OF01LE", entry, stop, t1, ctx)` with ctx = zone id, d, RR, quality tier and source. `logSignal` on every test (traded or skipped) for K-SH / K-FL.


**Rev 1.7, code on `main`:** the port writes only `journalArm("OF01LE"|"OF01SE", entry, stop, target)` when a zone is created, plus `logMissingData("Data2")` when Data2 is missing. There are no `ZONE` / `ARM` / `TEST` / `CANCEL` / `PLAN` lines, no `logSignal` and no R / MFE / MAE exit lines.
## 10. Test plan (holdout owner-approved, Prog §5.1)
- **Holdout (owner, 2026-11-10 19:53 ET: "18 months for OF-01 only is fine"):** OF-01 uses the rolling 18-month cut, **2025-05-01** as of 2026-11-10, recorded per run. The holdout is 2025-05-01 onward and stays sealed.
- **Usable bid/ask span.** The catalogue's data notes (YV-01, YV-02, YV-04, YV-07 and OF-09 in v2.7) record **@ES bid/ask only from 2024-10-28** (dxFeed ticks from about 2024-10-27). The NQ start is not given (VERIFY). The OF-01 span is therefore about **28 Oct 2024 → 30 Apr 2025**: about 6 months, roughly 125 RTH sessions (a calendar count, not a data check).
- **Split (PROPOSED – owner to confirm), frozen before any read:**
  - **development:** 28 Oct 2024 → 28 Feb 2025, about 4 months / 83 sessions;
  - **validation:** 1 Mar 2025 → 30 Apr 2025, about 2 months / 42 sessions;
  - **walk-forward inside development:** anchored, one fold (train Nov–Dec 2024 → test Jan–Feb 2025).
  - This is the catalogue's W-T proportion of 2 : 1. ES and NQ are run separately.
- **Data check first (read-only, QuoteManager):** confirm that @ES tick + Bid/Ask (MC-BidAsk) history really starts 2024-10-28, find the @NQ start, and check that nothing has rolled off. Record the verified span and the quality-tier mix in the run sheet. If fewer than 4 development months exist, OF-01 is parked.
- **Sample expectation:** the catalogue frequency estimate (4–10 trades per month; an estimate, not data) implies roughly 16–40 development events and 8–20 validation trades. Dale's first-test-only rule and the R:R skip can only lower that. The Prog §6 rules apply unchanged:
  - Cat. §2.3: < 30 development events = no evaluation; 30–149 = inconclusive; ≥ 150 needed for Gate 3.
  - ≥ 100 validation trades are required.
  - The likely verdict is **"no evaluation" or "inconclusive"**. It is reported as such and never relaxed.

- **Configs:** the 4 in §8 (PROPOSED). Variant K and FixedR are reported as separate, pre-registered comparisons on the same events.
- **Controls:**
  - K-SH: shuffled-zone placebo (same count and time-of-day distribution, same exits).
  - K-FL: zone shifted ±0.5 ATR14(zone TF).
  - Variant K vs the primary on the same zones (K-LM). Also the primary with `ZoneMaxAgeMinutes` 180 and with `EscapeFilter` on, as two pre-registered ablations, so each Keller filter is measured separately.
  - Report results per quality tier, per regime (trend vs balance day, Keller), and with vs without `ContextMode`.
- **Kill:** result ≤ the shuffled placebo.
- **Costs and floors:** Prog §4 ($17.00 ES, $9.48 NQ). Tick magnifier inside the verified tick window.
- **Short-side confirmation (Prog §7.9 item 11, owner-approved 09:52 ET):** the smoke run must produce short fills; review the first 20 short trades (or all if fewer) bar by bar against §5a (setup, trigger, order type and price, stop, T1, trail, exit reason); record `short-confirmed(<date>, n=<k>)` in the run sheet before any development read.

## 11. Acceptance criteria
Prog §6 + the K-SH kill, on the §10 split (validation Mar–Apr 2025). `catalogue-default`. Below the sample minimums, the verdict is "no evaluation" or "inconclusive".

## 12. Implementation checklist
**Rev 1.7 status:** none of these items is done on `main` as specified; the file is the Example 38 port (see "Current code on `main`"). The full-spec rebuild is still to be done (decision 3 of 2026-11-22).

- [ ] Resolve §2 VERIFY: build a 30m footprint from six 5m footprints (summed rows), reusing `_OrderFlow.Stacked` if a `FootprintBar` can be built, else a sandbox helper. Unit-test it against T6 and a native 30m chart.
- [ ] Zone store: one zone per separate run; life until test / roll / `ZoneMaxSessions`; `MinAwayBars` arming; first-test-spent logic (including ETH tests); slice cancel.
- [ ] Entry: zone-edge limit (primary); variant K behind `EntryMode` (aggression trigger, opposing-stack stand-down, VW-01 trend-day classifier reuse, drive-extreme T1, nPOC/HVN runner, chained-origin rungs). Zone age and escaped-balance options.
- [ ] Pre-trade checks at zone hi: stop band with `StopOutOfBandMode` (`NeedsDaily = true`, `DailyConfig.atrLength = DailyAtrLength`); cost floor; HVN target from `Composite(1, TargetProfileSessions).hvns`; `MinRR` skip.
- [ ] Position block: precedence per §5; T1 for contract 1 sized from the actual position; aggression trail on 5m buy imbalances; warning freeze (absorption, divergence) and warning exit (sell stack + negative delta); news exit; FlatBy.
- [ ] Optional filters `CloseTopFrac`, `VolFloorPct` (off by default; not from Dale) and `ContextMode`.
- [ ] Off-MC unit tests:
  - 30m aggregation
  - several runs → several zones
  - `MinAwayBars` 1 vs 2
  - band skip and clamp (tight, wide, floor above band)
  - HVN target selection and `MinRR`
  - trail monotonicity and freeze
  - warning exit
  - precedence
- [ ] `NewsExitMinutes` rule (Prog §7.6).
- [ ] Native compile and smoke run on a verified bid/ask day before the cut (To ≤ 04/30/2025; never on or after 05/01/2025).
- [ ] Header and short-branch comment `// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)` until the 20-trade short review is recorded.
- [ ] Long/Short input pairs per §8.2 (short defaults = long defaults); `T1-SKIPPED` rule and Info line (Prog §7.2a) where the spec has a T1.

## 13. Header mapping
- **Trigger:** a 30m footprint shows ≥ 3 stacked 300% buying imbalances. After at least one whole 30m bar trades above the zone, buy with a limit at the zone top on the first return. One try per zone.
- **Management:**
  - Stop 1 tick beyond the zone low. Skip if it is under 10% or over 20% of the daily ATR.
  - Contract 1 takes profit 2 ticks before the next heavy-volume node (skip if that gives under 1:1).
  - Contract 2 trails under each new 5m buying imbalance.
- **Exit:** stop, T1, a selling stack with negative delta, news, or flat by 15:55.

## 14. Open questions for Ettienne
1. Several separate stacks in one zone bar: is each its own zone? Also: zone life of 5 sessions; ETH tests spend the zone; only RTH zone bars create zones.
2. Stop band: daily ATR length 14; `ClampFixed` clamps to the nearest band edge; stop buffer 1 tick.
3. Target: HVNs from the prior 5-session composite; 2 ticks before the node; `MinRR` 1.0; skip when no HVN.
4. Aggression trail: stop to 1 tick below each new buying imbalance (or run). Warning freeze: absorption or divergence. Warning exit: sell stack plus negative delta. Contract split: contract 1 at T1, contract 2 trailed.
5. Registered sweep `MinAwayBars` {1, 2} × `StopOutOfBandMode` {Skip, ClampFixed}, replacing the catalogue's ratio × entry sweep. Plus the 2 : 1 development/validation split (§10).
6. Context-filter definition (1.5 × ATR over 4 zone bars). Entry window 09:45–15:00 and one trade per side per session. Your `_StackedImblContLELX` rules as a later variant?
7. Chart layout: 5m Data1 with 30m aggregation (§2). Variant K numbers: 180-minute freshness cut, `VolFloorPct` 70, travel ≥ 1 × ATR5, 3 aggression bars, market entry, scalp = 1 contract exiting at T1 on non-trend days, composite of 3 sessions for the escape filter.
8. Prog §10 batch-wide items.
9. ~~**Short side (rev 1.5, §5a):** accept the PROPOSED selling-stack mirror with identical numbers, or first re-read Dale pp.74–76 / 124–136 for the selling case? Also confirm the new explicit `Side` input (default `Both`).~~ **Owner-approved 2026-11-11 09:52 ET**: the selling-stack mirror is accepted for now; testing must confirm the short trades (§5a note, §10). Separate short values (§8.2).
10. ~~The explicit `Side` input (default `Both`, rev 1.5) was not covered by the 09:52 ET answers: confirm it (it is also how a flagged losing side is switched off, Prog §6 item 12)?~~ **Owner-approved 2026-11-11 10:08 ET** (Ettienne: *"1. Yes   2. Yes   3. Yes   4. Yes"*), answer 4: `Side` input, default `Both`.
11. **Rev 1.7, full-spec rebuild still pending:** the code on `main` is the Example 38 port. Should Coder rebuild OF-01 to this spec (decision 3 of 2026-11-22, `specs/batch1-full-spec-plan.md`), as PS-02 was rebuilt, or keep the port for now? Until then the code differs from the target on: zones from 1-minute Data1 footprints instead of 30m aggregates, `minVol` 10 (placeholder) instead of 1, the close-location filter always on, one zone at a time (first passing run), the ATR move-away instead of `MinAwayBars`, the 1 R target instead of the HVN target, a full exit with no runner, aggression trail or warnings, no band, no variant K, no rule inputs or Long/Short pairs, and no news handling (§ "Current code").
12. **Rev 1.7, code observation for Coder:** once a zone is armed, the first-test check `m_armed && l <= m_zHi` (short: `h >= m_zLo`) runs **before** the limit is sent on that bar and returns, so the bar on which price first reaches the zone edge spends the zone without sending `OF01LE` / `OF01SE`; on the earlier armed bars the limit rests at the edge, so a fill needs the limit to have been working from a previous bar and to fill on the test bar. Also, `m_resting.On` is never set `true` (as PS-01, spec 02 §14 item 7). Coder to check whether the limit can fill on the first test as Dale describes.
13. ~~Cost floor on a symbol with no cost row~~ **Resolved (Ettienne, 2026-12-20):** all signals log one startup `Warning` and keep running with stops unchanged; OF-01 uses `optionalCostFloor(1)` since #230.

## 15. Sources
- Trader Dale, *ORDER FLOW: Trading Setups (The Insider's Guide To Trading)*, Kindle reader page labels (±2), read by Ettienne 2026-11-10:
  - pp.74–76 (imbalances, stacks, settings, move away, entry, first test, context)
  - Trades Filter section
  - p.83 (unfinished business)
  - pp.124–128 (take profit before heavy volume)
  - pp.129–131 (trailing and warning signs)
  - p.136 (stop placement and the 10–20% daily-ATR band)
  - Not yet read: SL examples 1–4 (p.137) and the second option in Tip #2.
- Earlier: the analyst's Kindle notes `kindle-notes/dale-orderflow-pp13-128.md`, `dale-orderflow-partial.md`.
- Keller, *Volume Profile & Order Flow: The Complete Institutional Reference* (Book 1) Ch 6.3, Stacked-Imbalance Continuation (Kindle Loc ~1896), checked 2026-11-10; Keller Book 4 §8.4 step 9 (R/MFE/MAE logging).
- Catalogue OF-01, §2.1, §2.3; YV/OF-09 data lines.
- Manual §3.30 (Example 38), §5.5 (F-HVN), §5.9 (F-OF), §5.19 (M-DAILY).
- Code: `_VolumeProfileFuturesBase` (`Footprint`, `StackedImbalances`, `Absorption`, `BarDelta`, `CumDelta`), `_OrderFlow.Function.CS` (`Imbalances` minVol floor, `Stacked`), `_DailyContext.Function.CS` (`atrLength`).
- Owner shell `_StackedImblContLELX.Strategy.CS`. Strategy-planning Page (build step 6).
