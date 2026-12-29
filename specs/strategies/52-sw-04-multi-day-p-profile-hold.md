# SW-04 · Multi-day P-profile hold (Levy "will it move within 3 days?") — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `StopAtrFrac` (0.25) is an ATR20d multiple and the close zone (the top third of the composite range) is a constant fraction of a price range; neither is a percentage.

**Rev 1.2 (locked, ready for implementation), Tuesday 29 Dec 2026 (CT).** Rev 1.2 locks all 10 SW-04 §14 recommended defaults with Ettienne's decisions of 2026-12-29 at 1:25 PM CT (2:25 PM ET), which cover all 31 Batch 17 §14 items (11 / 10 / 10) and lock every item as recommended; every §14 item is marked **Locked (Ettienne, 2026-12-29)**, the body's chart-layout PROPOSED marker now reads locked, the §1 and §14 wording that called the defaults recommended now reads locked, and **0 open §14 questions remain**. Ettienne picked item 4 explicitly: decide on the close of the first RTH value bar (09:31 ET) and buy at market on the next bar. Rev 1.2 also folds in Coder's optional wording point on §12: the net passed-check count leaves out other per-study checks that move when SW-04 drops `hostGate` (about 5 gate-host checks disappear, about 6 own-entry checks appear, and sizer checks for the new `m_se` are added); floors and the 0-failed result are unaffected, and the exact counts are recomputed when the code PR is built. Otherwise the rules are unchanged from Rev 1.1 (Coder's review of #313, `c260b91`, and re-check, `5527add`, folded in). The spec is ready for implementation. Docs only.

**Rev 1.1 (draft), Tuesday 29 Dec 2026 (CT). Review note:** Rev 1.1 folds in Coder's technical review of Batch 17 Rev 1.0 (Draft PR #313, `c260b91`; no blockers, one SW-04 spec-text fix and seven clarifications). SW-04 changes: (1) **Fix, §12:** the existing check `tests/SandboxCompile/Program.cs:914`, "SW-04 counts RTH days held", requires `if (!IsNoRthDay(day)) m_held++;` in the SW-04 source, and the rebuild drops `m_held`; §12 now replaces that check with one on GX `MaxHoldDays = HoldSessions - 1` and no `m_held`, and removes `SW_04` from `holdHosts` (`:349`), because the rebuilt study no longer has `hostGate`. The predicted count effects are adjusted (§12). (2) `GxInvalidate` is cleared by the strategy itself when flat, as AV-02 does (`sandbox/_AV_02_ImpulseOriginAVWAP.Strategy.CS:944`, `:1464`); `_CustomSignal.Strategy.CS:7536` is only the property, and the base never clears it (§4, §5, §10, §12). (3) The POC exit almost never fires in Coder's replay (about 0.03–0.08 per month); stops and the time exit dominate, so §14 item 6 has little effect on synthetic data and is judged in native tests (§1, §10, §14 item 6). (4) Coder's independent replay is recorded next to the §1 estimates. No §14 recommended default changes; 10 items stay open.

**Rev 1.0 (draft), Tuesday 29 Dec 2026 (CT).** First Batch 17 spec for SW-04 (build-order row 55 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after PS-17), written for Coder's technical review and Ettienne's §14 decisions. Ettienne approved drafting the Batch 17 strategy specs on 2026-12-29 at 1:43 PM ET (12:43 PM CT). The Batch 17 scope (PS-17, SW-04, DV-07, rows 54–56) is the next three rows of that queue after row 53 (PS-14). Checked against `origin/main` @ `78c79f7` (Batch 16 fully merged, including spec PR #312). SW-04 is a **swing** idea: the owner's decision of 2026-11-22 ("Switch all 19 to hold overnight") lists SW-04 among the multi-day studies, so it holds overnight through GX `HoldOvernight` like SW-05 (spec 30). The entry, exit, position-open, blackout, roll-window and cut-off semantics are pinned up front in §4 "Event semantics".

## 1. Purpose and edge (with sources)
- **Mechanism.** A 3-day composite with a P shape (value built high, thin below) that closes in its upper third is a continuation setup; Levy's 3-day rule bounds the holding time ("will it move within 3 days?") (Cat. SW-04 "Why it might work").
- **Source.** SW · Levy (swing checklist), Keller B1 (P shape: initiative buying / short covering) (Cat. SW-04).
- **Evidence.** **E** · Lit: Book (Cat. SW-04).
- **Rules (Cat. SW-04):** *Filter:* the 3-day composite shape = P and the close is in the upper third. *Entry:* the next day's open if it is above the 3-day POC. *Stop:* below the 3-day POC − 0.25 ATR20d, floored. *Exit:* 3 sessions, or close < POC.
- **Sweep (Cat. SW-04):** "hold ∈ {2, 3} days → 2". `HoldSessions` ({2, 3}) is the registered sweep axis (§8.1).
- **Frequency (est.):** 1–2 per month (Cat. SW-04).
- **Needs:** F-COMP, F-PROF (shape on composites) (Cat. SW-04). `Composite(1, 3)` is a completed profile, so `ProfileShape(VpExtra)` works on it (unlike PS-17's developing profile). No shared engine is changed.
- **Test (Cat. SW-04):** K-RT (random 3-day long holds); K-DR. **Kill:** ≤ K-RT (drift).

**Frequency sanity check (up front).** Multi-condition setup: (a) the last 3 completed RTH sessions' composite is `P` by `ProfileShape` (`b` for the short mirror), (b) the prior RTH close is in the composite's top third (bottom third), (c) the RTH open is above (below) the composite POC, (d) flat (one position at a time; a hold blocks new entries). **Synthetic replay (Analyst harness `/workspace/b17-diag`, the Batch 16 generator: three synthetic regimes × 3 seeds, 2024 counted, per month = count / 36), entries per month (random walk / trending / mean-reverting):**

| Sides | Entries / month | Long / short |
|---|---|---|
| Both (P long, b short; **locked default**) | **1.25 / 1.36 / 0.44** | 0.56 / 0.72 / 0.14 long; 0.69 / 0.64 / 0.31 short |
| Long only (P; the port and Levy) | 0.56 / 0.72 / 0.14 | — |

**Coder's independent replay (Rev 1.1; `/workspace/b17-diag-coder`, written from the spec text, same generator, three regimes × 3 seeds, 2024 counted), entries per month with both sides (random walk / trending / mean-reverting):** **1.06 / 1.25 / 0.67** (Analyst 1.25 / 1.36 / 0.44). Composite shapes in the random walk: `Double` 44%, `D` 38%, `P` 10%, `b` 8% (Analyst 41% / 28% / 10% / 9%). Coder's replay does not simulate overnight stops, so its stop counts are slightly low.

`HoldSessions` 2 instead of 3 changes the entries by less than 0.03 per month (setups rarely come on consecutive days). The composite shape mix (random walk): `Double` 41%, `D` 28%, `P` 10%, `b` 9%, `Thin` ≈ 0; `ProfileMath` tests `Double` before `P` / `b`, so a composite with a second peak is never `P`. Then about 30–50% of `P` composites close in the top third, and about 75% of those open above the POC. The replay has no roll splices; the composite roll check (§4 step 2) removes about 3 sessions per quarterly roll. **Design-risk flags:** (i) **item 2**, the shape test — `Double` takes precedence over `P` in `ProfileMath`, and synthetic 3-session composites are `Double` about 40% of the time; the native @ES 2024 trace must report the shape mix; (ii) **item 4**, the entry time — the catalogue's "next day's open" is an opening idea, which is exempt from the 09:30–09:45 block (Prog §7.6a), but the fill model uses 2 ticks of slippage at the open; (iii) **item 6**, the POC exit — "close < POC" read as the RTH close, not any 1-minute close (the port). Rev 1.1: in Coder's replay the POC exit almost never fires (about 0.03–0.08 per month); stops (0.25–0.64 per month) and the time exit dominate, so item 6 has little effect on synthetic data and should be judged in native tests.

## 2. Instruments and timeframes
- **Markets.** ES/NQ, GC; a 3-day composite, daily (Cat. SW-04). ES first; NQ as replication; GC with its own RTH clock from the M-INSTR row (Prog §6 item 8). MiniPC dxFeed has no 2024 1-minute `@GC` history (0 bars, checked 2026-12-06).
- **Chart layout (Locked (Ettienne, 2026-12-29), §14 item 1).** Data1 = @ES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series as **Data2** for `ThreeCap` (ADV20) and M-DAILY (ATR20d), so the research chart sets `AdvDataStream = 2`. The port has no Data2 guard and builds ATR20d by aggregating Data1 (`NeedsDaily = true` with `DailyConfig.dataStream` left at 0, `:177`); the rebuild sets `DailyConfig.dataStream = 2` as SW-05 (spec 30 §3).
- **Native data requirements.** Data1 and Data2 from **2023-11-01** for a 2024 run: ATR20d and ADV20 need 20 daily bars and the composite needs 3 completed non-partial Own RTH sessions, so the first setup is possible in early December 2023 and every 2024 session is warm. Both series Build Volume On = Trade Volume (§10).
- **Signal stream.** Closed Data1 bars. The decision bar is the first RTH value bar of the session (ET close 09:31); the POC exit is judged on the last RTH value bar (ET close 16:00, or the early-close RTH end). GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **RTH bars.** RTH value bars by `IsRthValueBarEt` (`_VolumeProfileFuturesBase.Strategy.CS:423`). The port gates on `IsRth()` (`:193`) and on `tod > m_rthStart + 1 min` (`:200`); the rebuild uses `IsRthValueBarEt` and the ET close time.
- **Data.** 1m · W-M (Jun 2016 → Oct 2026, ≈2,500 sessions); multi-day levels reset at rolls (Cat. SW-04).

## Current code on `main` (checked on `origin/main` @ `78c79f7`)
`sandbox/_SW_04_MultiDayP.Strategy.CS` (class `_SW_04_MultiDayP`, base `_VolumeProfileFuturesBase`, 248 lines) is a sandbox port with later shared fixes (the #159 sizer). It manages its own exits with host orders (market entry `m_le`, stop `m_ls`, market exit `m_lx`, `:156`; stop resent each bar and exit on `Bars.Close[0] < m_poc || m_held >= 3`, `:183–190`); its GX `arm()` (`:220–237`, `ESessionExit.HoldOvernight` at `:228`) is never called, and there is no `exitBar()`. It carries the old gate path: `Gate` / `ExitMode` inputs (`:158–159`), `entryGateNeeds` (`:174`) and `hostGate` (`:239–242`), but no `entryCutoff()` and no `sandboxBook()`. Educator review: **minor gaps** — "P-shape, own 3-day/POC exit, no GX" (`batch-03.md` SW-04). Further gaps: no composite count or roll check (`Composite(1, 3)` merges whatever exists, `:194`); the upper-third test uses 0.67 (`:197`); the entry is any bar up to RTH start + 1 minute (`:200`); the stop is widened per call (`widen`, `:208–215`) and sent from the entry bar by the host; any 1-minute close below the POC exits (`:188`); `m_held` counts day changes with `IsNoRthDay` (`:189`); long only; `sized()` calls the 3-argument `proposeSize` (`:219`). SW-04 is in `SizerBatch2` and in the owner's 19 multi-day `HoldOvernight` studies (`tests/SandboxCompile/Program.cs` `:1023–1066`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Composite | Last 3 completed non-partial Own RTH profiles (`Composite(1, 3)`), used only when 3 exist and `comp.crossesRoll` is false (§14 item 2) | `Composite(1, 3)`, no count or roll check (`:194`) |
| Shape | `ProfileShape(comp) == P` (long) / `b` (short mirror) (§14 item 2) | `P` only (`:196`) |
| Close zone | `Session.priorRthClose >= comp.low + (2/3) × (comp.high − comp.low)` (§14 item 3) | `>= low + 0.67 × range` (`:197–198`) |
| Open | `Session.rthOpen > comp.poc` (strict) (§14 item 4) | same (`:198`) |
| Entry | Market next bar after the first RTH value bar (ET close 09:31) (§14 item 4) | market on any bar ≤ RTH start + 1 min (`:200–205`) |
| Stop | comp.poc − `StopAtrFrac` (0.25) × ATR20d, floored; `StopOk` on both stops (§5) | same formula, host stop, widened per call (`:203`) |
| Exit | GX `HoldOvernight`, `MaxHoldDays = HoldSessions − 1` (2); POC exit on the RTH close through `GxInvalidate` (§14 items 5–6) | host: any 1m close < POC or `m_held >= 3` (`:188`) |
| Target | None (time and POC exits) | none |
| News | Tier-1 `EventBlackout` at the decision bar; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"SW"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present (`:153`) |

### Rebuild in place (§14 item 10)
- Keep the file and class name `sandbox/_SW_04_MultiDayP.Strategy.CS` / `_SW_04_MultiDayP` and rebuild it in place. No derived class depends on it.
- Drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, the host exit orders `m_ls` / `m_lx`, `m_held` / `m_entry` / `m_armed` bookkeeping, the unused `m_restPx` / `m_restBuy` / `m_restOn` fields, `sized()` and `widen()`. Entries `SW04LE` / `SW04SE` (`OrderCreator.MarketNextBar`, `Contracts.UserSpecified`), sent through `(entryOpen() ? m_le : null)?.Send(m_q)` / `(entryOpen() ? m_se : null)?.Send(m_q)` and sized with the direct 4-argument `proposeSize`. Exits move to GX (`createGxOrders`, `GxOrderPrefix = "SW04"`, `exitBar()`).

## 3. Engines
- **F-COMP (3-session composite).** `VpExtra Composite(int stream, int n)` (`_VolumeProfileBase.Strategy.CS:1288`) merges the last `n` completed profiles from `migrationProfiles`; on `_VolumeProfileFuturesBase` with `OwnProfileWindow = Rth` and `DevelopingSource = Own` those are the completed Own RTH profiles, partial sessions removed (`_VolumeProfileFuturesBase.Strategy.CS:539–547`). `Composite` merges whatever exists and returns `null` only when there are none (`:1288–1311`), so the composite is used only when `OwnCompletedProfiles(3)` (`_VolumeProfileBase.Strategy.CS:984`), without `isPartial` profiles, holds 3 profiles (as SW-05, spec 30 §3). `comp.crossesRoll` is stamped when any merged profile crosses a roll (`profileCrossesRoll`, `_VolumeProfileFuturesBase.Strategy.CS:619`).
- **F-PROF (shape).** `ProfileShape(comp)` (`_VolumeProfileBase.Strategy.CS:1164`) → `ProfileMath.ProfileShape` (`_ProfileMath.Function.CS:164`): `Double` is tested first, then `Thin`, then `P` (≥ 50% of the volume in the upper third and the POC in the upper third), then `b`, else `D` (`SHAPE_SKEW_SHARE` 0.50, `:22`). `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` in `Create()` and again in `StartCalc()` before `base.StartCalc()` (the port sets them, `:171`, `:177`).
- **M-DAILY (ATR20d).** `NeedsDaily = true`, **`DailyConfig.dataStream = 2`**, `DailyConfig.atrLength = 20`, `DailyConfig.atrRestartOnRoll = false` (owner 2026-11-16), set in `Create()` and re-applied in `StartCalc` before `base.StartCalc()`. `DailyContext.Atr20d` (`_DailyContext.Function.CS:131`) is `NaN` until 20 daily true ranges exist → `warmup`.
- **Session values.** `Session.rthOpen`, `Session.priorRthClose` (the port's reads, `:198`).
- **F-SESS.** `sessionClock`, `tradingDayKey`, `GlobexDate`, `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`), `rollResetOn(1)` (`:4500`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`; `EventBlackout` (`_CustomSignal.Strategy.CS:1672`). `newsWindow()`, `minutesToNews()`, `ensureFloor()` and `barMinutes(int ds)` are strategy-private helpers copied from `sandbox/_PS_19_PoorHighRun.Strategy.CS:767–800`.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION and M-AVWAP are not used. No shared engine is changed. **Engines run only when used:** the composite and its shape are read once per trading day, on the decision bar, and only while flat.

## 4. Entry rules (long shown: P composite; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar).** (00) **Roll reset:** check `rollResetOn(1)` on **every** closed Data1 bar, before any early return; on a hit while flat, drop today's decision (`roll-window`). (0) Day reset (step 1). (1) Unfilled-entry check: flat with `GxArmed` after the bar following a send → `exitDisarm()` (`unfilled`; the day's attempt stays used). (2) POC-exit check on the last RTH value bar (§5): set `GxInvalidate`. While flat, the strategy clears `GxInvalidate` itself (Rev 1.1; the base never clears it). (3) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (4) If this bar is the decision bar: steps 2–5.

**Event semantics (pinned up front).**
- **First send.** There is one decision per trading day: the close of the first RTH value bar (ET close 09:31). If every check passes, the market entry is sent on that close and fills at the next bar's open; it is never resent. No order rests overnight.
- **Touch / crossing.** Not used: the setup is a once-a-day state test (shape, prior close, open), not a level touch. Price action between the composite's last bar and the decision bar (the evening and overnight session) does not change the setup; only `Session.rthOpen` is read.
- **Position open.** One position at a time. While a position is open the decision is not evaluated (`position-open` once per day); the hold blocks new entries until GX closes it.
- **Blackout and news.** A tier-1 `EventBlackout` or the `NewsExitMinutes` window at the decision bar skips the day (`event-blackout` / `news`; the day's attempt is used). `NewsExitMinutes` default 0 = off; a held position is not closed around releases unless it is set.
- **Roll window.** No entry on a roll-window day (`IsRollWindow(day) \|\| rollOn(1)`, `roll-window`); a composite that crosses a roll splice gives no setup (`composite-crosses-roll`) until 3 post-roll sessions exist; a held position is flattened before a splice by GX, as SW-05 (spec 30 §7).
- **Cut-off.** The decision bar is long before the entry cut-off; the entry is still sent through `entryOpen()`. On an early-close day the decision bar is unchanged and the hold deadline moves with the early flat-by.

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), clear the decision flag. `StartCalc` clears all state.
2. **Composite (§14 item 2).** On the decision bar, flat: if `OwnCompletedProfiles(3)` without `isPartial` profiles holds fewer than 3 profiles → `warmup`; `comp = Composite(1, 3)`; `comp == null` → `no-composite`; `comp.crossesRoll` → `composite-crosses-roll`. `atr = DailyContext.Atr20d`; `!(atr > 0)` → `warmup`.
3. **Shape and close zone (§14 items 2–3).** Long when `ProfileShape(comp) == ProfileMath.Shape.P` and `Session.priorRthClose >= comp.low + (2.0 / 3.0) × (comp.high − comp.low)` (equality qualifies). Otherwise no long setup (`no-shape` / `close-not-top-third`, Info once per day).
4. **Open (§14 item 4).** `Session.rthOpen > comp.poc` (strict); else `open-below-poc`.
5. **Entry.** Planned entry = the decision bar's close (`Bars.Close[0]`; market at the next bar). Structural stop = `comp.poc − StopAtrFrac × atr` (0.25); widened stop = min(structural, entry − `m_floorTicks` × tick). **Stop check (AV-07 / VW-04 bug class):** `StopOk(+1, entry, structural)` **and** `StopOk(+1, entry, widened)` — each stop at least 1 tick below the planned entry — otherwise skip `stop-beyond-entry` (day used); both checks run **before** `proposeSize`. Gates: roll-window day, `EventBlackout` / `newsWindow()`, `entryOpen()` false (`entry-cutoff`), position open, `Side` (`side-off`). Then q = `proposeSize(+1, entry, structural, widened)`; q < 1 → `size-0` (day used). Then `exitPlan` and buy market `SW04LE` through `(entryOpen() ? m_le : null)?.Send(m_q)`.
6. **Attempts (§14 item 8).** One decision and at most one entry per trading day; no new entry while a position is held.
7. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`; §14 item 9).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | comp.poc − `StopAtrFrac` (0.25) × ATR20d, frozen at the decision bar; widened to `m_floorTicks` ticks below the entry when closer. `SW04LS`. `StopOk` on both the structural and the widened stop before `proposeSize` (§4 step 5). | Cat. SW-04 "below the 3-day POC − 0.25 ATR20d, floored" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()` into `m_floorTicks` behind `m_floorResolved`, with `m_floorResolved = false` in `StartCalc` / `resetRun`; never per call as the port (`:210`). @ES floor 14 ticks. A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | None. `GxConfig.TargetMode = ETargetMode.None`. | Cat. SW-04 (time and POC exits) |
| **Time exit** | `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays = HoldSessions − 1`: the entry session counts as session 1, so `HoldSessions = 3` exits at the flat-by cutoff (session end − 5 min, early-close aware) of the 2nd open trading date after the entry session (`_GenericExit.Strategy.CS:1238–1241`). `HoldSessions = 2` (sweep) exits at the next session's flat-by. | Cat. SW-04 "3 sessions"; sweep hold ∈ {2, 3} |
| **POC exit** | On the last RTH value bar of each held session (ET close 16:00, or the early-close RTH end), including the entry session: close < comp.poc (frozen at the decision bar) → `GxInvalidate = true` before `exitBar()`, exit at market on the next bar (`SW04LX`). On the final hold session the GX flat-by (15:55 ET) comes first. The strategy clears `GxInvalidate` itself whenever flat, before `exitBar()`, as AV-02 does (`sandbox/_AV_02_ImpulseOriginAVWAP.Strategy.CS:944`, `:1464`); `_CustomSignal.Strategy.CS:7536` only declares the `GxInvalidate` property, and the base never clears it (Rev 1.1). | Cat. SW-04 "close < POC"; §14 item 6 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | §14 item 7 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.None`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = HoldSessions - 1`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "SW04"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. `exitPlan` on the decision bar with planned entry = the decision close. | Prog §7.1; SW-05 spec 30 §5 |
| **Orders** | Entry: buy market `SW04LE` (`m_le`) / sell market `SW04SE` (`m_se`), `OrderCreator.MarketNextBar`, `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`): `SW04LS` / `SW04SS`, `SW04LX` / `SW04SX`, `SW04LF` / `SW04SF` (no target orders are used). | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (b composite; mirror)
| Item | Short rule |
|---|---|
| Shape and close | `ProfileShape(comp) == Shape.b` and `Session.priorRthClose <= comp.low + (1.0 / 3.0) × (comp.high − comp.low)`. |
| Open | `Session.rthOpen < comp.poc` (strict). |
| Entry | Sell market `SW04SE` at the next bar after the decision bar. |
| Stop | comp.poc + `StopAtrFrac` × ATR20d; widened to `m_floorTicks` above the entry when closer; `StopOk` on both, each at least 1 tick above the entry. `SW04SS`. |
| Exits | `HoldSessions` time exit; RTH close > comp.poc → `GxInvalidate` (`SW04SX`). |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): size = min(capital allocation, `RiskPct` (0.01) risk at the widened stop including the point value, `MaxAdvPct` (0.2) volume cap). Inputs `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (`_PortSize.FixedContractsDefault`, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 2`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`), replacing the port's 3-argument `sized()` (`:219`). The stop is wide (about 0.25 × ATR20d below the 3-day POC), so on @ES the 1% risk cap usually binds; the sizer logs the binding cap.
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule (§9).
- **M-PORT.** `protected override string PortfolioFamily { get { return "SW"; } }`. SW-04 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** One decision on the first RTH value bar (ET close 09:31). SW-04 is an **opening idea** (Cat. SW-04 "the next day's open"), so it is exempt from the 09:30–09:45 entry block (Prog §7.6, §7.6a; `OpenWindow` is not an input, the decision time is fixed) (§14 item 4).
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- **Overnight hold.** Held through the evening and overnight sessions (owner 2026-11-22). Keep the header §13 sentence "owner decision 2026-11-22: keep holding overnight" (as SW-05).
- **News.** Tier-1 blackout or news window at the decision bar skips the day; `NewsExitMinutes` default 0 = off.
- **Holidays.** Half days are not committed to the Own RTH profiles as full sessions (partial profiles are excluded from the composite); an early close moves the flat-by and the POC-exit bar earlier; `MaxHoldDays` counts open trading dates (`IsNoRthDay` dates are skipped by GX).
- **Rolls.** `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement (`Off` on a non-futures symbol); no entry on a roll-window day; a composite across a splice gives no setup (`composite-crosses-roll`).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter (P long, b short) |
| `HoldSessions` | int | 3 | RTH sessions incl. the entry session | 1–5; sweep {2, 3} | Sweep axis (Cat. SW-04) | GX `MaxHoldDays = HoldSessions − 1` |
| `StopAtrFrac` | double | 0.25 | × ATR20d | (0, 2] | Fixed | Stop distance beyond the 3-day POC |
| `PocExit` | enum `ESw04PocExit { RthClose, Off }` | RthClose | — | RthClose, Off | Fixed | Exit on an RTH close through the POC |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

The composite length (3 sessions), the close zone (top / bottom third), the decision bar (ET close 09:31) and the ATR length (20) are constants.

```csharp
public enum ESide { Both, LongOnly, ShortOnly }       // default Both
public enum ESw04PocExit { RthClose, Off }          // default RthClose
```

`Gate` and `ExitMode` are dropped.

**Input validation.** `StartCalc` checks `1 <= HoldSessions <= 5`, `0 < StopAtrFrac <= 2`, `0 <= NewsExitMinutes <= 120` and `NoEntryMinutesBeforeFlat >= 0`; any value outside its range logs an `Error` naming the input and throws `ArgumentException`. Enum inputs are typed; no `Enum.Parse` or reflection.

### 8.2 Long / Short input pairs
No Long/Short pairs: the P and b rules are mirrors, and `Side` selects the sides.

## 9. Logging
Prog §8, prefix `SW-04`. Per-line `File.AppendAllText` through the base trace.
- `SW-04 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `HoldSessions`, `maxHoldDays()`, `StopAtrFrac`, `PocExit`, `Side`, `composite(3)`, `daily(Data2)`, `family(SW)`, `hold(overnight)`.
- `SW-04 DAY day() shape() compHigh() compLow() compPoc() priorClose() zone() rthOpen() atr20d() crossesRoll()` once per trading day on the decision bar (Journal); `SW-04 SIGNAL time() side() entry() stop() maxHoldDays()`; `SW-04 POCEXIT time() close() poc()`.
- **Skip reasons** through `logSkip(reason, detail)` (`_CustomSignal.Strategy.CS:6140`; Info, rate-limited per reason per trading day), each with the reason, risk$ (when a stop exists) and the binding cap or rule:

| Reason | When | Day |
|---|---|---|
| `warmup` | fewer than 3 non-partial completed Own RTH profiles, or ATR20d `NaN` | used |
| `no-composite` | `Composite(1, 3)` is null | used |
| `composite-crosses-roll` | `comp.crossesRoll` | used |
| `no-shape` | composite not `P` (long) / `b` (short) | used |
| `close-not-top-third` / `close-not-bottom-third` | prior RTH close outside the zone | used |
| `open-below-poc` / `open-above-poc` | RTH open not strictly beyond the POC | used |
| `stop-beyond-entry` | structural or widened stop not ≥ 1 tick beyond the planned entry | used |
| `size-0` | sizer q < 1 | used |
| `side-off` | `Side` blocks the side | used |
| `roll-window` | roll-window day or `rollResetOn(1)` | used |
| `event-blackout` / `news` | tier-1 blackout / `NewsExitMinutes` window at the decision bar | used |
| `entry-cutoff` | `entryOpen()` false | used |
| `position-open` | a position is held | — |
| `unfilled` | the market entry sent on the decision bar did not fill; GX arm dropped while flat | used |
| `plan-rejected` | GX `exitPlan` rejected the plan | used |

- `SW-04 EXIT reason() px() R() mfe() mae() sessionsHeld()`.
- **Time formatting.** `time()` prints ET `HH:mm` with `TimeSpan.ToString(@"hh\:mm", CultureInfo.InvariantCulture)`.
- Journal-level lines written from `CalcBar` are guarded once per day or on change. Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()`.

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Chart volume setting.** Every futures series on the chart (Data1 and the daily Data2) must use Build Volume On = Trade Volume.
- **Test (Cat. SW-04).** K-RT: random entry days with the same side, the same entry time (09:31 ET close), the same stop and the same `HoldSessions` / POC exits; K-DR (long vs short, and against ES drift). **Kill:** ≤ K-RT (drift). Report the two `HoldSessions` cells separately.
- **Frequency check (native trace).** Count decision days, the composite shape mix (`P`, `b`, `Double`, `D`, `Thin`, `Unknown`), close-zone and open passes, entries per side, exits by reason (stop, POC exit, time), and each skip reason on the @ES 2024 smoke run; compare with the §1 synthetic estimate (about 0.4–1.4 entries per month with both sides; Coder's replay 0.67–1.25). Report the POC-exit count separately: it is about 0.03–0.08 per month in Coder's synthetic replay, so the native count is what judges §14 item 6 (Rev 1.1).
- **Off-MC tests** (new `tests/Sw04Tests`, SW-05 layout): pure `internal static class _Sw04Rules` outside `#if !SW04_OFFMC`. Cases: fewer than 3 non-partial profiles → `warmup`; `crossesRoll` skip; close exactly at low + 2/3 × range qualifies (long), at low + 1/3 × range qualifies (short); open equal to the POC rejected; decision only on the 09:31 ET bar; `StopOk` on the structural and widened stop before `proposeSize`; `MaxHoldDays = HoldSessions − 1` for 2 and 3; POC exit on the RTH close only (a 1-minute close below the POC earlier in the session does not exit); POC exit on the entry session; `GxInvalidate` cleared by the strategy itself when flat; unfilled entry disarms GX; no decision while a position is held; `rollResetOn(1)` before any early return; invalid inputs → Error + throw; short mirror.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + daily (Data2, `AdvDataStream = 2`), Offline, chart from 2023-11-01, data through 2024-12-31 only, `AllocationPct = 0.50`, `TraceLevel = Journal`; re-insert the signal after the compile.

## 11. Acceptance criteria
Prog §6 plus the catalogue §2.3 controls. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_SW_04_MultiDayP.Strategy.CS` in place (§14 item 10); keep `[IOGMode(IOGMode.Disabled)]`; move the exits to GX (`createGxOrders`, `GxOrderPrefix = "SW04"`, `exitBar()`, `HoldOvernight`); drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, the host stop / exit orders, `m_held` bookkeeping, `sized()` and `widen()`; entries `SW04LE` / `SW04SE`, `OrderCreator.MarketNextBar`, `Contracts.UserSpecified`. **Never add the file to `PLStudies.csproj`.**
- [ ] Header §8: "Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, ATR20d, AdvDataStream)."; `NeedsDaily = true`, `DailyConfig.dataStream = 2`, `atrLength = 20`, `atrRestartOnRoll = false` in `Create()` and `StartCalc` before `base.StartCalc()`; `DevelopingSource = Own`, `OwnProfileWindow = Rth` in both; RTH test by ET close time, not `IsRth()`.
- [ ] Composite count and `crossesRoll` checks; shape, close zone, open, entry, stop, POC exit, short mirror (§3–§5a); unfilled-entry disarm right after `exitBar()` and before any early return; the strategy clears `GxInvalidate` itself whenever flat (as AV-02, `sandbox/_AV_02_ImpulseOriginAVWAP.Strategy.CS:944`, `:1464`).
- [ ] `StopOk` on both the structural and the widened stop before `proposeSize`; once-per-run `ensureFloor()` with `m_floorResolved = false` in `StartCalc` / `resetRun`; event calendar in `Create()`; `newsWindow()`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `rollResetOn(1)` on every closed Data1 bar before any early return.
- [ ] `GxConfig.SessionExit = ESessionExit.HoldOvernight`, `GxConfig.MaxHoldDays = HoldSessions - 1`, `GxConfig.TargetMode = ETargetMode.None`, `BreakEven = EBreakEven.Off`, `TrailMode = ETrailMode.None`, `GxConfig.FlatByHHMM = -1`, `mkt.BarMinutes = barMinutes(1)`. Header §13: "owner decision 2026-11-22: keep holding overnight" and the `HoldSessions` deadline sentence (`HoldSessions = 3` closes at the flat-by of the 2nd trading session after the entry session).
- [ ] Nested `ESide`, `ESw04PocExit`; `PortfolioFamily` = `"SW"`; roll gate `IsRollWindow(day) \|\| rollOn(1)`; `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement, the non-futures `Off` line and the header roll line kept.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; the 4-argument `proposeSize` on the entry path; `Contracts.UserSpecified`; `optionalCostFloor(1)`. `NoEntryMinutesBeforeFlat` (constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- [ ] `SandboxCompile` counts on `main` @ `78c79f7` (counting run, 7123 checks passed): as spec 51 §12 (`:203` 54, `:233` 61, `:256` 22, `:389` 49 / 67, `:453` 56, `:990–991` 141, `:994` 8, `:1063` 3, `:1066` 36 / 12, `:1241` 214, `:1326` 61 / 49 / 94, `:1361` 7 / 9). **SW-04 effect:** dropping `Gate` / `hostGate` lowers `:203`, `:233` and `:1326` `gateHosts` by 1 each; SW-04 has no `entryCutoff()`, so `:389` and `:1326` `cutHosts` are unchanged, and adopting `entryOpen()` raises `cutOwn` by 1. No `sandboxBook()` and no Data2 guard: `:256`, `:453` and `d2Hosts` unchanged. Moving to GX keeps the `ESessionExit.HoldOvernight` literal (no `FlatBy` literal), so `flatBy` / `gx` stay 141 and SW-04 stays in the owner's 19 multi-day holds (`holds` 36 unchanged); `HoldSessions = 3` gives `MaxHoldDays` 2, so `maxHold1` stays 3. `:203`, `:233` and `:1326` `gateHosts` are exactly at their floors on `78c79f7`, so the SW-04 PR lowers each by 1, naming SW-04. **Existing SW-04 checks (Rev 1.1):** (a) `tests/SandboxCompile/Program.cs:914`, `Check(Src(files, "_SW_04_").Contains("if (!IsNoRthDay(day)) m_held++;"), "SW-04 counts RTH days held")`, fails once the rebuild drops `m_held`. Replace it (do not just delete it) with a check that the rebuilt SW-04 sets `GxConfig.MaxHoldDays = HoldSessions - 1` and `ESessionExit.HoldOvernight` and no longer contains `m_held`: GX `MaxHoldDays` already counts only open trading dates (weekends and calendar-closed dates are skipped, `_GenericExit.Strategy.CS:1238–1255`), so the holiday skip that `m_held` did is kept by GX. A replacement keeps the passed-check count; deleting it would lower the count by 1. (b) `SW_04` is in `holdHosts` (`:349`), which is read only for studies that still define `hostGate` (`:366`): such a host is exempt from the cutoff checks only if it selects `HoldOvernight`. The rebuild drops `hostGate`, so remove `SW_04` from `holdHosts`; the rebuilt study is then checked as an own-entry study with `entryOpen()` and `NoEntryMinutesBeforeFlat`. Because `hostGate` goes, the `:366` `HoldOvernight` check no longer runs for SW-04, which lowers the passed-check count by 1 whether or not the name is removed; the dedicated SW-04 block below should assert `HoldOvernight` instead. Net for the passed-check count on `78c79f7` (counting run, 7123 checks passed): −1 from `:366`, 0 from the replaced `:914`, plus the checks the new SW-04 block adds. Rev 1.2 (Coder's optional wording point): this net count leaves out other per-study checks that move when SW-04 drops `hostGate`. About 5 gate-host checks disappear (`entryGateNeeds`, `hostGate` returning `entryGateAllows`, has-entry-orders, the `hostGate` call, and the `:1326` row), about 6 own-entry checks appear (the `entryOpen` cut-off, the window input and its 2 header checks, and the 2 `entryOpen()`-only sends), and sizer checks for the new `m_se` are added. Floors and the 0-failed result are unaffected. Recompute at PR time: the exact counts are recomputed when the code PR is built.
- [ ] Add a dedicated SW-04 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, market entries on both sides, no host exit orders, `DailyConfig.dataStream = 2`, composite count check, `crossesRoll`, `HoldOvernight` with `MaxHoldDays = HoldSessions - 1`, `GxInvalidate` cleared by the strategy itself when flat, `HoldOvernight` kept, the replaced `:914` hold check, `SW_04` removed from `holdHosts`, unfilled-entry disarm, `StopOk` on structural and widened stop before `proposeSize`, event calendar enabled, RTH test not `IsRth()`, `ensureFloor` once).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: the last 3 completed RTH sessions' composite volume profile is P-shaped (ProfileMath), and the prior RTH close is in the composite's top third. Entry: market after the first RTH minute (09:31 ET close) if the RTH open is above the 3-day POC. Stop: 3-day POC − 0.25 × ATR20d, floored. Exit: GX after 3 RTH sessions including the entry session (sweep 2), or the first RTH close below the POC. Held overnight (owner decision 2026-11-22). Short mirror on a b-shaped composite closing in its bottom third with the open below the POC.

## 14. Locked decisions (Ettienne, 2026-12-29)

**0 open questions remain.** All 10 items are **Locked (Ettienne, 2026-12-29)**, by Ettienne's decisions of 2026-12-29 at 1:25 PM CT (2:25 PM ET), which cover all 31 Batch 17 §14 items (11 / 10 / 10); every item is locked as recommended. Items 2 (shape precedence), 4 (entry time) and 6 (POC exit) carry design-risk flags from the frequency sanity check.
1. **Data layout — Locked (Ettienne, 2026-12-29): Data1 = @ES 1-minute (24h), Data2 = 1-day (ADV20 and ATR20d through `DailyConfig.dataStream = 2`), `AdvDataStream = 2`; chart from 2023-11-01 for a 2024 run.** Reason: same layout as SW-05 and the Batch 16 specs; a real daily series is what `ThreeCap` needs. Alternative: keep ATR20d aggregated from Data1 (the port). (§2, §3.)
2. **Composite and shape (design-risk flag) — Locked (Ettienne, 2026-12-29): the last 3 completed non-partial Own RTH profiles (`Composite(1, 3)`), used only when 3 exist and `comp.crossesRoll` is false; shape = `ProfileShape(comp)` (engine thresholds, `Double` tested before `P` / `b`).** Reason: the catalogue names the 3-day composite and the engine's shape; "multi-day levels reset at rolls" (Cat. SW-04). Synthetic composites are `Double` about 40% of the time, which hides some P structure; the native trace must report the mix. Alternative: a P test that ignores the `Double` precedence (strategy-private skew test), which would raise the count. (§3, §4 steps 2–3.)
3. **Close zone — Locked (Ettienne, 2026-12-29): `Session.priorRthClose >= comp.low + (2/3) × (comp.high − comp.low)` (inclusive), short ≤ low + 1/3 × range.** Reason: the catalogue's "upper third", exactly; the port's 0.67 is a rounding. (§4 step 3.)
4. **Entry time (design-risk flag) — Locked (Ettienne, 2026-12-29): decide on the close of the first RTH value bar (09:31 ET) with `Session.rthOpen > comp.poc` (strict) and buy market at the next bar; an opening idea, exempt from the 09:30–09:45 block.** Reason: "the next day's open" (Cat. SW-04); MultiCharts cannot fill at the open of the bar that defines the open. The fill model charges 2 ticks of opening slippage (Prog §7.6a). Alternative: decide at the 09:45 ET close with the 09:45 close above the POC (avoids the open's noise, later entry). (§4 steps 4–5, §7.)
5. **Hold — Locked (Ettienne, 2026-12-29): `HoldSessions = 3` RTH sessions including the entry session (GX `HoldOvernight`, `MaxHoldDays = 2`, exit at the flat-by of the 2nd session after entry); sweep {2, 3}.** Reason: Levy's "within 3 days" counts the entry day; the port's `m_held >= 3` counted 3 day changes, which is one session longer. Alternative: 3 sessions after the entry session (`MaxHoldDays = 3`). (§5.)
6. **POC exit (design-risk flag) — Locked (Ettienne, 2026-12-29): on the last RTH value bar of each held session, including the entry session, close < the frozen 3-day POC → exit at market on the next bar through `GxInvalidate` (`PocExit = RthClose`).** Reason: in a daily swing rule "close < POC" is the session close; the port's any-1-minute-close exit can stop out on intraday noise. Alternative: any closed 1-minute bar below the POC (the port), or `PocExit = Off` (stop and time only). Rev 1.1: the POC exit almost never fires in Coder's replay (about 0.03–0.08 per month), and stops and the time exit dominate, so this choice has little effect on synthetic data; judge it in native tests. (§5.)
7. **Stop, target and management — Locked (Ettienne, 2026-12-29): stop comp.poc − 0.25 × ATR20d, floored, `StopOk` on the structural and the widened stop before `proposeSize`; no target, no break-even, no trail.** Reason: the catalogue's stop and exits; nothing else is stated. (§5.)
8. **Attempts — Locked (Ettienne, 2026-12-29): one decision per trading day; no new entry while a position is held (one position at a time).** Reason: a second overlapping 3-day hold would double the exposure to one composite; the replay shows hold 2 vs 3 changes entries by < 0.03 per month. (§4 step 6.)
9. **Sides — Locked (Ettienne, 2026-12-29): both sides (P long, b short mirror), `Side = Both`, reported separately against ES drift (K-DR).** Reason: Keller B1 reads P and b as mirrors and PS-23 (spec 39) locked the same pairing; synthetic 0.56–0.72 long and 0.31–0.69 short per month. Alternative: long only (Levy's checklist and the port), about half the entries. (§5a.)
10. **File — Locked (Ettienne, 2026-12-29): rebuild in place**, keeping `sandbox/_SW_04_MultiDayP.Strategy.CS` and the class name. Reason: no derived class depends on it. (Current code.)

**Frequency sanity check — Locked (Ettienne, 2026-12-29):** accept the §1 synthetic estimate (about 0.4–1.4 entries per month on @ES with both sides; 0.1–0.7 long only), slightly below the catalogue's 1–2, and verify it on the native 2024 smoke trace before any performance read; if entries are near zero, check the shape mix (item 2) first.

## 15. Sources
Cat. SW-04, §2.1, §2.3; Keller B1 §2.2 (`/workspace/educator-notes/keller-b1-part2.md`); `specs/strategies/00-programme-overview.md` rev 1.73 §3–§8, §7.6, §7.6a, §7.9; `specs/strategies/30-sw-05-composite-gap-and-go.md` (composite, swing hold, `GxInvalidate`); `specs/strategies/39-ps-23-profile-shape-next-session-tilt.md` (P / b shape pairing); `/workspace/educator-notes/sandbox-studies/batch-03.md` (SW-04); `/workspace/educator-notes/sandbox-studies/recheck-vs-stack.md` (owner 2026-11-22 hold overnight); the *Strategy-planning phase* Page queue row 55; code on `origin/main` @ `78c79f7`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_ProfileMath.Function.CS`, `_DailyContext.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_SW_04_MultiDayP.Strategy.CS`, `sandbox/_SW_05_CompositeGapAnd.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `tests/SandboxCompile/Program.cs`; synthetic replay `/workspace/b17-diag/replay.py` (`sw04`); Coder's independent replay `/workspace/b17-diag-coder` (Rev 1.1).

## 16. Traceability
| Rule | Where specified |
|---|---|
| 3-session composite, roll check | §3; §4 step 2; §14 item 2 |
| P / b shape, close zone | §4 step 3; §14 items 2–3 |
| Open above POC, 09:31 decision, market entry | §4 steps 4–5; §7; §14 item 4 |
| Event semantics (first send, position, blackout, roll, cut-off) | §4 "Event semantics" |
| Stop, structural and widened stop check | §4 step 5; §5; §14 item 7 |
| Hold and POC exit | §5; §14 items 5–6 |
| Frequency sanity check | §1; §10; §14 |
| `SandboxCompile` counts | §12 |
