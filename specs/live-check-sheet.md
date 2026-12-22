---
title: "Live-check sheet: dxFeed / MultiCharts .NET / IBKR (ES futures)"
subtitle: "For Ettienne Hugo · repo MultiCharts.Net main @ 6450a9f (PRs #18–#20 merged) · 2026-10-22 (ET)"
---

> **Note 2026-12-13: Percent inputs are fractions (0–1), per PR #200.** The check records below keep the input values as entered at the time. Mapping to today's fractions: `TotalRiskCapPct = 10` = 0.1 (A1–A8 setup), the saved `TotalRiskCapPct(7)` = 0.07, `T1ScalePct` 34 = 0.34 (A-S E5). The proposed `ClusterCapPct = 0` is unchanged (0 = profile value).

> **Results 2026-12-21 (EttienneMiniPC, Offline, 2024 data only).** Check 5 (Probe P3) and Check 1 (rev 2.7 §E6) now carry results, and their rows in the results table are filled. **Closed 2026-12-21 by Ettienne** ("Close the P3/E6 just note the omissions"): P3 and §E6 are closed on these results, with the omissions noted in each result (P3: no comparison with an external official CME settlement table; §E6: no comparison with an independent per-trade source or the 1-minute bar volume). `TickConfig.sizeOutputsVerified` stays `false`. Measured shares are written as 0–1 fractions. No prices are recorded.

# How to use this sheet

- **Setup:** MultiCharts .NET with dxFeed data (QuoteManager), IBKR as **broker only**, continuous **unadjusted** `@ES`, Portfolio Trader (PT).
- **Sources:** `specs/missing-functionality-specs.md` (MFS), `missing-functionality-review-analyst1.md` (A1), `m-port-spec.md` (M-PORT, §9 = P5b L1–L9), `phase3-specs.md` (P3S), `phase3-review-analyst2.md` (A2R), `trading-idea-catalogue.md` (CAT), and the repo.
- **Rev 2.7 §E references.** The specs cite "Rev 2.7 §E1/E2/E5/E6/E8" from `reviews/analyst-base-class-spec.md`. That file is **not in this workspace**, so the §E labels below come from how MFS and CAT quote them.
- **UI paths.** Paths marked **[MC wiki]** were checked against multicharts.com / the MC wiki on 2026-10-22. Paths marked **(confirm in your MC version)** could not be verified there, so only the goal is given.
- **Run IDs.** Before you start, set `TraceLevel = Journal` on any probe strategy. The CS-1 log goes to `%LOCALAPPDATA%\MCSignalLogs\MCSignal<stamp>-<pid>.csv` (fallback: `%TEMP%`), per `_CustomSignal.Strategy.CS` l.75–88. The trade journal goes to `MCJournal_<runId>.csv`.
- **Facts already published by MC/dxFeed** (MC wiki *DxFeed* page): up to **2 years of tick data**, **9 years of minute bars** and **40 years of daily bars**. Example given: NQ minute data from **17 Jun 2016**, tick data from **1 Jul 2024**. Futures are **not back-adjusted**. Ask/Bid history exists **only at tick level**. An MC forum reply (MC staff, quoting dxFeed) says equity-index continuous rolls follow the **CME Equity Index Roll Dates**. Checks 4 and 8 confirm these numbers on your own account; they are not re-derived here.

---

# Check 1: dxFeed trade sizes, aggregated or per trade (Rev 2.7 §E6)

**Purpose / unblocks.** Turns on the M-TICK size outputs (`TickConfig.sizeOutputsVerified`, `_TickStream.Function.CS` l.25, now `false`). Ideas parked on this flag: the large-print / trade-size ideas at CAT l.1379–1384, the A2-38 trade-size entropy (CAT l.2371) and the "big trade" arm (CAT l.3527). CAT l.1383 warns that if CME prints arrive aggregated per aggressor order, "large trades" are not institutional fills.

**Steps**

1. Pick a liquid RTH minute (for example 09:30:00–09:31:00 ET) on a recent day inside the tick window. Use the **front contract** (for example `ESZ26` in dxFeed naming, see Check 3), not `@ES`, so that no roll logic is involved.
2. Open a **1-tick chart** of that symbol from dxFeed. [MC wiki: *File → New → Chart Window*, Settings tab → Resolution.]
3. Export or read the ticks for that minute: time, price, size. The ways to do this are the Data Window or the QuoteManager *Edit Data* / export feature (**confirm in your MC version**), or a 10-line `_TickStream` journal run with `TickConfig.enabled = true` (the DataLoader 1-tick Trade request, CS l.794 prints `TICK DataLoader 1-tick Trade request …`).
4. Pull the same minute from an independent per-trade source if you have one (CME DataMine/MDP 3.0 time & sales, or an IBKR TWS Time & Sales window). IB's tape is itself sampled, so treat it only as a sanity check.
5. Compare: (a) the number of prints, (b) Σ size, and (c) whether there are runs of consecutive prints at the same timestamp and price (per-fill delivery) or single prints whose size equals the sum of such a run (aggregated per aggressor order / match event).
6. Also compare Σ tick size in the minute with the 1-min bar volume from dxFeed.

**Record.** Symbol, minute, dxFeed print count, Σ size, the max print, the % of prints with an identical timestamp+price neighbour, the reference count and Σ size, and the bar volume.

**Pass / fail.**

- **Pass (per trade):** dxFeed print count is within ±5% of a per-fill reference, Σ size equals bar volume, and same-timestamp runs are visible.
- **Pass (aggregated, documented):** dxFeed Σ size is right but the prints are clearly one per match event. In that case the flag stays off for "institutional size" ideas, but a size histogram labelled *per-event* is allowed.
- **Fail:** Σ size ≠ bar volume, or the result can't be determined.

**If it fails.** Keep `sizeOutputsVerified = false`. The size-based ideas stay **Parked** (CAT l.1384). Counts and timing outputs remain usable (MFS §M-TICK gate). Ask MC/dxFeed support which delivery dxFeed uses for CME `TimeAndSale` into MC.

**Result (2026-12-21, Analyst, EttienneMiniPC, Offline): per-fill delivery supported; independent per-trade reference not compared. Closed 2026-12-21 by Ettienne, with that omission noted.** Scratch probe in the `_Test30` slot, `@ES` 1-tick, `2024-12-10 09:35 ET`, output `TickE6_probe.csv`, run `68d1233c`.

- 3,746 prints (5,319 contracts) in the minute. Timestamp resolution 1 ms; share of prints with a sub-second stamp 1.0.
- Share of prints that share the previous print's 1 ms timestamp: 0.826. Longest run of consecutive prints on one timestamp: 57. Longest run on one timestamp with the same size: 23.
- Reading: long runs of separate prints inside the same millisecond are what per-fill delivery looks like, not one print per match event. The run used `@ES` and did not compare against an independent per-trade source or the 1-minute bar volume (steps 4–6), so the ±5% count check of the pass rule is not done. **Closed 2026-12-21 by Ettienne** ("Close the P3/E6 just note the omissions"), with this omission noted: the prints were not cross-checked against an independent per-trade source or the 1-minute bar volume. Closing §E6 does not verify the size outputs: `TickConfig.sizeOutputsVerified` stays `false` and the size-based ideas stay parked unless Ettienne separately decides otherwise.

---

# Check 2: Bar Magnifier and Volume Delta on `@ES`

**Purpose / unblocks.** (a) **Bar Magnifier.** The CAT honest-simulation rule needs 1-tick magnifier inside W-T and 1-minute before it (CAT l.109, l.3954). The MC wiki *Custom Futures* page says Bar Magnifier is **not available for Custom Futures**. `@ES` from dxFeed is a native continuous symbol, not an MC Custom Future, but this still has to be confirmed. (b) **Volume Delta.** This is the MC-BidAsk FlowQuality tier (CAT l.164; `_VolumeProfileFuturesBase` `McBidAskChartType = ChartType.FootPrint`, l.606; Check 9a showed the MC `ChartType` enum has no `VolumeDelta` member) and the P-BA probes (P3S S1).

**Steps: Bar Magnifier** [MC wiki *Bar Magnifier*]

1. Make an `@ES` 5-min chart (dxFeed) with any strategy applied, for example `_Simple` or a probe.
2. Right-click the chart → **Format Signals** → Signals tab → **Properties** → **Backtesting** tab → *Backtesting Precision* → tick **Use Bar Magnifier**.
3. Run it twice: once with **Tick = 1** over a range inside the tick window (after ~Jul 2024), once with **Intra-day = 1 minute** over a range before it.
4. Compare the trade list (Strategy Performance Report) with a run where magnifier is off. Check whether MC shows any warning or greys out the option.
5. The wiki notes that where tick data does not cover the range, ticks are **emulated from OHLC**. Record whether the earliest magnified fills fall before the tick window.

**Steps: Volume Delta** [MC wiki *Volume Delta*]

1. Open a new `@ES` 1-min chart → Format Instrument → **Settings** tab → enable **Show Delta** → Delta Type **Volume Delta**.
2. Set **Breakdown by = Ask Traded vs Bid Traded** and **Build from = Ticks**. Per the wiki, this makes MC request historical tick ask and bid data for the whole chart range.
3. Load 5 sessions inside the tick window. Then load 1 session before Jul 2024 and note what is shown (blank, error, or fallback).
4. Repeat with Breakdown = Up Ticks vs Down Ticks, as a contrast.

**Record.** Magnifier: is the option enabled on `@ES` (Y/N), are the trade lists different (Y/N, count of differing fills), any warning text. Volume Delta: does it render (Y/N), the first date with a non-empty ask/bid split, the build time, and any message.

**Pass / fail.**

- **Pass:** magnifier is selectable and changes fills on `@ES` at both 1-tick and 1-minute settings. Volume Delta (Ask/Bid) renders on `@ES` inside the tick window.
- **Fail:** either is unavailable on `@ES`, or Volume Delta is empty inside the window.

**If it fails.** Magnifier: run backtests on the individual contract (`ESZ26`, etc.) for fill checks, or use a fine-resolution Data1 as MFS §8 item 4 already says for PT. **Label every run** with the precision used (CAT l.3954). Volume Delta: keep `FlowCfg.McBidAsk = Off`, so the tier falls back to Quote (our Lee–Ready) / TickRule (CAT l.164). Note: **Bar Magnifier and IOG are unavailable in Portfolio Trader** regardless (M-PORT §4.4, §10). That comes from the MC wiki *Chart vs Portfolio Backtesting* as cited by M-PORT. This check is for chart backtests only.

---

# Check 3: exact dxFeed symbol names (Rev 2.7 §E1)

**Purpose / unblocks.** Fixes `@ES` / `@NQ` / `@MES` and individual-contract names for QuoteManager, XMKT legs (NQ, VIX, ZN, CL, GC need the right bundles, CAT l.89, MFS §M-XMKT 6), the `RollDates` table, and the **Symbol Mapping** in Check 8. The MC wiki *Symbol Guide* has **no dxFeed column**, so it must be read off your install.

**Steps** [MC wiki *How to Add Symbols*]

1. QuoteManager → **Instrument → Add Symbol → From Data Source** → choose dxFeed → **Future** tab.
2. Look up `ES`. Record each name exactly as shown: the continuous symbol (expected `@ES`) and individual contracts (for example `ESZ26` or `ESZ6`; dxFeed's own feed uses forms such as `/ESZ25:XCME`, per the MC forum).
3. Repeat for `NQ`, `MES`, `MNQ`, `YM`, `RTY`, `CL`, `GC`, `ZN`, `VX`/VIX, plus any XMKT leg you plan to use. Note which ones return nothing (a missing bundle).
4. For each, open the symbol's properties in QuoteManager (Edit Symbol, **confirm in your MC version**) and record: exchange, **category** (the exact text, needed for P-R1), price scale / min move, big point value, currency, and **session template** (expect a 24h CME Globex template, Rev 2.7 §E5, CAT l.87).
5. Do the same lookup on the **Interactive Brokers** data source (the MC wiki says the IB connection is needed to add broker symbols even when it is not used for data). Record the IB names (wiki format: `ESZ6`, root + month + 1-digit year).

**Record.** A table: root | dxFeed continuous | dxFeed contract example | exchange | category | BPV | min move | currency | session template | IB contract name.

**Pass / fail.**

- **Pass:** every symbol the catalogue needs resolves on dxFeed, with USD currency and a 24h Globex template for ES/NQ.
- **Fail:** a symbol is missing, or ES/NQ have an RTH-only template.

**If it fails.** Missing symbol: mark the ideas that use it gated (bundle needed, §E1). Wrong template: assign the CME 24h template in QuoteManager before running ETH ideas (TS-01, PS-24, TS-06, A2-04, TS-02, TS-05, VW-07 per CAT l.87).

---

# Check 4: how far back tick data goes (Rev 2.7 §E2, P-BA3)

**Purpose / unblocks.** Sets W-T (tick window ≈ 500 sessions, CAT l.1269, l.1379: "Jul 2024 → Oct 2026") and confirms the per-symbol W-M start (CAT l.75, l.99). Also sizes the M-TICK `historyTicks` request and the P-BA3 "history depth on dxFeed" question.

**Steps**

1. `@ES` **1-tick** chart. Format Instrument → Settings → set the data range far back (for example "from 2023-01-01"; the exact range control: **confirm in your MC version**). Let it load.
2. Record the **first tick timestamp** shown. Repeat with *Ask* and *Bid* fields if you can choose the field (the dxFeed page says Ask/Bid history exists only at tick level).
3. Repeat on a **1-min** chart from 2014 and record the first minute bar. Repeat on **daily** from 1985.
4. Repeat steps 1–3 for `ESZ26` (individual contract) and for `@NQ`, `@MES`.
5. Optional (P-BA3): run a strategy with `FlowCfg.McBidAsk = Prefer` on `_VolumeProfileFuturesBase` and read the journal line `OF McBidAsk loaded bars(n) first(...) last(...)` (l.736).

**Record.** Per symbol: first tick (trade), first tick (bid/ask), first 1-min bar, first daily bar, and the `OF McBidAsk first(...)` date.

**Pass / fail.**

- **Pass:** first ES tick ≤ 2024-07-01 (± a few days), consistent with the dxFeed page, and the W-T start in CAT holds.
- **Fail:** the tick history starts later, or it starts at a rolling "now − 2 years" (expected; record the date).

**If it fails / differs.** Move the W-T start to the measured date. Re-split 250/125/125 (CAT l.38). Shorten the holdout as CAT §2.0.1 requires. Note that the window **slides**: re-measure it before each W-T run.

---

# Check 5: are daily closes settlement or last trade? (Probe P3)

**Purpose / unblocks.** P3 is open (MFS l.257, l.296; P3S l.562). Until it closes, the code journals `DAILY closeBasis=Bar (P3 unverified)` (CS l.637). Affects M-DAILY when it uses a daily Data n stream: HV, ROC1, LBR, GapPct, TSMOM and prev close. A1 §5.5 says to compare against CME settlement for 5 sessions.

**Steps**

1. `@ES` **daily** chart (dxFeed), 24h template. Read the Close of the last **5 complete sessions** (Data Window or the hover tooltip).
2. On a 1-min `@ES` chart, record the last close for the same days at **16:00 ET** (RTH close), **16:15 ET** (CME ES daily settlement is based on trading around 15:14:30–15:15:00 CT = 16:14:30–16:15:00 ET; confirm on cmegroup.com), and **17:00 ET** (Globex session end).
3. Get the official CME **settlement price** for the front ES contract for those 5 days (CME Group website → E-mini S&P 500 → Settlements).
4. Compare each daily close with the settlement price, the 16:00 ET last, the 16:15 ET last and the 17:00 ET last.

**Record.** Per day: dxFeed daily close | CME settle | 16:00 ET last | 16:15 ET last | 17:00 ET last | which one matches.

**Pass / fail.**

- **Settlement:** the daily close equals the CME settle on 5/5 days.
- **Last trade:** it equals one of the last-trade prices on 5/5 days. Note which one.
- **Mixed / none:** inconclusive. Treat as a fail.

**If it fails / is last trade.** Keep `closeBasis=Bar` and use the **Data1-aggregate RTH close** path (P3S l.561: close of the last bar stamped ≤ 16:00 ET or the early close) for every daily statistic, instead of the daily stream. If it is settlement: record "P3 = settlement" in MFS §9 and keep the daily stream. Either way, update the journal label.

**Result (2026-12-21, Analyst, EttienneMiniPC, Offline): the daily close tracks the 16:00 ET (15:00 CT) close; official CME settlement not compared. Closed 2026-12-21 by Ettienne, with that omission noted.** Scratch probe in the `_Test30` slot, `@ES` 1-minute (Data1) + `@ES` Daily on the 24h template (Data2), sessions `2024-12-09`..`2024-12-13`, output `DailyP3_probe.csv`, run `b7c5adbc`. Differences are in ticks (daily close − 1-minute close).

| Session | Daily bar stamp (Exchange) | vs 16:00 ET | vs 16:15 ET | vs 17:00 ET |
|---|---|---|---|---|
| 2024-12-09 | 16:00 | 0 | +17 | +10 |
| 2024-12-10 | 16:00 | −6 | −23 | −26 |
| 2024-12-11 | 16:00 | +2 | +18 | +22 |
| 2024-12-12 | 16:00 | +4 | +15 | +8 |
| 2024-12-13 (ESZ24 → ESH25 roll) | 16:00 | +280 | +303 | +298 |

- All 5 daily bars are stamped 16:00 Exchange time.
- On the four non-roll sessions the daily close is within 6 ticks of the 16:00 ET 1-minute close and further from the 16:15 and 17:00 closes, so it behaves like the 16:00 ET close, not the 17:00 Globex end. The +280-tick gap on 2024-12-13 falls on the ESZ24 → ESH25 roll day.
- The official CME settlement (step 3) was not compared, and the daily close equals the 16:00 close exactly on only 1 of 5 days, so P3 does not meet the 5/5 rule above on its own. **Closed 2026-12-21 by Ettienne** ("Close the P3/E6 just note the omissions"), with this omission noted: the daily closes were not cross-checked against an external official CME settlement table. Recorded as "closed: tracks the 16:00 ET close, settlement not compared". This PR changes docs only, so the code still journals `DAILY closeBasis=Bar (P3 unverified)` until a code change updates the label.

---

# Check 6: run `_MtfProbe` (Probe P2 / VPB-8)

**Purpose / unblocks.** P2 gates the VP-3 HTF ladder and S5 readings (P3S l.898), `HtfClosed` usage, the A2R alignment rule ("(t−5, t] end-stamped", A2R l.63), and the PA Data2 trace (MFS l.168).

**What the probe does** (`_MtfProbe.Strategy.CS`). It places no orders and sets `HtfStreams = {2}`. At `TraceLevel ≥ Info` it writes:

- **Once:** `P2 start iog(..) maxBarsBack(..) d1(name type size) d2(...) d2.Close[MaxBarsBack]=... d1cb(..) d2cb(..)`
- **Every CalcBar:** `P2 call(n) same(k) d1[time status c= cb=] d2[time status o= h= l= c= v= cb=] closedIdx(i) closed[time c=] mapped(i time) realTime(..)`

**Prerequisite.** Realtime-History Matching (RHM) **on**: Format Signals > Signals tab > Properties > Backtesting > Realtime-History Matching (MC wiki; on by default; **VERIFY** the tab in your MC version). No MC .NET member reads it, so check it by hand. Data1 and Data2 on the **same** session template; a Journal Warning `MTF Data2 session template differs from Data1` means they are not (MC-1439).

**Run sheet.** The header of `_MtfProbe.Strategy.CS` now holds the run sheet (4 runs: R1/R2 any time, R3/R4 live; Data2 = 60-min; data ranges, extracts and PASS rules for (a)-(e)). It supersedes steps 1-4 below.

**Steps**

1. Chart: Data1 = `@ES` 1-min, Data2 = `@ES` 15-min (second run: 60-min). Same symbol, both on the 24h Globex template. Adding a second data series: Insert → Instrument (**confirm in your MC version**).
2. Compile `_MtfProbe` in the PowerLanguage .NET Editor and insert it as a signal. Set **TraceLevel = Info**.
3. Runs: (a) backtest, IOG **off**, magnifier off; (b) backtest, IOG **on** (Strategy Properties → General tab, Intra-bar Order Generation: **confirm in your MC version**); (c) backtest with Bar Magnifier 1-tick (Check 2 path); (d) Data Playback over the same day; (e) live for ≥ 30 minutes around a 15-min boundary.
4. Use a window that includes 09:30, 10:00, 16:00–16:15 ET, the 17:00 halt, and one roll day.
5. Open the `MCSignal*.csv` log.

**What to read off it**

| Question (MFS P2) | Where in the log | Expected |
|---|---|---|
| (a) forming Data2 values/Status intrabar | `d2[... status]` on 1-min calls between 15-min closes | the Data2 status is not "closed" mid-bar; `closed[...]` stays on the last closed HTF bar |
| (b) are bar times **end** stamps? | the `d1` call stamped 10:00:00: does `closed[10:00:00]` appear on that same call? | yes means end stamps (the 10:00 HTF bar is usable on the 10:00 1-min bar) |
| (c) ordering at a shared timestamp | number of calls with the same `d1` time; d2 status change before/after | one call or two; record which |
| (d) PG p54 "last calc before Data1 Open is valid" | IOG-off run: count calls per Data1 bar | entries decided on a Data2-only calc are overridden |
| (e) per-series MaxBarsBack | `P2 start ... d2.Close[MaxBarsBack]=` | a value means Data2 has ≥ MBB bars; `<Exception>` means it does not |
| identical across modes | diff `closed[...]` / `mapped(...)` between runs a–e | identical mapping in backtest, playback and live |

**Record.** The 6 answers above and the run files (name + run).

**Result (2026-11-02, RHM on, @ES 1m + 60m).** Runs R1 `8356ba60`, R2 `05c8e4d9`, R3 `c003d107`, R4 `aa78186a`, live between marks `63e2d28d`. (a) On history and between marks `d2[0]` is the last closed bar (frozen, Status None); in live IOG on, during the Data1 bar ending with Data2, `d2[0]` is the forming bar (Status Inside, Time equal to Data1). (b) End stamps PASS. (c) History: one call with both Close; live IOG off: two calls (k=1 d1 Close / d2 Inside, k=2 d1 None / d2 Close), a backtest/live difference. (d) Holds as far as the probe shows; it sends no orders. (e) Per-series MaxBarsBack PASS. The old `closedIdx` rule (Close ? 0 : 1) was one bar stale for 59 of 60 minutes; it is replaced by the closed rule (Close, or None with Time <= Data1 time). Details: `missing-functionality-specs.md` §3.

**Pass / fail.**

- **Pass:** end stamps confirmed, `closedIdx` never points at a forming bar, and the mapping is identical across a–e.
- **Fail:** any mismatch across modes, or a forming HTF bar being read as closed.

**If it fails.** Keep `HtfClosed()` in all code (already the rule). Disable the VP-3 HTF ladder and S5 readings until fixed. Report the exact divergent lines. If the stamps are **start** stamps, shift the A2R (t−5, t] alignment and re-run the VPB-8 acceptance (MFS l.168).

---

# Check 7: Portfolio Trader checks P5b L1–L9 (M-PORT §9)

**Purpose / unblocks.** `_PortfolioRiskManager` and the M-PORT sizing, throttles and kill switches (M-PORT §5). All PF ideas wait on these (§8 step 5).

**Common setup** [MC wiki *Portfolio Settings*, *Understanding Portfolio Trader*]

- PT portfolio with 2 strategies: `@ES` and `@NQ`, 1-min, both dxFeed.
- The MM signal goes in **Portfolio Settings** tab → *Money management signal* → **Select**. The MC wiki states that the PMM signal is calculated **after all strategy signals** on every step and "always calculated on the first instrument".
- Set Exposure / Max % Capital at Risk per Position high (for example 100% / 100%), so that MC's own Money & Risk layer does not cut orders during the test.
- Use backtest first. For L6 and L9, use real time on an **IBKR paper** profile.
- **Note:** some L-tests need small throw-away test signals (the "always arm" publisher, an "allow index 0 on odd bars" MM). They are **not in the repo**. Write them as `_Test*` variants before the sitting.

| # | Question | Exact steps | Record | Pass | If it fails |
|---|---|---|---|---|---|
| L1 | MM runs after all strategies and before order sending in the **same** step | Both strategies send `buy next bar market` every bar. Test MM: deny-all, then `PortfolioStrategies[0].AllowEntries = true` only on odd bars. Backtest 1 session. | Fill times per strategy vs bar parity | index 0 fills only on bars after odd bars, index 1 never fills | MM changes lag one step: move all gating one bar earlier (publish `pm.riskNew` a bar ahead) and revise §4.5 |
| L2 | Default `EntryContracts = 0` overrides code size | Strategy codes 3 contracts; Strategy Properties size 1. Runs: (a) no MM, (b) MM leaves 0, (c) MM sets −1. | Trade size in each run | (b) = 1 (properties size), (c) = 3 | Either way, set `EntryContracts` explicitly every calc (spec rule); record the actual default |
| L3 | `ForceClosePosition()` timing; works with `AllowExits = false`? | Open a position, call `ForceClosePosition()` on bar T; repeat with `AllowExits=false` | Exit fill bar/price vs T close / T+1 open | Fill at T+1 open (spec assumption) and close works with AllowExits=false | Update §6 timing; if blocked by AllowExits=false, never set it (already the rule) |
| L4 | `Paused = true` blocks exits/stops? still calculates/publishes? | **Backtest only.** Open a position with a stop, set `Paused=true`, let price cross the stop | Stop filled? `pm.stamp` still updates? | Documented either way (spec assumes it blocks exits) | Keep "flatten first, pause when flat" (§5.4.4) |
| L5 | How a .NET MM signal is designated; does it need a data series? | Apply `_PortfolioRiskManager` via Portfolio Settings → Money management signal → Select | Does it appear in the list? any error/attribute needed? | Selectable and runs | Find the required base/attribute in the PowerLanguage .NET help (PortfolioSignalObject docs) and report back |
| L6 | `IPortfolioData` object sharing: same AppDomain in backtest **and** auto-trading; persistence across restarts | Publisher writes a counter object; MM reads the reference. Run in backtest, then in real-time PT on IBKR paper; restart PT | MM sees same object (Y/N) per mode; value after restart | Shared in both modes; reset on restart (assumed) | Fall back to scalar values only; if not shared live, M-PORT is backtest-only until solved |
| L7 | Mixed resolutions: MM runs on every step of any strategy? | Portfolio: `@ES` 1m + `@CL` 5m. The MM journals each call time and each `pm.stamp` | MM call times vs 1m/5m bar times | MM fires on every 1m step; CL stamp lags as expected | Apply the stale rule (`staleBars`) per strategy resolution |
| L8 | `PortfolioCurrency` and `StrategyCurrencyCode` for dxFeed CME symbols | Print both once in MM StartCalc | Values | Both USD | The MM refuses to size (spec rule); fix the symbol currency in QuoteManager |
| L9 | IBKR symbol-mapping roll in PT live/paper | **See Check 8.** | — | — | — |

**Results (2026-11-10, MC .NET64 16.0, Analyst, EttienneMiniPC).** Backtest unless noted.

- **L1 pass.** No extra lag. `AllowEntries` on an odd MM bar affects that step. The fill is still the next bar's open because the order is `buy next bar market`.
- **L2 corrected.** In the MM, the value read before any write is **−1** (coded size). `@ES` filled 3. `@NQ` filled 2; that 2 is recorded as a Portfolio Trader capital/exposure cut, not as `EntryContracts`. **Writing 0 blocks every entry.** The old pass line "(b) = 1 (properties size)" is withdrawn.
- **L3 corrected.** `ForceClosePosition` fills at the **close of bar T**, not the T+1 open. `AllowExits=false` does **not** block the force-close.
- **L4 verified.** `Paused=true` blocks all fills, including a protective stop price has crossed; the position stayed long. Calculation and stamps continue. One `stampAdvancing(False)` at 2024-11-17 23:57. Backtest only.
- **L5 pass.** `_PortfolioRiskManager` is in the Money management signal list and runs. No extra attribute was required.
- **L6 backtest pass.** `sameRef True` on all 5,420 lines. **Live paper run and restart persistence still pending.**
- **L7 accepted** on `@ES` 1-minute + `@NQ` 5-minute (Check7 L7.pws, two strategies). The MM steps with the faster strategy. **`@CL` is unusable for this check:** dxFeed returned 0 minute bars for Nov 2024, and mixing time zones fails when the portfolio is on Exchange time zone. That is a known MultiCharts limitation, not an MM bug.
- **L8 pass.** `PortfolioCurrency` and `StrategyCurrencyCode` are USD.
- **L9 backtest detector only.** `_TestCheck7Roll` fired at **2024-12-16 00:00**, not at the Sunday 18:00 ET session open. Table-only did not set `m_rollGlobexKey` (that flag required Series), so the roll date was matched to the calendar `tradingDayKey`, and 00:00 is the first bar of that date on an Exchange-time chart. **Follow-up:** Table on an intraday futures chart now uses the same Globex re-key as Series when `tradingDayKey` is the calendar date. `_A2_63_RegimeGate` and `_DvpEngineTest` already key days with the Globex date (`tradingDayKey` override), so `calendarKeyed` is false and their roll bar does not move. G0 is Series, so its key does not move. **Live L9 across the Dec 2026 ES roll is still pending.** The IBKR `@ES` remap (ESZ6 → ESH7) stays manual.

---

# Check 8: contract roll on an IBKR paper account (L9, Rev 2.7 §E8, MFS §0.3)

**Purpose / unblocks.** Live readiness. `@ES` is not tradable at IB and must be mapped to the front contract (MC wiki *How to Set Up Symbol Mapping*: "@ES should be mapped to the currently traded contract, e.g. … ESZ26"). M-PORT §7 requires a re-map at **each roll** (the Thursday before the 3rd Friday of Mar/Jun/Sep/Dec, the CME equity roll date). It also confirms that the code-side roll handling fires on the dxFeed splice day.

**Code-side roll handling to verify.** `_CustomSignal`: `RollDetection` (Off by default), `RollGapTicks = 8`, `RollDates` table (CS l.1232–1264). `_RollDetector`: a roll is (a) a new trading day opening ≥ `gapTicks`×tick from the prior close, on days 1–21 of Mar/Jun/Sep/Dec, or (b) a date in `RollDates`, or (c) a change in `Bars.Info.Name`. On a roll: AVWAP anchors are **invalidated** (`AV invalidated (roll)`), PA `OnRoll` runs, `_DailyContext` removes the roll gap, the ATR splice TR is skipped, and pending entries are cancelled (MFS §0.3, M-PORT §7). P3S A-ROLL trace: journal shows `AV invalidated (roll)` and the PA OnRoll lines on both streams.

**Next window.** The ESZ26 → ESH27 roll. CME publishes the date on its *Equity Index Roll Dates* page. By the rule above it is expected to be **Thu 10 Dec 2026**; **confirm on cmegroup.com**, and confirm the day dxFeed's `@ES` switches (MC forum: dxFeed follows CME's recommendations).

**Steps**

1. **Before (by early Dec):** IBKR paper broker profile connected. [MC wiki *Interactive Brokers Broker Profile*: TWS/Gateway API enabled, Read-Only API off, socket port matched.]
2. **File → Broker Profiles → Symbol Mapping** [MC wiki]. Choose the IB profile in *Showed mapped symbols for*. Add the line Chart Symbol `@ES` (dxFeed) → Broker Symbol `ESZ6` (IB, added from the IB data source). Apply → OK. If the mapping is not saved, the wiki says to also add the reverse line.
3. Run the PT portfolio (or a single-chart strategy) in auto-trading on the paper account with `RollDetection = SeriesOrTable` and the 2025–26 `RollDates`, `TraceLevel = Journal`. Hold a 1-lot position into the roll window if you want to test the position-transfer procedure.
4. **On the dxFeed switch day:** watch the journal for the roll line, `AV invalidated (roll)`, PA OnRoll, and cancelled pendings. Note the session-open gap in ticks.
5. **Roll procedure (M-PORT §7 checklist):** stop auto-trading → flatten or roll the IB position manually in TWS → change the mapping to `ESH7` → verify PT/MC position = IB position for each strategy (do not assume MC syncs) → restart the portfolio.
6. Send one 1-lot paper test order after the restart and confirm it fills in **ESH7** in TWS.

**Record.** dxFeed switch date/time (ET) | CME roll date | `rollOn` fire bar (journal time) | gap in ticks vs `RollGapTicks` | journal lines seen | mapping change time | MC vs IB position before and after | test order contract | anything that went wrong.

**Pass / fail.**

- **Pass:** the detector fires on the dxFeed switch day (once only); the invalidation and OnRoll lines appear; no false roll fired on other days of Mar/Jun/Sep/Dec 1–21; post-roll orders go to ESH7; MC position = IB position.
- **Fail:** any order goes to the expired or wrong month, there are false or missed roll detections, or positions mismatch.

**If it fails.** Wrong-month order: set a calendar reminder for the remap 2 trading days before every CME roll date, and add a StartCalc assertion comparing the mapped contract with the expected front contract (new work). Missed or false detection: put the measured switch date into `RollDates` and use `Table` mode only; tune `RollGapTicks`. Position mismatch: keep a manual reconcile step and never let PT "sync" on its own.

---

# Check 9: P-BA4 and P-R1

## P-BA4: must the chart/request be in Ask/Bid-traded mode?

**Purpose / unblocks.** The MC-BidAsk tier ingestion (P3S S1 step 6). The code clones `Bars.Request` and sets `Resolution.ChartType` to `McBidAskChartType` (the MC enum, default `ChartType.FootPrint`; P-BA1 closed by Check 9a), then reads `Data2` / `RTData2` by reflection (P-BA2) (`_VolumeProfileFuturesBase` l.660–700). The PG says nothing about whether the Breakdown mode (Ask Traded vs Bid Traded) must be set on the chart (P3S l.517).

**Steps**

1. Strategy on `_VolumeProfileFuturesBase` with `FlowCfg.McBidAsk = Prefer` and `TraceLevel = Journal`, on an `@ES` 1-min chart inside the tick window. The probe used for Check 9a (commit `7015acd`, then in `_Test1`) is now `_McBidAskProbe.Strategy.CS` (class `_McBidAskProbe`), moved unchanged on 2026-11-12 (Ettienne, 08:08 ET: *"move the code in test 1 to a similar dedicated signal with proper names, test 6 and test 1 ported signals can be added to csproj"*).
2. Run A: chart Format Instrument → Settings → Show Delta → Volume Delta, **Breakdown = Ask Traded vs Bid Traded**, Build from Ticks (Check 2 path).
3. Run B: same, but **Breakdown = Up Ticks vs Down Ticks**.
4. Run C: Show Delta **off** (a regular chart).
5. For each run, read the journal: `OF McBidAsk loaded bars(..) first(..) last(..)`, the per-session `OF T9 session(..) signAgree(..) bars(..) mcCover(..)`, any `OF tier McBidAsk->… reason(..)` fall-back (it now names the `chartType(..)` used).

**Record.** Per run: bars loaded, first/last, mcCover %, signAgree %, fall-back reasons, chartType logged.

**Pass / fail.** P-BA4 is **answered** when runs A–C are compared:

- If C (and B) give the same mcCover and signAgree as A, the request is independent of chart mode.
- If only A gives data, the chart must be in Ask/Bid mode (as BCS asserts).

The check **fails** only if A also yields 0 bars. In that case also look at P-BA2 and try `McBidAskChartType = ChartType.CumulativeDelta`.

**If it fails.** Leave `McBidAsk = Off` and label the flow tier "Quote / TickRule". If chart mode is required, add a StartCalc assertion and a setup note: "Ask/Bid Volume Delta on Data1".

## P-R1: the enum value that identifies futures

**Purpose / unblocks.** The S4.4 warning "RollDetection is Off on a futures symbol" (CS l.1277–1278) compares `Bars.Info.Category.ToString() == "Future"`. The name is unverified, so the warning may be silent. The same category drives `TradingDayRoll = Auto` (CS l.1830).

**Steps**

1. Run any `_CustomSignal` strategy (for example `_MtfProbe`) on `@ES` with `TraceLevel ≥ Info`. The `RUN` line prints `category({info.Category})` (CS l.1619).
2. Read the exact text. Also check the `ESymbolCategory` members in the PowerLanguage .NET Editor's object browser or IntelliSense (**confirm in your MC version**).
3. Repeat on `ESZ26` (individual contract) to see whether it gives the same value.

**Record.** The `category(...)` text for `@ES` and `ESZ26`, and the full member list of `ESymbolCategory`.

**Pass / fail.**

- **Pass:** the text is exactly `Future`, so the warning works as coded.
- **Fail:** any other text (for example `Futures`).

**If it fails.** Replace the string test with the real enum member (`Bars.Info.Category == ESymbolCategory.<X>`) in CS l.1278 and in `autoTradingDay`, then rebuild.

**Result (typed-enums follow-up to #79).** Passed: the RUN lines of Ettienne's @ES runs (tests/RollTests/evroll-mode2-run-2026-10-30*.csv) print `category(Future)`. The roll warning and the Globex-key gate now test `Bars.Info.Category == ESymbolCategory.Future`. Still open: `autoTradingDay` tests the category text for `FOREX`/`CURRENCY`/`CRYPTO`; it stays string-based until a names dump confirms the `Forex` and `Crypto` members on this install.

---

# Check 10: M-PORT PR-C session/weekly throttles (#72, merged)

Portfolio Trader replay with two strategies, **ES + CL** (so their `pm.day` keys differ), under **RiskParity**, plus one repeat with `"sizing": "CodeSize"`. Read the MM journal (`PORT …` lines).

**Setup (test signal `_TestPortThrottle`, on main since #75).**

1. Import into the PowerLanguage .NET Editor, in this order, and compile: `_PortMM.Function.CS`, `_CustomSignal.Strategy.CS` and `_PortfolioRiskManager.Strategy.CS` (if not already there; `_TestPortThrottle` derives from `_CustomSignal`), then `_TestPortThrottle.Strategy.CS`, then `_TestPortThrottleMM.Strategy.CS`.
2. Create the folder `%USERPROFILE%\Documents\_TestPortThrottle\`. It holds two optional files: `signal.json` (signal mode) and `mm.json` (MM overrides, same keys as `samples/PortMmConfig.example.json`). A missing file means defaults.
3. Portfolio Trader: one portfolio, two strategies, each with **only** `_TestPortThrottle`: index 0 = `@ES` 5 min, index 1 = `@CL` 5 min (dxFeed), a few weeks of data including at least one Sunday-evening session. Strategy Properties size 1; Exposure / Max % capital at risk 100% / 100%.
4. Portfolio Settings → Money management signal → `_TestPortThrottleMM`.
5. The signal trades every closed 5-min bar while flat, in the direction of that bar (doji = no trade), with a 4-tick stop and a time exit after 6 bars, and arms every entry through `sizeForRisk` (`pm.R$`, `pm.day` published). Its Output lines start `THR #<symbol>` (`START` shows the mode and the settings file used).
6. Runs:
   - **Run 1, checks a and b:** `mm.json` = `{ "sizing": "RiskParity", "weeklyHalveR": -1, "weeklyObserveR": -2 }`, no `signal.json`. (Smaller thresholds so the weekly states trigger within days; a run with the defaults −3/−6 is optional.)
   - **Run 2, check c:** `mm.json` = `{ "sizing": "CodeSize", "weeklyHalveR": -1, "weeklyObserveR": -2 }`. To also reach ddSteps stage 1 quickly, add `"ddSteps": [ { "dd": 0.002, "mult": 0.5 }, { "dd": 0.004, "mult": 0.25 }, { "dd": 0.5, "mult": 0.0 } ]`.
   - **Run 3, check d:** `signal.json` = `{ "mode": "reverse" }`, `mm.json` as in run 1. While in a position held ≥ 2 bars, a bar against it sends the opposite entry (`THR … REVERSE long->short`). Expect `PORT Info: reversal _TestPortThrottle#<i> long->short allowed …` (or short->long) in the journal and the position to flip sign (the MM allows reversals since spec rev 2.5); a closed trade is recorded at the flip. If instead a `PORT Info: skip … in position` line appears, (d) fails.
   - Change a file, then recalculate the portfolio. Optional `signal.json` keys: `stopTicks` (default 4), `holdBars` (default 6).

- (a) **Session stop:** after 2 losing closes (R < −0.05) on one strategy, `PORT session stop` and then Info `skip … session stop` appear for **that strategy only**. The other strategy keeps entering. Entries resume on its next `pm.day`, and CL's new day does not clear ES's stop.
- (b) **Weekly halve and observe:** at week R ≤ −3, `PORT weekly halve` appears and EntryContracts is about half. At ≤ −6, `PORT weekly observe` and `skip … weekly observe` (PORT observe) appear. The **Sunday-evening ETH session does not reset early**: the state clears only at the first session of the next ISO week.
- (c) **CodeSize skip:** in the CodeSize run, with ddSteps stage 1 (0.5) or a weekly halve, entries log `skip … throttle under CodeSize` and no order is sent.
- (d) **Reversal:** the opposite entry while in position is allowed (`PORT Info: reversal <id>#<i> long->short allowed …`, spec §5.4 4c, rev 2.5) unless session stop / weekly observe / another gate skips it (Info skip line). The long→short flip records a closed trade (R counted toward 4a/4b/kill; the session-stop count increases). A same-direction add while in position stays refused.
- **Pass:** a–d as described. **Fail:** any missing journal line, a skip on the wrong strategy, or an early reset.

---

# Check 11: M-PORT PR-D risk profiles and advisory (#73, merged)

Portfolio Trader replay over at least 3 sessions with **ES + CL + GC**, run twice: once with `_PortfolioRiskManager` as the MM signal and once with `_PortfolioRiskManager_ScaledBook`, with no JSON file. Read the MM output (`PORT …` lines).

- (a) **RUN line:** it shows `signal(_PortfolioRiskManager)` with `config=ok` and `profile(Starter) … heatCap(0.015) clusterCap(0.0075) maxPositions(2)` in the first run, and `signal(_PortfolioRiskManager_ScaledBook)` with `config=ok` and `profile(ScaledBook) … heatCap(0.04) clusterCap(0.02) maxPositions(6)` in the second.
- (b) **Advisory:** exactly **one** `PORT advisory: uncorr=… uncorr03=… [ids] …` line per book day, and it says `not eligible` unless both counts are ≥ 3. With less than `rhoMinDays` of history it notes `ρ unknown`. The profile never changes during the run.
- (c) **Optional fallback:** point `ConfigPath` at a file with `"maxTradeRisk": 0.02`. The RUN line then shows `config=fallback` and the signal's own profile values.
- **Pass:** a–b (and c if run). **Fail:** wrong profile values, missing or repeated advisory lines, or `config=fallback` without a bad file.

---

# Check 12: M-PORT PR-E widened-stop arming, roundLots Warning, config=fallback (#78)

Check what PR-E #78 changed: arming uses the widened stop, roundLots never overrides a cap, and a `ConfigPath` with a missing file falls back. #78 is merged (81f82b5); run it on that build or later.

**Test code needed (not in the repo; write it first, like the L1–L7 signals).**

- **`_TestPortE` signal** (derives from `_CustomSignal`, `@ES` 5 min):
    - On each closed bar while flat, it goes long: entry = `Close`, structural stop = `Close` − 4 ticks, widened stop = `Close` − 6 ticks.
    - It sizes with `sizeForRisk(Bars, entry, stop, riskFraction, limits, widenedStop)` and sends `buy next bar market` for that qty.
    - It prints `PE ARM entry=` + entry + ` riskNew=` + `MyPortfolioData[_PortKeys.RiskNew]` right after `sizeForRisk`, and keeps that entry for the FILL line.
    - On the first closed bar in position, it prints `PE FILL close=` + `Close` + ` qty=` + `Math.Abs(StrategyInfo.MarketPosition)` (the filled qty) + ` riskOpen=` + `MyPortfolioData[_PortKeys.RiskOpen]` (read after `base.CalcBar()`).
    - Exit after 3 bars.
    - Inputs come from the code: `riskFraction` = 0.005, `limits` = `default(SizingLimits)` for (a); `riskFraction` = 0.1, `limits` = `{ maxQty = 150, roundLots = true }` and widened stop = `double.NaN` for (b). Without a widened stop, the off-PT 1% budget skip does not apply.
- **`_TestPortEMM` MM signal** (derives from `_PortfolioRiskManager`): `protected override string ConfigPath { get { return @"C:\nonexistent\m-port.json"; } }`.
- Import order: `_PortMM.Function.CS` → `_CustomSignal.Strategy.CS` → `_PortfolioRiskManager.Strategy.CS`, then the two test files.

**Runs and what to check**

- **(a) riskOpen at the fill uses the widened stop.**
    - Setup: Portfolio Trader, one strategy (`_TestPortE` on `@ES` 5 min, the (a) inputs), MM signal `_PortfolioRiskManager`.
    - Take `entry` from the `PE ARM` line and `Close_fill`, `fillQty` and `riskOpen` from the `PE FILL` line (ES: tick 0.25, $50 per point).
    - **Pass:** `riskOpen` = (`Close_fill` − (`entry` − 6 ticks)) × 50 × `fillQty`, i.e. measured to the widened stop. Example: entry 5000.00, `Close_fill` 5001.00, `fillQty` 10 ⇒ (5001.00 − 4998.50) × 50 × 10 = 1 250.
    - **Fail:** `riskOpen` = (`Close_fill` − (`entry` − 4 ticks)) × 50 × `fillQty`, the structural-stop version (pre-PR-E behaviour; (5001.00 − 4999.00) × 50 × 10 = 1 000 in the example).
    - Cross-check: when `Close_fill` = `entry`, `riskOpen` = `fillQty` × 6 × $12.50 (10 contracts ⇒ 750). Do not compare it with `riskNew` from ARM: that is the widened R$ × the strategy's ARM qty, and the MM's qty (starter default `sizing = RiskParity`, `_PortMM` L80) usually differs from it.
    - The 6-tick stop is a synthetic widened stop, chosen so the widened risk stays under the 1% budget (0.5% × 6/4 = 0.75%). It is not the 14-tick cost floor: widening 4 → 14 ticks gives 1.75% and the entry is denied.
    - If `Close_fill` ≤ `entry` − 6 ticks (or the fill price itself is at or below the widened stop), `riskOpen` is 0 (`_PortArm.RiskOpen` floors at 0). That run proves nothing, so rerun it.
- **(b) roundLots Warning.**
    - Setup: a chart (no PT needed) with `_TestPortE` and the (b) inputs, `TraceLevel` ≤ Warning. Choose the capital so the uncapped size is above 150: with 100 000 and a 4-tick ES stop, 0.1 gives about 200.
    - Expect in the CS-1 log: `sizeForRisk - roundLots ignored on {symbol}: maxQty qty(150) kept, roundLots would give qty(100)`, where {symbol} is `Bars.Info.Name`.
    - It must appear **once** for the run, even though the call repeats on every flat bar (deduped per instance per cap/capped/rounded). The traded qty stays 150.
    - **Fail:** the line repeats for the same values, the qty drops to 100, or there is no Warning.
- **(c) config=fallback with a missing file.**
    - Setup: as (a), but with MM signal `_TestPortEMM`.
    - Expect these MM output lines:
        - `PORT Warning: PortMmConfig: file not found 'C:\nonexistent\m-port.json'`
        - `PORT Warning: PortMmConfig: 'C:\nonexistent\m-port.json' not loaded, using code Config (config=fallback)`
    - The `PORT RUN` line shows `config=fallback` with the Starter values (`heatCap(0.015) clusterCap(0.0075) maxPositions(2)`).
    - The PT **Status** column ends in ` config=fallback`.
    - **Fail:** any of these missing, or a different profile.
- **Pass:** a–c as described.

---

# Check 7A: Portfolio Trader add legs A0–A8 (PR #118, m-port-add-legs-spec §9.2)

**Purpose / unblocks.** Native answers for the M-PORT add-legs spec (proposed rev 2.8): whether Portfolio Trader fills same-direction adds, how `EntryContracts` sizes them, `From Entry` exits, position fields after an add, reversal and force-close with adds open, and the R re-base / `ADD-BLOCKED` journal. Q9 in that spec.

**Setup (2026-11-11, MC .NET64 16.0, EttienneMiniPC, backtest only).**

- Scratch studies, not in the repo and never committed:
  - `_TestM118PortAdd` (strategy signal, `PortfolioSignalObject`, inputs `Test` = `ETestM118Check` A0–A8 and `Variant` = `ETestM118Variant` a/b);
  - `_TestM118MM` (money-management signal, inputs `TotalRiskCapPct`, `AddPolicy` = `ETestM118AddPolicy { Refuse, AllowWithinCap }`, `ClusterCapPct`).
  - Both append every Output line to `C:\Share\MultiCharts\TestM118\out\live.log`. Run logs are in `C:\Share\MultiCharts\TestM118\out\<run>.txt`.
- Portfolio `C:\Share\MultiCharts\Workspaces\Check7A M118 Backtest.pws`: `@ES` 1 min (index 0) + `@NQ` 1 min (index 1), dxFeed, data 2024-11-18 to 2024-11-22. The logged bars are 2024-11-17 18:00 ET to 2024-11-18 (Globex session).
- Exposure / Max % at risk 100 / 100, initial capital 10,000,000, trade size 1. Position limits "Allow up to 3 entry orders…", "when the order is generated by a different entry order", unless the A1 row says otherwise.
- MM for A1–A8: `AddPolicy = AllowWithinCap`, `TotalRiskCapPct = 10`, `ClusterCapPct = 0`.
- Step k = the strategy's bar step. Initial entry sent at k = 10 (fills at the 18:01 open), add sent at k = 20 (fills at the 18:11 open), T1 / reversal / force-close at k = 30.
- **What the scratch MM can prove.** The implementation build of `_PortfolioRiskManager` with `AddPolicy` does not exist yet.
  - A1–A7 test only MultiCharts behaviour, so their answers are final.
  - A0 is answered on the scratch MM; the real signal's `PORT config` line and its own saved portfolios still need a re-check on the implementation build.
  - A8 is a **proxy**: the scratch MM applies the spec §3a fill-detection rule and the §6 dedupe key to real PT fills. **Re-run A8 on the implementation build.**

**Position limits wording in the installed PT (N = 3, verbatim):**

- checkbox: *"Allow up to 3 entry orders in the same direction as the currently held position:"*
- radio 1: *"when the order is generated by a different entry order"*
- radio 2: *"regardless of the entry that generated the order"*

| # | Question | Run(s) | `@ES` | `@NQ` | Result |
|---|---|---|---|---|---|
| A0 | Enum Input shown with names; saved `TotalRiskCapPct` survives new Inputs; `AddPolicy` effective; optimizer sweep | A0-refuse, A0-allow | `TotalRiskCapPct(7)` kept after the stage-2 recompile; Refuse: `add refused (AddPolicy=Refuse)`, maxPos 1; AllowWithinCap: maxPos 2 | same | **Pass on the scratch MM** (named members Refuse / AllowWithinCap seen in the Format dialog by the operator). **Optimizer enum sweep not tried.** Re-check on the implementation build |
| A1 | Same-direction add in PT; option name | A1-1…A1-4 | maxPos 1 / 2 / 1 / 2 | 1 / 2 / 1 / 2 | **Pass.** Unchecked: no add. N = 3 + "different entry order": an add with its own order name (`M118LA1`) fills; a re-send of the **same** order name does not. "regardless of the entry…": the same-name add fills. A1-2.txt holds two runs; the last one counts (the first shows maxPos 1) |
| A2 | `EntryContracts > 0` on the add step sizes only the add | A2-a, A2-b | a: `FILL size(1->5) legs(M118LE:1, M118LA1:4)`; b: `size(1->9) legs(M118LE:1, M118LA1:4, M118LA2:4)` | same | **Pass.** The initial stays 1. A second entry on the same step also gets 4 (the one-pending-entry rule is needed) |
| A3 | A resting add stop takes the `EntryContracts` of the step that sent it | A3-a, A3-b | a: send 1 (2, unfillable), send 2 (3) → `FILL size(1->4)` qty 3; b: send 1 (2) → `size(1->3)` qty 2 | same | **Pass.** The fill quantity = the MM value on the sending step |
| A4 | T1 `From Entry` exit sells the named leg only | A4-a, A4-b | a: `FILL size(3->2) legs(M118LA1:1, M118LE:1) curClosed(M118LE:1->M118LX1:1)`; b: `legs(M118LE:2) curClosed(M118LA1:1->M118LX1A:1)` | same | **Pass.** Same as on charts |
| A5 | Position fields after an add, as the MM reads them | A5 | step 21: strategy `marketPosition(3) openLots(3) avg 5905.25`; MM `positionSide(1) openLots(3) avgEntryPrice(5905.25) pm.pos(3)` | step 21: avg 20571.6667 on both sides | **Pass.** No extra lag: the MM sees the add on the same step the strategy first sees it (62/62 MM steps equal the strategy values). avg = qty-weighted ((2 × 5904.5 + 5906.75) / 3) |
| A6 | Reversal with adds open | A6 | `FILL size(3->-1) prevPosClosed(M118LE:2->M118SE:2, M118LA1:1->M118SE:1)`; MM `pos(3->-1) reversal(True)` | same | **Pass.** One reversal closes both legs and opens short 1 |
| A7 | `ForceClosePosition` with adds open | A7 | `FORCECLOSE T step(30) 18:20 close(5907.75)`; both legs `Force Close` @ 5907.75 18:20; MM `RESULT flat(Y)` step 31 | T close 20585.75; legs closed @ 20585.75 18:20 (T+1 open was 20587) | **Pass.** All legs flat at the **close of bar T** (as L3). NQ separates T close from the T+1 open; on ES they were equal |
| A8 | R re-base and `ADD-BLOCKED` (proxy) | A8-a, A8-b | a: one `R rebase … 1R $200.00 -> $37.50 segR(prev) 0.38`, one `trade R … R(rebased) -0.63 R(original 1R) 0.19 segments 2 [0.38 @ $200.00, -1.00 @ $37.50]`; b: one `ADD-BLOCKED reason=ddStep mult=0.5 … leg=1/2` for 10 sends, no add fill | stopped out at step 12 before the add trigger in both runs (`R(original) -1.375`): **not exercised** | **Pass on ES as a proxy; re-run on the implementation build.** NQ not exercised |

**Observation (A8-a, not a fail; spec behaviour unchanged).**

- The ES add filled at 5906.75. The bar closed at 5905.75, and the spec's `px` is the close at the fill sample. The raised stop was 5905.5. So R1 = 1 tick × $50 × 3 = **$37.50**.
- The stop-out at 5905.5 was then −1.00 R1, and the trade's R(rebased) was **−0.63** although the trade made **+$37.50** (R(original) +0.19).
- That follows §3a as written: a raised stop close to the price makes the new 1R tiny. For Ettienne to look at; no rule was changed.

**Remaining.**

- A0: the optimizer sweep over `AddPolicy` (not tried).
- A0 and A8: re-run on the implementation build (the real `PORT config clusterCap=… source=…`, `R rebase`, `trade R` and `ADD-BLOCKED` lines; A8 with a ddSteps JSON override).
- A8: get an `@NQ` (or second `@ES`) trade that reaches the add.
- Cleanup of the scratch `_TestM118*` studies and files on the MiniPC, pending Ettienne's approval.

---

# Check GX-3: generic exit acceptance (PR #125, head 36f7c52)

**Purpose / unblocks.** Native answers for the GX implementation-build checks in `specs/generic-exit-manager-spec.md` §8.4 (A-E2, A-E4, A-E7, A-S) plus the Gate 0 and D9a pins, on the real `_GenericExit` and `_GX_00_TestHost`.

**Setup (2026-11-15, MultiCharts 17.0.30203, Analyst, backtest only, data through 2024-12-31).** Head `36f7c52` on `cursor/gx3-409e`. Dollar P&L and trade counts only; no prices.

| # | Question | Result |
|---|---|---|
| G0 | Gate 0 journals vs `153f41d9` | **Pass.** `MCJournal_83d9e87c` and `_01903e4e`, 0 diffs, 35110 lines |
| D9a | D9a events vs `bcca8d35` | **Pass.** `MCEvents_1ff61444` and `_650fe308`, 0 diffs, 182503 lines |
| A-E4 run 1 | Wrapper, PT | **Pass.** 67 trades, +$3,920 |
| A-E4 run 4 | Embedded, no wrapper | **Pass.** 70 trades, +$1,045. NQ fill-bar stops 12/29 (41%) at 12 ticks from the fill (NQ has no cost row, so the structural stop applies). ES 3/21 at the 14-tick floor |
| A-E4 runs 2a/2b | Deny-all vs the allow run | **Pass.** 362 trades, +$3,630, 0 diffs after the runId strip, 0 Force Close. Variant b `posSteps` = `denySteps` (ES 2273, NQ 437), `refFail` 0 |
| A-E4 run 3 | Wrapper listed first | **Pass.** One Error per instance, 0 GX exits |
| A-E4 R | `riskAtOpen` = \|fill − first gxStop\| × BPV × qty | **Pass.** ES 150/150, NQ 202/202, matching `R fill … actual $` |
| Flat-by | Exchange clock | **Pass.** ES `FLATBY` at 15:55 CT on 2024-11-18/20/21 on an Exchange chart, and at 16:55 ET on a Local chart. Entries after 15:55 were not flattened. SPY (ARCA, Local) had no false flattening. The positive stock trigger is covered by `ExitEngineTests` only |
| A-S E5 | Partials, 3 contracts, `T1ScalePct` 34 | **Pass.** 62 `PARTIAL` lines `closed=1 remaining=2`, max qty 3 |
| A-E2 | Fill-bar protection | **Pass.** Runs 1/2/3 = 5/3/0 `FILLBAR-STOP`, matching `barsHeld` 0 Stop Loss rows. Run 3 logs `FILLBAR-UNPROTECTED` once |
| A-E7 | Idx companions | **Pass.** Idx maps correct. `InitialStopIdx` 0 in the wrapper falls back to `AtrMultiple` per §4.1. Idx 9 gives `IDX-RANGE` |
| A-S E1 | Separate charts | **Pass.** 5m M5/12, 15m M15/8, 60m H1/6, daily D1/5 with the HoldOvernight warning |
| E8 | IOG | **Pass.** IOG disabled by attribute |

**Known, not fails.**

- SPY `entryRefFail` 652 in the scratch MM test. Deferred to the stock-portfolio tests.
- The `widened stop … ignored` Warning once per instance.

---

# Results table (fill in)

| # | Check | Date / time (ET) | Key measurement | Pass / Fail / Info | Action taken | Spec to update |
|---|---|---|---|---|---|---|
| 1 | dxFeed trade size per trade vs aggregated (§E6) | 2026-12-21 | `@ES` 1-tick, 2024-12-10 09:35 ET: 3,746 prints; 1 ms stamps; 0.826 share the previous print's timestamp; max same-timestamp run 57; run `68d1233c` | Closed by Ettienne 2026-12-21: per-fill supported; omission noted (no independent per-trade source or 1m bar-volume comparison) | `sizeOutputsVerified` stays false | CAT M-TICK, `TickConfig.sizeOutputsVerified` |
| 2a | Bar Magnifier on `@ES` | | | | | CAT §honest sim |
| 2b | Volume Delta (Ask/Bid) on `@ES` | | | | | CAT F-OF |
| 3 | dxFeed symbol names / categories / sessions (§E1, §E5) | | | | | MFS §M-XMKT, CAT |
| 4 | Tick / 1m / daily history start (§E2, P-BA3) | | | | | CAT W-T / W-M |
| 5 | Daily close = settlement or last (P3) | 2026-12-21 | `@ES` Daily 24h, 2024-12-09..13, stamped 16:00: vs 16:00 ET close 0, −6, +2, +4, +280 (roll day) ticks; vs 16:15 and 17:00 further off; run `b7c5adbc` | Closed by Ettienne 2026-12-21: tracks 16:00 ET close; omission noted (no external official CME settlement table comparison) | Code still journals `closeBasis=Bar (P3 unverified)` (docs only) | MFS §9 P3, P3S S2 |
| 6 | `_MtfProbe` (P2) answers a–e | | | | | MFS §3, P3S |
| 7-L1 | MM same-step effect | | | | | M-PORT §4.5 |
| 7-L2 | EntryContracts default | | | | | M-PORT §5.3 |
| 7-L3 | ForceClosePosition timing | | | | | M-PORT §6 |
| 7-L4 | Paused blocks exits? | | | | | M-PORT §6 |
| 7-L5 | .NET MM designation | | | | | M-PORT §5 |
| 7-L6 | IPortfolioData sharing / persistence | | | | | M-PORT §2.4 |
| 7-L7 | Mixed resolutions | | | | | M-PORT §4.6 |
| 7-L8 | Currency codes | | | | | M-PORT §1 |
| 7-L9 / 8 | IBKR paper roll + roll detector | | | | | M-PORT §7, MFS §0.3 |
| 9a | P-BA4 chart mode | | | | | P3S S1 |
| 9b | P-R1 futures category text | | | | | CS l.1278 |
| 10 | PR-C throttles: session stop, halve/observe (no Sunday reset), CodeSize skip, reversal | | | | | M-PORT §5.4 4a/4b, T-P13 |
| 11 | PR-D profiles: RUN line signal / config=ok / profile, one PORT advisory per day | | | | | M-PORT §5.1/§5.1a |
| 12 | PR-E #78: riskOpen at the fill on the widened stop, roundLots Warning once, config=fallback on a missing file | | | | | M-PORT §3, §5.1, §5.4 skip logging, T-P24/T-P26/T-P27 |
| 7A-A0 | Add legs: enum Input, saved TotalRiskCapPct, sweep | 2026-11-11 | TotalRiskCapPct 7 kept; Refuse 1 / Allow 2 | Pass (scratch); sweep not tried | Re-check on implementation build | add-legs §7, §9.2 |
| 7A-A1 | Add legs: same-direction add, Position limits option | 2026-11-11 | 1 / 2 / 1 / 2 | Pass | Option wording recorded | add-legs §4 |
| 7A-A2 | Add legs: EntryContracts on the add step | 2026-11-11 | 1→5; 1→9 with a second entry | Pass | — | add-legs §4 |
| 7A-A3 | Add legs: resting add stop sizing | 2026-11-11 | qty 3 (a), 2 (b) | Pass | — | add-legs §4 |
| 7A-A4 | Add legs: From Entry T1 | 2026-11-11 | 3→2, named leg only | Pass | — | add-legs §5 |
| 7A-A5 | Add legs: position fields after an add | 2026-11-11 | no lag; avg qty-weighted | Pass | — | add-legs §3a |
| 7A-A6 | Add legs: reversal with adds | 2026-11-11 | 3→−1, both legs closed | Pass | — | add-legs §5 |
| 7A-A7 | Add legs: ForceClosePosition with adds | 2026-11-11 | flat at T close | Pass | — | add-legs §5 (kill / daily flatten) |
| 7A-A8 | Add legs: R re-base / ADD-BLOCKED (proxy) | 2026-11-11 | ES 1 rebase + 1 trade R; 1 Warning / 10 sends | Pass (proxy, ES only) | Re-run on implementation build | add-legs §3a, §6 |
| GX-3 | G0 / D9a pins on MC 17 | 2026-11-15 | 0 diffs; G0 35110 lines, D9a 182503 lines | Pass | — | generic-exit §7.1 |
| GX-3 A-E4 | PT wrapper, embedded, deny-all, order guard, riskAtOpen | 2026-11-15 | run 1 +$3,920 / 67; run 4 +$1,045 / 70; 2a/2b 0 diffs; run 3 one Error; ES 150/150, NQ 202/202 | Pass | — | generic-exit §8.4 |
| GX-3 A-E2 | Fill-bar Stop Loss counts | 2026-11-15 | FILLBAR-STOP 5/3/0; UNPROTECTED once | Pass | A-E2(1) wording names Stop Loss | generic-exit §4.12, §8.4 |
| GX-3 A-E7 / A-S / flat-by | Idx, charts, partials, exchange clock, IOG | 2026-11-15 | Idx 0 → AtrMultiple, Idx 9 IDX-RANGE; charts 12/8/6/5; 62 partials; ES 15:55 CT and 16:55 ET | Pass | E8 wording: IOG disabled by attribute | generic-exit §8.4 |

# Items not pinned down by documentation

- **dxFeed symbol names** (`@ES` assumed; contract format unknown). The MC Symbol Guide has no dxFeed column, so Check 3 gives the answer.
- **The rev 2.7 §E text** (`reviews/analyst-base-class-spec.md`) is not in the workspace. The §E labels come from MFS and CAT.
- **UI paths not verified on the MC wiki:** QuoteManager Edit Symbol / data export, the chart data-range control, Insert → Instrument for Data2, the IOG checkbox location, the `ESymbolCategory` object browser, the PowerLanguage .NET Editor output. These are marked "confirm in your MC version".
- **The exact Dec-2026 CME roll date** and the day dxFeed's `@ES` switches. Confirm on cmegroup.com.
- **Test signals for L1–L7 and Check 12** are not in the repo and must be written first.
