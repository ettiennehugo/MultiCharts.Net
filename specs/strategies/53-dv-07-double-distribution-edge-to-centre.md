# DV-07 · Rotation / double-distribution edge → centre — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `ValleyFrac` (0.30) is a fraction of the smaller HVN peak volume, `BalanceOverlap` (0.5) a fraction of the narrower value area and `StopAtrFrac` (0.15) an ATR20d multiple; none of them is a percentage.

**Rev 1.2 (locked, ready for implementation), Tuesday 29 Dec 2026 (CT).** Rev 1.2 locks all 10 DV-07 §14 recommended defaults with Ettienne's decisions of 2026-12-29 at 1:25 PM CT (2:25 PM ET), which cover all 31 Batch 17 §14 items (11 / 10 / 10) and lock every item as recommended; every §14 item is marked **Locked (Ettienne, 2026-12-29)**, the body's chart-layout PROPOSED marker now reads locked, the §1 and §14 wording that called the defaults recommended now reads locked, and **0 open §14 questions remain**. Ettienne picked item 3 explicitly: `BalanceMode = OpenInside`, the RTH open strictly between the two peaks. The rules are unchanged from Rev 1.1 (Coder's review of #313, `c260b91`, and re-check, `5527add`, folded in). The spec is ready for implementation. Docs only.

**Rev 1.1 (draft), Tuesday 29 Dec 2026 (CT). Review note:** Rev 1.1 folds in Coder's technical review of Batch 17 Rev 1.0 (Draft PR #313, `c260b91`; no blockers, one SW-04 spec-text fix and seven clarifications). DV-07 changes: (1) **Tie-break:** when both levels are live and equidistant from the close, Rev 1.0 sent no order that bar, and a touch on the next bar spent the level unfilled. Rev 1.1 sends the level on the side of the day's RTH open (open above the midpoint of the two peaks → upper / short; below → lower / long; open exactly at the midpoint → lower / long), so an order still goes out (§4 step 6, §5, §10, §12). It is pinned as a rule, not a §14 item, because it only settles a rare tie. (2) The trade-through estimate is corrected: requiring a 1-tick trade-through cuts fills by about 50%, not 30–40%, to about 0.83 / 0.94 / 0.64 per month; the median target is 2.4–3.0 times the stop distance (§1, §14 item 6). (3) Coder's independent replay is recorded next to the §1 estimates. No §14 recommended default changes; 10 items stay open.

**Rev 1.0 (draft), Tuesday 29 Dec 2026 (CT).** First Batch 17 spec for DV-07 (build-order row 56 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after SW-04), written for Coder's technical review and Ettienne's §14 decisions. Ettienne approved drafting the Batch 17 strategy specs on 2026-12-29 at 1:43 PM ET (12:43 PM CT). The Batch 17 scope (PS-17, SW-04, DV-07, rows 54–56) is the next three rows of that queue after row 53 (PS-14). Checked against `origin/main` @ `78c79f7` (Batch 16 fully merged, including spec PR #312). DV-07 is a resting-limit, first-touch idea like PS-13 and DV-06, so the semantics Coder had to decide for PS-13 (first send, the first-send bar's own touch, crossing, position open, blackout, roll window and cut-off) are pinned up front in §4 "Event semantics".

## 1. Purpose and edge (with sources)
- **Mechanism.** Inside a multi-day balance with two distributions, responsive traders sell the upper HVN and buy the lower HVN; price rotates back toward the centre (the LVN waist), where the balance's two halves meet (Cat. DV-07 [Dale]: "shorts from [upper HVN], longs from [lower HVN], take profit towards the center… becomes a D-shaped profile"; "trade from the extremes… target the center… no trailing"; markets rotate 70–80% of the time).
- **Source.** DV · Trader Dale videos, https://www.youtube.com/watch?v=SIzxVo-ylFU (double distribution) and https://www.youtube.com/watch?v=wcvOQz_8XUc (rotation) (Cat. DV-07).
- **Evidence.** **E** (+ Dale priority 2) · untested · books: **Conflict** — a fade inside balance (P1), which, like the 80% rule, hopes for a rotation to the opposite side (P3 ≈ 31%); Keller treats the centre as a destination, which partly supports the *target* (Cat. DV-07).
- **Rules (Cat. DV-07):** *[coding]* RG-02 balance over a multi-day composite (3–10 sessions). A double distribution = two HVNs separated by an LVN ≤ 0.3 × peak. *Entry:* limit at the upper HVN peak (short) / lower HVN peak (long), first touch. *Target:* the composite midpoint (LVN waist / range centre). *Stop:* f × ATR20d beyond the HVN. No trailing [Dale].
- **Sweep (Cat. DV-07):** "composite ∈ {3, 5} sessions; f ∈ {0.10, 0.15} → 4". `CompositeSessions` ({3, 5}) and `StopAtrFrac` ({0.10, 0.15}) are the registered sweep axes (§8.1).
- **Frequency (est.):** 2–4 per month (Cat. DV-07). **Fails when:** a balance break (PS-01 territory) (Cat. DV-07).
- **Needs:** F-COMP, F-HVN (Cat. DV-07); gate A2-33 (composite HVN peaks); the PS-03 / A2-42 canary result is the prior. RG-02 is a module row on the Page queue (row 96) that is not built; this spec uses its own balance test (§14 item 3). No shared engine is changed.
- **Test (Cat. DV-07):** K-FL; compare with PS-17 and the PS-03 canary. **Kill:** standard.

**Frequency sanity check (up front).** Multi-condition setup: (a) a non-partial, roll-free 5-session composite, (b) its two largest HVNs separated by a valley ≤ 0.30 × the smaller peak, (c) the RTH open strictly between the two peaks (balance gate), (d) the level not crossed between 09:30 and the 09:45 first send, (e) a first touch of either peak before the entry cut-off. **Synthetic replay (Analyst harness `/workspace/b17-diag`, the Batch 16 generator: three synthetic regimes × 3 seeds, 2024 counted, per month = count / 36), limit fills per month (random walk / trending / mean-reverting):**

| Variant | Double days / month | Limits sent / month | Fills / month |
|---|---|---|---|
| 5 sessions, valley 0.30, balance = open between the peaks (**locked default**) | 12.0 / 16.2 / 5.6 | 4.1 / 4.4 / 1.9 | **1.89 / 2.17 / 0.67** |
| 3 sessions (sweep cell) | 11.6 / 15.1 / 5.0 | 3.7 / 3.7 / 1.8 | 1.92 / 2.03 / 0.67 |
| valley 0.20 | 9.9 / 14.3 / 4.3 | 3.5 / 4.0 / 1.6 | 1.58 / 1.89 / 0.47 |
| balance = VA overlap ≥ 0.5 on every pair of the 5 sessions (`ProfileMath.IsBalanced`) + open between | 0.03 / 0.08 / 0 | 0.03 / 0 / 0 | 0 / 0 / 0 |

**Coder's independent replay (Rev 1.1; `/workspace/b17-diag-coder`, written from the spec text, same generator, three regimes × 3 seeds, 2024 counted), fills per month (random walk / trending / mean-reverting):** fill on touch at the locked defaults **1.67 / 1.86 / 1.11** (Analyst 1.89 / 2.17 / 0.67); 1-tick trade-through 0.83 / 0.94 / 0.64; 3 sessions 1.58 / 1.69 / 0.89 (Analyst 1.92 / 2.03 / 0.67); valley 0.20: 1.47 / 1.53 / 0.92 (Analyst 1.58 / 1.89 / 0.47).

At the locked defaults the estimate is about **0.7–2.2 fills per month**, at or below the catalogue's 2–4. Fills count a touch of the limit price as a fill; requiring a trade through the level by 1 tick lowers fills by about 50%, not the 30–40% Rev 1.0 stated (Coder's replay: 0.83 / 0.94 / 0.64 per month; Rev 1.1), which puts it well under the catalogue's 2–4 per month, so the touch fill stays the default. About 1.2 / 0.9 / 0.7 levels per month are spent as `crossed-before-window` (09:30–09:45). **Design-risk flags:** (i) **item 3**, the balance gate — the strict value-area-overlap reading of "balance" removes almost every setup in the replay, so the locked gate is the open between the two peaks; (ii) **item 2**, the HVN pair — the port takes the lowest and highest HVN peaks among all composite HVNs (not a double distribution); the locked pair is the two largest HVNs with a deep valley between them; (iii) **item 6**, reward vs risk — the target is the waist, which can be close to the entry while the stop is 0.15 × ATR20d beyond the peak, so the R multiple per trade varies a lot; the trace logs it. In Coder's replay the median target is 2.4–3.0 times the stop distance (Rev 1.1).

## 2. Instruments and timeframes
- **Markets.** ES/NQ, 6E; 30m signal on a 3–10-session composite (Cat. DV-07). ES first; NQ as replication; 6E later with its own RTH clock from the M-INSTR row (Prog §6 item 8).
- **Chart layout (Locked (Ettienne, 2026-12-29), §14 item 1).** Data1 = @ES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series as **Data2** for `ThreeCap` (ADV20) and M-DAILY (ATR20d), so the research chart sets `AdvDataStream = 2`. The port has no Data2 guard and aggregates ATR20d from Data1 (`NeedsDaily = true`, `DailyConfig.dataStream` left at 0, `:180`).
- **Native data requirements.** Data1 and Data2 from **2023-11-01** for a 2024 run: ATR20d and ADV20 need 20 daily bars and the composite needs 5 completed non-partial Own RTH sessions; every 2024 session is warm. Both series Build Volume On = Trade Volume (§10).
- **Signal stream.** Closed Data1 bars: the levels are fixed once per session on the first RTH value bar; the first-send check, touches, fills and resends run on closed Data1 RTH value bars. The catalogue's "30m signal" is the level's timeframe (the composite), not a 30-minute bar trigger; the entry is a first-touch limit (§14 item 4). GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **RTH bars.** RTH value bars by `IsRthValueBarEt` (`_VolumeProfileFuturesBase.Strategy.CS:423`). The port gates on `IsRth()` (`:188`); the rebuild uses `IsRthValueBarEt`.
- **Data.** 1m · W-M; composites reset at roll splices (A2-39) (Cat. DV-07).

## Current code on `main` (checked on `origin/main` @ `78c79f7`)
`sandbox/_DV_07_RotationDoubleDistribution.Strategy.CS` (class `_DV_07_RotationDoubleDistribution`, base `_VolumeProfileFuturesBase`, 281 lines) is a sandbox port with later shared fixes (the #159 sizer, the flat-by cut-off, `NoEntryMinutesBeforeFlat`). It uses GX for exits (`createGxOrders` and `GxOrderPrefix` in `Create()`, `:174`; `exitBar()`, `:184`) and enters through the old gate path: `Gate` / `ExitMode` inputs (`:160–161`), `entryGateNeeds` (`:177`), `hostGate` (`:249–253`), `entryCutoff()` (`:241–248`) and `sandboxBook()` with `m_resting.On = true` (`:203`, `:261–279`). Educator review: **minor gaps** — "Min/max peaks, not adjacent DDs; limit sent after the touch, so first touch can be missed" (`batch-01.md` DV-07). Detail: the HVN pair is the lowest and the highest peak among all `Composite(1, 5).hvns` (`:191–192`), with no valley test; the "first touch" is `Bars.High[0] >= b.peak && Bars.High[1] < b.peak` on the 1-minute bar, and the limit is sent on that bar's close (`:196–203`), so the touch that defines the signal can never fill; no balance gate; no composite count or roll check (`rollSkip()` only, `:188`); the target is the peaks' midpoint (`:195`); the stop is widened per call (`widen`, `:206–213`); `sized()` calls the 3-argument `proposeSize` (`:216`); the composite is re-read on every bar. DV-07 is in `SizerBatch2`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Composite | Last `CompositeSessions` (5; sweep {3, 5}) completed non-partial Own RTH profiles, `comp.crossesRoll` false, read once per session (§14 item 2) | `Composite(1, 5)` every bar, no count or roll check (`:189`) |
| HVN pair | The two composite HVNs with the largest `peakVol`; valley between them ≤ `ValleyFrac` (0.30) × the smaller `peakVol` (§14 item 2) | lowest and highest peaks, no valley test (`:191–193`) |
| Balance | RTH open strictly between the two peaks (`BalanceMode = OpenInside`) (§14 item 3) | missing |
| Entry | Resting limit at the upper peak (short) / lower peak (long) from the 09:45 ET first send to the cut-off, first touch only (§14 item 4) | limit sent after a 1m touch (`:196–203`) |
| Stop | Peak ± `StopAtrFrac` (0.15) × ATR20d, floored; `StopOk` on both (§5) | same, widened per call (`:200`) |
| Target | The waist: the lowest smoothed composite row between the peaks (§14 item 6) | midpoint of the peaks (`:195`) |
| Exit | GX flat-by 15:55 ET, no trail (§14 item 7) | GX `FlatBy`, no trail (`:224–227`) |
| News | Tier-1 `EventBlackout`; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"DV"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present (`:155`) |

### Rebuild in place (§14 item 10)
- Keep the file and class name `sandbox/_DV_07_RotationDoubleDistribution.Strategy.CS` / `_DV_07_RotationDoubleDistribution` and rebuild it in place. No derived class depends on it.
- Drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting`, `m_restPx` / `m_restBuy`, `sized()`, `widen()` and `rollSkip()`. Keep limit entries `DV07LE` / `DV07SE` (`OrderCreator.Limit`, `Contracts.UserSpecified`), sent through `(entryOpen() ? m_le : null)?.Send(level, m_q)` / `(entryOpen() ? m_se : null)?.Send(level, m_q)` and sized with the direct 4-argument `proposeSize`; direct pending-limit lifecycle as DV-06 / PS-13 (§5).
- Keep the GX exits.

## 3. Engines
- **F-COMP.** `VpExtra Composite(int stream, int n)` (`_VolumeProfileBase.Strategy.CS:1288`) merges the last `n` completed Own RTH profiles (partial sessions removed, `_VolumeProfileFuturesBase.Strategy.CS:539–547`); used only when `OwnCompletedProfiles(n)` (`_VolumeProfileBase.Strategy.CS:984`), without `isPartial` profiles, holds `n` profiles and `comp.crossesRoll` is false (as SW-05, spec 30 §3). `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` in `Create()` and again in `StartCalc()` before `base.StartCalc()`.
- **F-HVN.** `comp.hvns` (`List<Node>`, `_VolumeProfileBase.Strategy.CS:195`; `Node.low`, `high`, `peak`, `peakVol`, `:82–90`), built by `buildNodesFromLevels` (`:2924–2975`: 3-row smoothing, `HvnPercentile` 0.8 of the traded rows, `MinNodeTicks` 3).
- **Valley and waist (strategy-private `_Dv07Rules`).** Dense rows of the composite through `ProfileMath.ToDense` (`_ProfileMath.Function.CS:31`) on `comp.levels[i].price` / `.total`, then a private 3-row centred mean (the same length as the engine's node smoothing; the engine's private `smooth()` is not called or changed). Valley = the minimum smoothed row strictly between the two peaks; **waist** = that row's price (ties: nearest the peaks' midpoint, then the lower row).
- **Balance (`BalanceMode = VaOverlap` only).** `ProfileMath.IsBalanced(vahs, vals, BalanceOverlap)` (`_ProfileMath.Function.CS:226`) on the VAH / VAL of the same `CompositeSessions` completed profiles.
- **M-DAILY (ATR20d).** `NeedsDaily = true`, **`DailyConfig.dataStream = 2`**, `DailyConfig.atrLength = 20`, `DailyConfig.atrRestartOnRoll = false` (owner 2026-11-16), in `Create()` and re-applied in `StartCalc` before `base.StartCalc()`. `DailyContext.Atr20d` (`_DailyContext.Function.CS:131`) `NaN` → `warmup`.
- **F-SESS.** `sessionClock`, `tradingDayKey`, `GlobexDate`, `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`), `rollResetOn(1)` (`:4500`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`; `EventBlackout` (`_CustomSignal.Strategy.CS:1672`). `newsWindow()`, `minutesToNews()`, `ensureFloor()` and `barMinutes(int ds)` are strategy-private helpers copied from `sandbox/_PS_19_PoorHighRun.Strategy.CS:767–800`.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION and M-AVWAP are not used. No shared engine is changed. **Engines run only when used:** the composite, HVN pair, valley and balance test are read once per session on the first RTH value bar (the port re-reads the composite every bar).

## 4. Entry rules (both sides: short at the upper peak, long at the lower peak; §5a lists the long side rule by rule)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar).** (00) **Roll reset:** check `rollResetOn(1)` on **every** closed Data1 bar, before any early return; on a hit, cancel a pending limit (`exitDisarm()` when `GxArmed` while flat) and clear both levels (`roll-window`). (0) Day reset (step 1). (1) Pending-limit lifecycle (§5): fill check, same-bar fill-and-exit check, touch and cancel checks, before `exitBar()`; when this bar reached the price of a working limit and the position is flat, that order's outcome is judged after `exitBar()` (as PS-13 Rev 1.3). (2) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (3) On the first RTH value bar: levels (steps 2–4). (4) First-send check on the 09:45 ET bar (step 5). (5) At the end of the bar, send at most one entry order (`sendEntry()`); any cancel is applied before the send.

**Event semantics (pinned up front; the PS-13 lessons).**
- **Levels are session-scoped.** Both levels are fixed on the first RTH value bar (ET close 09:31) from completed sessions only and live until the entry cut-off of the same session. Nothing carries overnight, so evening and overnight bars never touch, cross or spend a level.
- **First send.** The first send of each level is on the close of the first RTH value bar at or after 09:45 ET (Prog §7.6a). At that close a level is spent as `crossed-before-window` (Info) if (a) any closed RTH value bar from 09:31 through this bar traded through it (short: `Bars.High > upper`; long: `Bars.Low < lower`; this includes the first-send bar itself), or (b) this bar's close is not on the approach side (short: `Bars.Close[0] >= upper`; long: `Bars.Close[0] <= lower`). An exact touch (`High == upper`) is not a crossing.
- **The first-send bar's own touch.** After the check passes, an exact touch on the first-send bar itself (short: `Bars.High[0] >= upper`; long: `Bars.Low[0] <= lower`) spends that level as `touch-unfilled` before any sizing or send. Touches from 09:31 to 09:44 that do not cross are judged only by the first-send check (no spend by themselves).
- **Touch after the first send.** From the bar after the first-send bar, on each closed RTH value bar, a level whose price was reached (short: `Bars.High[0] >= upper`; long: `Bars.Low[0] <= lower`) is spent whether or not its limit was working or filled (`touch-unfilled` when still flat after the fill check). This also applies while the limit is paused by a blackout or news window, and to the level that was not sent on that bar (one order per bar, step 6).
- **Crossing.** After the first send there is no separate crossing state: the first touch spends the level.
- **Position open.** One entry per trading day. When a limit fills, the other level is dropped (`attempt-used`). While a position is open no limit is sent and touches do not spend (the day's entry is already used).
- **Blackout and news.** `EventBlackout` and the news window do not defer the first-send check; it runs on the 09:45 bar and only the send waits. While the blackout or news window holds, no limit is sent (paused; `event-blackout` / `news` once per pause); a touch during the pause spends the level (above). The limit is resent on the next bar outside the window if the level is still live.
- **Roll window.** On a roll-window day (`IsRollWindow(day) \|\| rollOn(1)`) no levels are formed (`roll-window` once); `rollResetOn(1)` cancels a pending limit and clears both levels.
- **Cut-off.** At the entry cut-off (`entryOpen()` false) a pending limit is cancelled and both live levels are spent (`entry-cutoff`). There is no next-session resend.

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), cancel any pending limit and clear both levels and the attempt flag. `StartCalc` clears all state.
2. **Composite and HVN pair (§14 item 2).** On the first RTH value bar (ET close 09:31), flat, not a roll-window day: fewer than `CompositeSessions` non-partial completed Own RTH profiles → `warmup`; `comp = Composite(1, CompositeSessions)`; null → `no-composite`; `comp.crossesRoll` → `composite-crosses-roll`; `DailyContext.Atr20d` `NaN` → `warmup`. Fewer than 2 HVNs → `no-double`. Take the two HVNs with the largest `peakVol` (ties: the wider node, then the lower one); lower = the one with the lower `peak`, upper = the other. Valley (§3) ≤ `ValleyFrac` (0.30) × min(lower.peakVol, upper.peakVol) (equality qualifies) — else `no-double`. Levels: **upper** = upper.peak (short), **lower** = lower.peak (long); **waist** = the valley row's price.
3. **Balance gate (§14 item 3).** `BalanceMode = OpenInside` (default): `lower < Session.rthOpen < upper` (strict) — else `not-balanced` (both levels dropped for the day). `VaOverlap`: `ProfileMath.IsBalanced` of the composite sessions' VAs with `BalanceOverlap` (0.5) **and** the open inside. `Off`: no balance test; a side whose open is already beyond its level is dropped (`open-beyond-level`).
4. **Arm (both sides).** Short: planned entry = upper; structural stop = upper + `StopAtrFrac` × ATR20d (0.15); widened stop = max(structural, upper + `m_floorTicks` × tick); target = waist. Long mirror. **Stop check (AV-07 / VW-04 bug class):** `StopOk(side, level, structural)` **and** `StopOk(side, level, widened)` — each at least 1 tick beyond the level — otherwise `stop-beyond-entry` (that side spent); both checks run **before** `proposeSize`. `no-target` (that side spent) if the waist is not at least 1 tick inside the level. `Side` blocks a side → `side-off` (spent). Log `DV-07 LEVELS`.
5. **First-send check (§14 item 4).** On the close of the first RTH value bar at or after 09:45 ET, per live side, apply the first-send rules above (`crossed-before-window`, then the first-send bar's own touch → `touch-unfilled`).
6. **Send (one order per bar).** On each closed RTH value bar from the first-send bar until the cut-off, flat, not paused: if both levels are live, send only the limit whose level is nearer this bar's close; if one is live, send it. **Tie-break (Rev 1.1):** if both levels are live and equidistant from this bar's close, send the level on the side of the day's RTH open: `Session.rthOpen` above the midpoint of the two peaks → the upper level (short); below it → the lower level (long); exactly at the midpoint → the lower level (long). Rev 1.0 sent no order on a tie, and a touch on the next bar then spent that level unfilled (`touch-unfilled`). Why the open's side: the balance gate already reads the open, and the level on the side where the session opened is the edge price started from, so the tie follows the session's own bias; the lower-level fallback keeps the rule deterministic when the open is exactly at the midpoint. The tie-break is a fixed rule, not a §14 item. q = `proposeSize(side, level, structural, widened)`; q < 1 → `size-0` (level kept, retried on later bars). Then `exitPlan` (again only when `q != m_restQty \|\| !GxArmed` or the side changed) and the limit through `(entryOpen() ? m_se : null)?.Send(upper, m_q)` / `(entryOpen() ? m_le : null)?.Send(lower, m_q)`. Switching sides cancels the other side's GX arm first (`exitDisarm()` while flat).
7. **Attempts (§14 item 8).** Each level gets one first touch; one entry per trading day. A level is spent by its first touch (filled or not), `crossed-before-window`, `stop-beyond-entry`, `no-target`, `side-off`, `entry-cutoff`, `roll-window`, or the other side's fill.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`; §14 item 9).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Pending-limit lifecycle** | Direct lifecycle, no `sandboxBook()`. On each closed Data1 bar while a limit is pending: (a) fill check — position open → filled; the day's entry is used and the other level dropped; **same-bar fill and exit:** while flat, pending and `!GxArmed` means the limit filled and GX closed the trade on the same bar (`gxNoteEmbeddedFillStop`, `_CustomSignal.Strategy.CS:8108–8116`): the entry stays used, never resend; (b) first touch unfilled → cancel, level spent (`touch-unfilled`); (c) cancel at the entry cut-off (`entry-cutoff`), on a roll-window day or `rollResetOn(1)` (`roll-window`), when the send switches sides, and at the day reset; (d) while `EventBlackout` or `newsWindow()` holds, or outside RTH value bars, do not resend (paused); (e) otherwise resend per §4 step 6. Every cancel clears the pending limit and `m_restQty` and calls `exitDisarm()` (`:8119`) when `GxArmed` while flat. Levels, stops and target are frozen at the arm; q is recomputed on each send. The limit is never carried overnight. | PS-13 spec 49 §5; DV-06 spec 48 §5 |
| **Initial stop** | Peak ± `StopAtrFrac` (0.15) × ATR20d (ATR20d read at the arm, frozen); widened to `m_floorTicks` ticks beyond the level when closer. `DV07LS` / `DV07SS`. `StopOk` on both the structural and the widened stop before `proposeSize` (§4 step 4). | Cat. DV-07 "f × ATR20d beyond the HVN" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()` into `m_floorTicks` behind `m_floorResolved`, with `m_floorResolved = false` in `StartCalc` / `resetRun`; never per call as the port (`:208`). @ES floor 14 ticks. A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | The waist (§3), frozen at the arm. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = \|level − waist\|`. | Cat. DV-07 "the composite midpoint (LVN waist / range centre)"; §14 item 6 |
| **Session flatten** | `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (15:55 ET, early-close aware). | Cat. §2.1 intraday; §14 item 7 |
| **Break-even / trail** | None ("no trailing" [Dale]). `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Cat. DV-07 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 0`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "DV07"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: sell limit `DV07SE` (`m_se`) / buy limit `DV07LE` (`m_le`), `OrderCreator.Limit`, `Contracts.UserSpecified`, price and quantity in `Send`; at most one entry order per bar. Exits belong to GX (`createGxOrders`): `DV07LS` / `DV07SS`, `DV07LT` / `DV07ST`, `DV07LX` / `DV07SX`, `DV07LF` / `DV07SF`. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Long side, rule by rule (lower HVN peak)
| Item | Long rule |
|---|---|
| Level | lower.peak of the HVN pair. |
| Balance | `lower < Session.rthOpen < upper` (`OpenInside`). |
| First-send check | Spent `crossed-before-window` if any RTH bar from 09:31 through the 09:45 bar has `Bars.Low < lower` or the 09:45 close is `<= lower`; then the 09:45 bar's own `Bars.Low[0] <= lower` → `touch-unfilled`. |
| Touch | `Bars.Low[0] <= lower` on an RTH value bar after the first-send bar. |
| Entry | Buy limit `DV07LE` at the lower peak. |
| Stop | lower − `StopAtrFrac` × ATR20d; widened to `m_floorTicks` below the level when closer; `StopOk` on both, each at least 1 tick below the level. `DV07LS`. |
| Target | The waist, at least 1 tick above the level. `DV07LT`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): size = min(capital allocation, `RiskPct` (0.01) risk at the widened stop including the point value, `MaxAdvPct` (0.2) volume cap). Inputs `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (`_PortSize.FixedContractsDefault`, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 2`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, level, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`), replacing the port's 3-argument `sized()` (`:216`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule (§9).
- **M-PORT.** `protected override string PortfolioFamily { get { return "DV"; } }`. DV-07 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Levels at 09:31 ET; first send at the 09:45 ET bar (Prog §7.6a); limits rest on RTH value bars until the entry cut-off (about 15:30 ET).
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- **News.** As §4 "Event semantics". `NewsExitMinutes` default 0 = off.
- **Holidays.** Half days are partial profiles and stay out of the composite; an early close moves the flat-by and the cut-off.
- **Rolls.** `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement (`Off` on a non-futures symbol); no levels on a roll-window day (`IsRollWindow(day) \|\| rollOn(1)`); a composite across a splice gives no levels (`composite-crosses-roll`) until `CompositeSessions` post-roll sessions exist (A2-39).

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `BalanceMode` | enum `EDv07Balance { OpenInside, VaOverlap, Off }` | OpenInside | — | OpenInside, VaOverlap, Off | Fixed | Balance gate |
| `CompositeSessions` | int | 5 | sessions | 3–10; sweep {3, 5} | Sweep axis (Cat. DV-07) | Composite length |
| `ValleyFrac` | double | 0.30 | × smaller `peakVol` | (0, 1] | Fixed | Double-distribution valley depth |
| `BalanceOverlap` | double | 0.5 | × narrower VA | [0, 1] | Fixed | VA overlap for `VaOverlap` only |
| `StopAtrFrac` | double | 0.15 | × ATR20d | (0, 1]; sweep {0.10, 0.15} | Sweep axis (Cat. DV-07) | Stop beyond the peak |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

The level time (09:31 ET), the first send (09:45 ET), the waist smoothing (3 rows) and the ATR length (20) are constants.

```csharp
public enum ESide { Both, LongOnly, ShortOnly }            // default Both
public enum EDv07Balance { OpenInside, VaOverlap, Off }   // default OpenInside
```

`Gate` and `ExitMode` are dropped.

**Input validation.** `StartCalc` checks `3 <= CompositeSessions <= 10`, `0 < ValleyFrac <= 1`, `0 <= BalanceOverlap <= 1`, `0 < StopAtrFrac <= 1`, `0 <= NewsExitMinutes <= 120` and `NoEntryMinutesBeforeFlat >= 0`; any value outside its range logs an `Error` naming the input and throws `ArgumentException`. Enum inputs are typed; no `Enum.Parse` or reflection.

### 8.2 Long / Short input pairs
No Long/Short pairs: the two levels come from one HVN pair and the stop and target rules are symmetric; `Side` selects the sides. (If the sweep later wants different stop multiples per side, add `StopAtrFracLong` / `StopAtrFracShort` as DV-06 did.)

## 9. Logging
Prog §8, prefix `DV-07`. Per-line `File.AppendAllText` through the base trace.
- `DV-07 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `CompositeSessions`, `ValleyFrac`, `BalanceMode`, `BalanceOverlap`, `StopAtrFrac`, `Side`, `daily(Data2)`, `family(DV)`.
- `DV-07 LEVELS day() sessions() hvns() lower() upper() lowerVol() upperVol() valley() waist() rthOpen() atr20d() crossesRoll()` once per session at 09:31 (Journal); `DV-07 ARM side() level() stop() target() rewardTicks() riskTicks()`; `DV-07 SEND time() side() q()` on change.
- **Skip reasons** through `logSkip(reason, detail)` (`_CustomSignal.Strategy.CS:6140`; Info, rate-limited per reason per trading day: the detail is written on the first occurrence, later ones are counted in the summaries), each with the reason, risk$ (when a stop exists) and the binding cap or rule:

| Reason | When | Level |
|---|---|---|
| `warmup` | fewer than `CompositeSessions` non-partial profiles, or ATR20d `NaN` | — (day) |
| `no-composite` / `composite-crosses-roll` | composite null / crosses a roll splice | — (day) |
| `no-double` | fewer than 2 HVNs, or the valley test fails | — (day) |
| `not-balanced` | balance gate fails | both dropped |
| `open-beyond-level` | `BalanceMode = Off`: the open is already beyond a level | that side dropped |
| `stop-beyond-entry` | structural or widened stop not ≥ 1 tick beyond the level | spent |
| `no-target` | waist not ≥ 1 tick inside the level | spent |
| `side-off` | `Side` blocks the side | spent |
| `crossed-before-window` | first-send check: crossing 09:31–09:45 or close not on the approach side | spent |
| `touch-unfilled` | first touch without a fill (including the first-send bar's own touch, an unsent level, and a paused limit) | spent |
| `size-0` | sizer q < 1 | kept (retried) |
| `event-blackout` / `news` | tier-1 blackout / `NewsExitMinutes` window: limit paused | kept |
| `entry-cutoff` | `entryOpen()` false: pending limit cancelled | spent |
| `roll-window` | roll-window day or `rollResetOn(1)` | cleared |
| `attempt-used` | the other level filled today | dropped |
| `position-open` | a position is open | — |
| `plan-rejected` | GX `exitPlan` rejected the plan | spent |

- `DV-07 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with `TimeSpan.ToString(@"hh\:mm", CultureInfo.InvariantCulture)`.
- Journal-level lines written from `CalcBar` are guarded once per session or on change. Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()`.

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Chart volume setting.** Every futures series on the chart (Data1 and the daily Data2) must use Build Volume On = Trade Volume.
- **Test (Cat. DV-07).** K-FL (fake levels: the same rules at the composite's 25th and 75th row percentiles instead of the HVN peaks); compare with PS-17 and the PS-03 canary; report longs and shorts separately (K-DR) and the 4 sweep cells separately. **Kill:** standard (Prog §6).
- **Frequency check (native trace).** Count warm sessions, `no-double`, double days, `not-balanced`, armed sides, `crossed-before-window`, first sends, touches, fills per side, `touch-unfilled`, `entry-cutoff` and each skip reason on the @ES 2024 smoke run; compare with the §1 synthetic estimate (about 0.7–2.2 fills per month). Report the per-trade reward / risk in ticks (the waist vs the stop); Coder's replay has a median target of 2.4–3.0 times the stop distance. Count equal-distance tie-break sends (Rev 1.1).
- **Off-MC tests** (new `tests/Dv07Tests`, DV-06 layout): pure `internal static class _Dv07Rules` outside `#if !DV07_OFFMC`. Cases: fewer than 5 non-partial profiles → `warmup`; `crossesRoll` skip; HVN pair = the two largest `peakVol` nodes (not the outermost peaks); valley equal to 0.30 × the smaller peak qualifies; waist tie rule; open equal to a peak fails `OpenInside`; `StopOk` on the structural and widened stop before `proposeSize`; `no-target` when the waist is within 1 tick; first-send check spends on a 09:40 trade-through and on a 09:45 close on the wrong side, not on an exact 09:40 touch; the 09:45 bar's own exact touch spends before sizing; one entry order per bar, nearer level; equal distance with the open above the midpoint → upper (short), below → lower (long), open exactly at the midpoint → lower (long); touch of an unsent level spends it; touch during a blackout pause spends; `size-0` keeps the level; same-bar fill and exit uses the day's entry; cut-off cancels and spends; `rollResetOn(1)` before any early return; invalid inputs → Error + throw; long mirror.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + daily (Data2, `AdvDataStream = 2`), Offline, chart from 2023-11-01, data through 2024-12-31 only, `AllocationPct = 0.50`, `TraceLevel = Journal`; re-insert the signal after the compile.

## 11. Acceptance criteria
Prog §6 plus the catalogue §2.3 controls. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_DV_07_RotationDoubleDistribution.Strategy.CS` in place (§14 item 10); keep `[IOGMode(IOGMode.Disabled)]` and the GX exits; drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting`, `sized()`, `widen()` and `rollSkip()`; limits `DV07LE` / `DV07SE`, `OrderCreator.Limit`, `Contracts.UserSpecified`. **Never add the file to `PLStudies.csproj`.**
- [ ] Header §8: "Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, ATR20d, AdvDataStream)."; `NeedsDaily = true`, `DailyConfig.dataStream = 2`, `atrLength = 20`, `atrRestartOnRoll = false` and `DevelopingSource = Own`, `OwnProfileWindow = Rth` in `Create()` and `StartCalc` before `base.StartCalc()`; RTH test by `IsRthValueBarEt`, not `IsRth()`.
- [ ] Composite count and `crossesRoll` checks once per session; HVN pair, valley, waist, balance gate, arm, first-send check, the first-send bar's own touch, one order per bar, touch spend, pending-limit lifecycle, long mirror (§3–§5a).
- [ ] `StopOk` on both the structural and the widened stop before `proposeSize`; once-per-run `ensureFloor()` with `m_floorResolved = false` in `StartCalc` / `resetRun`; event calendar in `Create()`; `newsWindow()`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `rollResetOn(1)` on every closed Data1 bar before any early return.
- [ ] `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`, `BreakEven = EBreakEven.Off`, `TrailMode = ETrailMode.None`, `MaxHoldDays = 0`, `mkt.BarMinutes = barMinutes(1)` (the port's `hold ? HoldOvernight : FlatBy` branch and `MaxHoldDays = hold ? 5 : 0` go).
- [ ] Nested `ESide`, `EDv07Balance`; `PortfolioFamily` = `"DV"`; roll gate `IsRollWindow(day) \|\| rollOn(1)`; `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement, the non-futures `Off` line and the header roll line kept.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; the 4-argument `proposeSize` on the entry path; `Contracts.UserSpecified`; `optionalCostFloor(1)`. `NoEntryMinutesBeforeFlat` (constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- [ ] `SandboxCompile` counts on `main` @ `78c79f7` (counting run, 7123 checks passed): as spec 51 §12 (`:203` 54, `:233` 61, `:256` 22, `:389` 49 / 67, `:453` 56, `:990–991` 141, `:994` 8, `:1063` 3, `:1066` 36 / 12, `:1241` 214, `:1326` 61 / 49 / 94, `:1361` 7 / 9). **DV-07 effect:** dropping `Gate` / `hostGate` / `entryCutoff()` for `entryOpen()` lowers `:203`, `:233`, `:389` `cutHosts`, `:1326` `gateHosts` and `cutHosts` by 1 each and raises `cutOwn` by 1; dropping `sandboxBook()` with `m_resting.On = true` lowers `:256` and `:453` by 1 each. DV-07 has no Data2 guard (`d2Hosts` unchanged). Keeping `ESessionExit.FlatBy` with `exitBar()` (and dropping the unused `HoldOvernight` branch) leaves `flatBy` / `gx` at 141 and `holds` at 36 (the port never selects the hold). Every count DV-07 lowers is exactly at its floor on `78c79f7`, so the DV-07 PR lowers each of those floors by 1, naming DV-07. Recompute at PR time.
- [ ] Add a dedicated DV-07 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, limit entries on both sides, at most one entry `Send` per bar, with the equal-distance tie-break on the side of the RTH open, no `hostGate`, no `sandboxBook`, `StopOk` on structural and widened stop before `proposeSize`, `DailyConfig.dataStream = 2`, composite count and `crossesRoll` checks, event calendar enabled, RTH test not `IsRth()`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Levels: from the last 5 completed RTH sessions' composite volume profile, the two largest HVNs with a valley ≤ 0.30 × the smaller peak between them; waist = the lowest smoothed row between. Balance: the RTH open between the two peaks. Entry: resting limits at the upper peak (short) and the lower peak (long) from 09:45 ET to the entry cut-off, first touch only, one entry per day. Stop: 0.15 × ATR20d beyond the peak, floored. Target: the waist. No trailing. Flat 15:55 ET.

## 14. Locked decisions (Ettienne, 2026-12-29)

**0 open questions remain.** All 10 items are **Locked (Ettienne, 2026-12-29)**, by Ettienne's decisions of 2026-12-29 at 1:25 PM CT (2:25 PM ET), which cover all 31 Batch 17 §14 items (11 / 10 / 10); every item is locked as recommended. Items 2 (HVN pair), 3 (balance gate) and 6 (target vs stop) carry design-risk flags from the frequency sanity check.
1. **Data layout — Locked (Ettienne, 2026-12-29): Data1 = @ES 1-minute (24h), Data2 = 1-day (ADV20 and ATR20d through `DailyConfig.dataStream = 2`), `AdvDataStream = 2`; chart from 2023-11-01 for a 2024 run.** Reason: same layout as SW-05 and the Batch 16 specs. Alternative: ATR20d aggregated from Data1 (the port). (§2, §3.)
2. **Composite and HVN pair (design-risk flag) — Locked (Ettienne, 2026-12-29): the last 5 completed non-partial Own RTH profiles (sweep {3, 5}), roll-free; the two composite HVNs with the largest `peakVol`, with the smoothed valley between them ≤ 0.30 × the smaller `peakVol`.** Reason: the catalogue's "two HVNs separated by an LVN ≤ 0.3 × peak" and the educator's note that the port's outermost peaks are not a double distribution. Alternative: the two HVNs adjacent to the deepest engine LVN (`comp.lvns`), which needs an LVN inside the width cap. (§3, §4 step 2.)
3. **Balance gate (design-risk flag) — Locked (Ettienne, 2026-12-29): `BalanceMode = OpenInside` — the RTH open strictly between the two peaks.** Reason: RG-02 is not built, and the strict reading (every pair of the 5 sessions' value areas overlapping by ≥ 50%, `ProfileMath.IsBalanced`) gives no fills in the replay (one limit sent in three synthetic years); the open-inside test keeps the idea inside the balance it fades. Alternatives: `VaOverlap` (strict, near zero), `Off` (each side needs only the open on its approach side; about 2.4–3.5 fills per month in the random-walk and trending replays). (§4 step 3.)
4. **Entry — Locked (Ettienne, 2026-12-29): resting limits at the peaks, first send on the 09:45 ET bar after the no-cross / approach-side check, the first-send bar's own touch spends, then the first RTH touch spends each level; one order per bar (the level nearer the close); one entry per trading day.** Reason: the catalogue's "limit at the HVN peak, first touch"; the PS-13 Rev 1.3 semantics, so Coder does not have to decide them again. Alternative: re-arm a level after an unfilled touch (not a first touch). (§4.)
5. **Stop — Locked (Ettienne, 2026-12-29): 0.15 × ATR20d beyond the peak (sweep {0.10, 0.15}), floored; `StopOk` on the structural and the widened stop before `proposeSize`.** Reason: the catalogue's f × ATR20d. (§5.)
6. **Target (design-risk flag) — Locked (Ettienne, 2026-12-29): the waist (the lowest smoothed composite row between the peaks), frozen at the arm; `no-target` if it is not 1 tick inside the level.** Reason: "target the center" [Dale] and "LVN waist" (Cat. DV-07). The reward / risk per trade varies widely, so the trace logs both in ticks; in Coder's replay the median target is 2.4–3.0 times the stop distance (Rev 1.1). Alternative: the midpoint of the two peaks (the port). (§5.)
7. **Exit — Locked (Ettienne, 2026-12-29): single target, GX flat-by 15:55 ET, no break-even, no trail, no time stop.** Reason: "no trailing" [Dale], and the levels are re-read each session. Alternative: hold overnight while the composite holds (a swing variant, not catalogued). (§5.)
8. **Attempts — Locked (Ettienne, 2026-12-29): one entry per trading day; each level spent by its first touch; `size-0` keeps the level and retries.** Reason: a resting limit's size can change on later bars (as PS-13). (§4 step 7.)
9. **Sides — Locked (Ettienne, 2026-12-29): both sides, `Side = Both`, reported separately.** Reason: the idea is symmetric ("shorts from upper, longs from lower"). (§5a.)
10. **File — Locked (Ettienne, 2026-12-29): rebuild in place**, keeping `sandbox/_DV_07_RotationDoubleDistribution.Strategy.CS` and the class name. Reason: no derived class depends on it. (Current code.)

**Frequency sanity check — Locked (Ettienne, 2026-12-29):** accept the §1 synthetic estimate (about 0.7–2.2 fills per month on @ES at the locked defaults) and verify it on the native 2024 smoke trace before any performance read; if double days are common but fills are near zero, check items 3 and 4 first.

## 15. Sources
Cat. DV-07, §2.1, §2.3 (DV table row: "Conflict (P3 analogue; Keller says centre is a destination)"); `specs/strategies/00-programme-overview.md` rev 1.73 §3–§8, §7.6a, §7.9; `specs/strategies/49-ps-13-volume-accumulation-breakout-first-touch.md` (Rev 1.3 first-send and touch semantics); `specs/strategies/48-dv-06-end-of-trend-day-cluster-pullback.md` (resting-limit lifecycle); `specs/strategies/30-sw-05-composite-gap-and-go.md` (composite count and roll checks); `/workspace/educator-notes/sandbox-studies/batch-01.md` (DV-07); the *Strategy-planning phase* Page queue row 56; code on `origin/main` @ `78c79f7`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_ProfileMath.Function.CS`, `_DailyContext.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_DV_07_RotationDoubleDistribution.Strategy.CS`, `sandbox/_DV_06_EndOfTrend.Strategy.CS`, `sandbox/_PS_13_RotationVolumeLevel.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `tests/SandboxCompile/Program.cs`; synthetic replay `/workspace/b17-diag/replay.py` (`dv07`); Coder's independent replay `/workspace/b17-diag-coder` (Rev 1.1).

## 16. Traceability
| Rule | Where specified |
|---|---|
| Composite, HVN pair, valley, waist | §3; §4 step 2; §14 item 2 |
| Balance gate | §4 step 3; §14 item 3 |
| Event semantics (first send, own-bar touch, touch, crossing, position, blackout, roll, cut-off) | §4 "Event semantics"; §14 item 4 |
| One order per bar, equal-distance tie-break (Rev 1.1) | §4 step 6 |
| Stop, target, structural and widened stop check | §4 step 4; §5; §14 items 5–6 |
| Frequency sanity check | §1; §10; §14 |
| `SandboxCompile` counts | §12 |
