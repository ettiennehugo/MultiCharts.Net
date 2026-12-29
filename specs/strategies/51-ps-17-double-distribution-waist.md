# PS-17 · Double-distribution waist trade — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `WaistTolFrac` (0.10) and `StopFrac` (0.25) are fractions of a price distance inside the profile (the peak-to-peak distance and the waist-to-old-peak distance); neither is a percentage.

**Rev 1.0 (draft), Tuesday 29 Dec 2026 (CT).** First Batch 17 spec for PS-17 (build-order row 54 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after PS-14), written for Coder's technical review and Ettienne's §14 decisions. Ettienne approved drafting the Batch 17 strategy specs on 2026-12-29 at 1:43 PM ET (12:43 PM CT). The Batch 17 scope (PS-17, SW-04, DV-07, rows 54–56) is the next three rows of that queue after row 53 (PS-14); the overview has no separate Batch 17 row. Checked against `origin/main` @ `78c79f7` (Batch 16 fully merged: code PRs #309 DV-06, #310 PS-14 and #311 PS-13, and spec PR #312, which took specs 49 and 50 to Rev 1.3 and the overview to rev 1.73). The semantics Coder had to decide for PS-13 (first send, touch, crossing, position open, blackout, roll window and cut-off) are pinned up front in §4 "Event semantics".

## 1. Purpose and edge (with sources)
- **Mechanism.** A day that builds two distributions has moved value. The low-volume waist (LVN) between them separates the old and the new value; participants who built the newer distribution defend the waist on the first pullback (Cat. PS-17 "Why it might work").
- **Source.** PS · Levy (double distribution: buy at the LVN between distributions); Keller B1 (B-profile waist: "the waist LVN decides which bell is accepted next", Keller B1 §2.2) (Cat. PS-17).
- **Evidence.** **E/D** · untested · Lit: Book (Cat. PS-17).
- **Rules (Cat. PS-17):** *Filter:* the developing profile has shape `Double` (`ProfileShape`) after 12:00, with the upper distribution POC newer. *Entry:* a pullback to the waist LVN ± δ, then a 5m HL. *Stop:* inside the lower distribution by 0.25 × waist-to-lower-POC distance, floored. *Target:* the upper distribution's high / developing VAH. *Next-day variant:* the same level on the following session's first test.
- **Sweep (Cat. PS-17):** "intraday vs next-day → 2". `Variant` ({Intraday, NextDay}) is the registered sweep axis (§8.1).
- **Frequency (est.):** 1–3 per month (Cat. PS-17). **Fails when:** the second distribution was a news shock that reverses (Cat. PS-17).
- **Needs:** F-DEV, F-PROF (`ProfileShape` on the *developing* profile; "verify it works on Own-dev") (Cat. PS-17). It does not: `ProfileShape(VpExtra)` returns `Unknown` for any profile that is not completed (`isCompleted`, `_VolumeProfileBase.Strategy.CS:1094–1099`, `:1164–1169`), which includes the developing Own RTH profile and a range profile that ends on the current bar. This spec therefore calls the static `ProfileMath.ProfileShape(vols, ValueAreaPercent)` (`_ProfileMath.Function.CS:164`) directly on the dense rows of the developing RTH range profile (§3). No shared engine is changed.
- **Test (Cat. PS-17):** K-FL. **Kill:** < 30 events in the W-M dev window → park as inconclusive; ≤ 0 R → kill.

**Frequency sanity check (up front).** Multi-condition setup: (a) the developing RTH profile is `Double` on a completed 5m bar at or after 12:00 ET, (b) the newer distribution is identified (RTH open on the old side of the waist, the setup bar's close on the new side, the POC in the new distribution), (c) a later pullback reaches the waist ± δ, (d) a 5m HL closes back on the new side within 6 bars, (e) the buy stop fills before the entry cut-off. **Synthetic replay (Analyst harness `/workspace/b17-diag`, the Batch 16 generator ported from `/workspace/b16-diag`: three synthetic regimes × 3 seeds, 2024 counted, per month = count / 36), fills per month (random walk / trending / mean-reverting):**

| Setup rule (§14 item 2) | Setups / month | Fills / month |
|---|---|---|
| Every 5m bar 12:00 ET → cut-off, POC in the new distribution (**recommended**) | 10.1 / 11.4 / 5.3 | **2.69 / 2.14 / 1.89** |
| Every 5m bar 12:00 ET → cut-off, no POC rule | 14.6 / 16.3 / 8.6 | 4.33 / 3.53 / 2.75 |
| One snapshot at the 12:00 ET bar only, no POC rule | 5.4 / 7.3 / 2.0 | 1.50 / 0.97 / 0.67 |
| One snapshot at 12:00 ET, POC in the new distribution | 2.6 / 3.9 / 1.1 | 0.75 / 0.58 / 0.31 |
| `Variant = NextDay` (no POC rule) | 6.7 / 9.4 / 2.0 | 1.31 / 1.47 / 0.28 |

At the recommended defaults the estimate is about **1.9–2.7 fills per month**, inside the catalogue's 1–3. Smoothing the rows (3-row centred mean) before the shape test changes the fills by at most 0.4 per month; `WaistTolFrac` 0.25 (the port's proximity) instead of 0.10 raises them by about 40%. **Design-risk flags:** (i) **item 2**, the shape test — `ProfileMath`'s `Double` test (second local peak ≥ 0.60 × POC volume, ≥ 25% of the range from the POC, valley ≤ 0.50 × the smaller peak) runs on raw one-tick rows and fires on many synthetic sessions (about 18% of completed synthetic RTH sessions on the one seed checked, and about 30–40% of 3-session composites); the synthetic generator's ranges are narrow (about 55 rows a day), so the native 2024 @ES trace must confirm the setup count before any performance read; (ii) **item 3**, "newer" — the catalogue does not define it; the recommended reading is RTH open on the old side, setup close and POC on the new side; (iii) **item 6**, the target — the session extreme at the HL bar can sit within 1 tick of the buy stop (about 0.06–0.14 `no-target` skips per month at the defaults).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 30m TPO, 5m trigger (Cat. PS-17). ES first; NQ as replication with its own RTH clock from the M-INSTR row (Prog §6 item 8). This spec uses the 1-minute volume profile, not a 30m TPO count (§14 item 1).
- **Chart layout (PROPOSED, §14 item 1).** Data1 = @ES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` (ADV20) as **Data2**, so the research chart sets `AdvDataStream = 2`. The port requires a Data2 series but never reads it (`if (!IsExist(2)) { logMissingData("Data2"); return; }`, `:189`); the rebuild drops that guard and uses Data2 as the daily series.
- **Native data requirements.** Data1 and Data2 from **2023-12-01** for a 2024 run (ADV20 needs 20 daily bars; the profile needs only the current session, and `NextDay` only the prior one). Both series Build Volume On = Trade Volume (§10).
- **Signal stream.** RTH 5-minute bars built from closed Data1 bars by ET clock buckets (as AV-07, spec 44, and PS-14, spec 50); the touch, the HL and the waist-lost test run on completed 5-minute bars. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)`.
- **Bar time.** MultiCharts stamps a bar with its **end** time. A built 5-minute bar is complete on the Data1 bar whose ET close equals the bucket end.
- **RTH bars (Batch 6 B1 lesson).** A built 5-minute bar counts only when its ET start is at or after 09:30 and its ET close is at or before the RTH value end (`IsRthValueBarEt`, `_VolumeProfileFuturesBase.Strategy.CS:423`). The port gates on `IsRth()` (`:192`, `:194`) and marks 5-minute steps by `(int)tod.TotalMinutes % 5 == 0` (`:196`). The rebuild uses `IsRthValueBarEt` and ET clock buckets.
- **Volume.** The profile uses total bar volume (the range-profile builder over the Data1 ring), not bid/ask footprint. Every futures series on the chart must still use Build Volume On = Trade Volume (§10).
- **Data.** 1m · W-M (Jun 2016 → Oct 2026, ≈2,500 sessions) (Cat. PS-17).

## Current code on `main` (checked on `origin/main` @ `78c79f7`)
`sandbox/_PS_17_DoubleDistributionWaist.Strategy.CS` (class `_PS_17_DoubleDistributionWaist`, base `_VolumeProfileFuturesBase`, 286 lines) is a sandbox port with later shared fixes (the #159 sizer, the flat-by cut-off, `NoEntryMinutesBeforeFlat`). It uses GX for exits (`createGxOrders` and `GxOrderPrefix` in `Create()`, `:174`; `exitBar()`, `:188`) and enters through the old gate path: `Gate` / `ExitMode` inputs (`:160–161`), `entryGateNeeds` (`:181`), `hostGate` (`:255–259`), `entryCutoff()` (`:247–254`), `honorExit()` (`:263`) and `sandboxBook()` with `m_resting.On = true` (`:208`, `:267–284`). Educator review: **major gaps** — "Uses developing shape/HVNs (empty in backtests); waist is mid-HVN, not the LVN" (`batch-02.md` PS-17). The root cause of "empty" is the completed-profile guard: `ProfileShape(dev)` (`:198`) is called on `RangeProfileAfter(1, m_open, Bars.Time[0])`, which ends on the current bar, so `isCompleted` is false and the shape is always `Unknown`; the port never trades. Further gaps: `m_open` is the first RTH bar's time and `RangeProfileAfter` excludes its start, so the 09:31 bar is dropped (`:192`, `:197`); the waist is the midpoint of the lowest and highest HVN peaks (`:199–201`); the "HL" compares the lows of two 5-bar blocks read with deep `Bars.Low[5]` / `ringAgo` (`:202–204`); there is no newer-distribution test and no short side; the stop is widened per call (`widen`, `:211–218`); `sized()` calls the 3-argument `proposeSize` (`:222`); no next-day variant. PS-17 is in `SizerBatch2` (`tests/SandboxCompile/Program.cs`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Profile | Developing RTH range profile from 09:30 ET (exclusive start) through the bar completing the 5m bar (§3) | `RangeProfileAfter(1, m_open, now)`, drops 09:31 (`:197`) |
| Shape | `ProfileMath.ProfileShape(denseVols, ValueAreaPercent) == Shape.Double` on the dense rows (§14 item 2) | `ProfileShape(dev)`, always `Unknown` (`:198`) |
| Peaks | The POC row and the first second peak that passes the `Double` test (same loop as `ProfileMath`) (§3) | lowest and highest HVN peaks (`:199–200`) |
| Waist | Lowest row of the 3-row-smoothed histogram strictly between the two peaks (§14 item 4) | midpoint of the peaks (`:201`) |
| Newer side | RTH open on the old side, setup close and POC on the new side (§14 item 3) | missing (long only) |
| Window | Setup on completed RTH 5m bars with ET close from 12:00 until the entry cut-off (§14 item 2) | `tod ≥ rthStart + 150` on `% 5` marks (`:196`) |
| Touch | Completed 5m bar reaching waist ± δ, δ = `WaistTolFrac` (0.10) × peak distance, at least 1 tick (§14 item 5) | `\|barLo − waist\| ≤ 0.25 × (hi.peak − lo.peak)` (`:204`) |
| HL | First completed 5m bar after the touch with low > previous 5m low and close beyond the waist, within `HlBars` (6) bars (§14 item 5) | 5-bar block lows (`:202–204`) |
| Entry | Buy stop 1 tick above the HL bar's high (§4 step 6) | buy stop above the 5-bar high (`:205`) |
| Stop | Waist − `StopFrac` (0.25) × (waist − old peak), floored (§5) | same formula, widened per call (`:206`) |
| Target | The session extreme at the HL bar (the new distribution's far edge) (§14 item 6) | upper HVN peak (`:207`) |
| Variant | `Intraday` (primary) / `NextDay` (sweep) (§14 item 7) | missing |
| Exit | GX flat-by 15:55 ET (§14 item 8) | GX `FlatBy` (`:231`) |
| News | Tier-1 `EventBlackout`; `NewsExitMinutes` | calendar not enabled |
| PortfolioFamily | `"PS"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present (`:156`) |

### Rebuild in place (§14 item 11)
- Keep the file and class name `sandbox/_PS_17_DoubleDistributionWaist.Strategy.CS` / `_PS_17_DoubleDistributionWaist` and rebuild it in place. No derived class depends on it.
- Drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting`, `m_restPx` / `m_restBuy` / `m_restQty`, `sized()`, `widen()`, `lbBar()` and the unread Data2 guard. Add stop entries `PS17LE` / `PS17SE` (`OrderCreator.Stop`, `Contracts.UserSpecified`), sent through `(entryOpen() ? m_le : null)?.Send(px, m_q)` / `(entryOpen() ? m_se : null)?.Send(px, m_q)` and sized with the direct 4-argument `proposeSize`.
- Keep the GX exits.

## 3. Engines
- **5-minute bars.** Built from closed Data1 bars by ET clock buckets, kept in member lists (no deep `Bars[k]` reads), as AV-07 (spec 44).
- **Developing RTH profile (F-PROF).** `VpExtra RangeProfileAfter(int stream, DateTime t0, DateTime t1)` (`_VolumeProfileBase.Strategy.CS:3353`): closed Data1 bars with t0 < time ≤ t1. t0 = the session's 09:30 ET stamp in exchange time (exclusive, so the 09:31 bar is the first bar in); t1 = the time of the Data1 bar that completes the 5-minute bar. `RangeProfiles.enabled = true` in `Create()` (the port already sets it, `:174`). Missing profile or range-profile coverage < 0.95 → `no-profile` (as PS-13, spec 49 §4 step 3).
- **Dense rows and shape.** `ProfileMath.ToDense(prices, vols, tickSize(), out p, out v)` (`_ProfileMath.Function.CS:31`) on `e.levels[i].price` / `e.levels[i].total` (as `denseOf`, `_VolumeProfileBase.Strategy.CS:1101–1108`, which is private). Shape = `ProfileMath.ProfileShape(v, ValueAreaPercent)` (`:164`; thresholds `SHAPE_DOUBLE_PEAK` 0.60, `SHAPE_DOUBLE_VALLEY` 0.50, `SHAPE_DOUBLE_SEPARATION` 0.25, `:24–26`). Only `Shape.Double` qualifies.
- **Peaks and waist (strategy-private `_Ps17Rules`).** `DoublePeaks(v, out pocIdx, out peakIdx)` repeats the `Double` loop of `ProfileMath.ProfileShape` exactly (POC = the raw argmax row, as `ValueAreaExpansion`; scan i = 1 … n − 2 upward; the first i that passes returns), so it finds a pair if and only if the shape is `Double` (off-MC test). Old peak / new peak = the two rows ordered by §4 step 3. **Waist** = the lowest row of the 3-row centred mean of `v` strictly between the two peaks (ties: the row nearest the midpoint of the two peaks, then the lower row). The smoothing length matches the engine's node smoothing (`DEFAULT_SMOOTH_TICKS` 3, `_VolumeProfileBase.Strategy.CS:29`), but it is a private copy; the engine's private `smooth()` is not called or changed.
- **F-SESS.** `sessionClock`, `tradingDayKey`, `GlobexDate`, `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`), `rollResetOn(1)` (`:4500`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`; `EventBlackout` (`_CustomSignal.Strategy.CS:1672`). `newsWindow()`, `minutesToNews()`, `ensureFloor()` and `barMinutes(int ds)` are strategy-private helpers copied from `sandbox/_PS_19_PoorHighRun.Strategy.CS:767–800`.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION, M-DAILY and M-AVWAP are not used; the developing Own RTH profile (`RthProfile()`) is not needed. No shared engine is changed. **Engines run only when used:** the range profile is built only on completed 5m bars from 12:00 ET while no setup is frozen (`Intraday`), or once at the last RTH value bar (`NextDay`).

## 4. Entry rules (long shown: the newer distribution is the upper one; the short side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar).** (00) **Roll reset:** check `rollResetOn(1)` on **every** closed Data1 bar, before any early return; on a hit, cancel a working stop (`exitDisarm()` when `GxArmed` while flat) and clear the setup (`roll-window`). (0) Day reset (step 1). (1) Working-stop lifecycle (§5): fill check, same-bar fill-and-exit check, cut-off and invalidation cancels. (2) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (3) If this bar completes an RTH 5m bar: setup detection (step 2–4), then touch, waist-lost and HL (steps 5–6). (4) At the end of the bar, send at most one entry order (`sendEntry()`); any cancel is applied before the send.

**Event semantics (pinned up front; the PS-13 lessons).**
- **First send.** The setup forms on a completed 5m bar with ET close ≥ 12:00, so the entry window (09:45 ET to the cut-off) is always open when it forms (`Intraday`). There is no resting order before the HL: the first and only stop is sent on the close of the Data1 bar that completes the HL 5m bar (step 6), if that bar is inside the entry window. `NextDay`: an HL whose 5m bar closes before 09:45 ET is skipped (`before-0945`, setup kept, the wait continues).
- **Touch.** A touch is judged only on completed RTH 5m bars **after** the setup bar (the setup bar never counts): long, the bar's low ≤ waist + δ. Touches are not judged on single Data1 bars, outside RTH value bars, or on the setup bar.
- **Crossing (waist lost).** A completed RTH 5m close < waist − δ spends the setup: before the touch it is `waist-lost`, after the touch `hl-failed`. On a bar that both touches and closes below waist − δ, the close wins (`waist-lost`). A wick through waist − δ that closes back above it is not a crossing.
- **Position open.** One entry per trading day: after a fill the setup is spent and nothing else is sent that day. While a position is open, setup detection and the touch / HL state machine do not run (`position-open` is logged once if an HL forms while a position is open).
- **Blackout and news.** Setup detection, touch and crossing checks run through a tier-1 `EventBlackout` or the `NewsExitMinutes` window (they only read the profile and price). An HL that completes inside the blackout or news window is skipped (`event-blackout` / `news`; setup kept, the HL wait continues within `HlBars`). A working stop is not resent while the blackout or news window holds (paused; the setup is not spent by the pause); it is resent on the next bar outside the window if the setup is still live.
- **Roll window.** On a roll-window day (`IsRollWindow(day) \|\| rollOn(1)`) no setup is evaluated (`roll-window` once); `rollResetOn(1)` clears a live setup and cancels a working stop.
- **Cut-off.** No setup forms and no stop is sent once `entryOpen()` is false. A working stop is cancelled at the cut-off and the setup is spent (`entry-cutoff`). Setups are same-session only (`Intraday`); a `NextDay` setup is valid for the one following session only.

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), clear the setup, the touch / HL state, the 5m bar lists and the attempt flag; cancel any working stop. `StartCalc` clears all state.
2. **Setup detection (`Variant = Intraday`; §14 item 2).** On each completed RTH 5m bar whose ET close is ≥ 12:00 and while `entryOpen()` is true, the position is flat, no setup is frozen today and the day is not a roll-window day: build the developing RTH profile (§3); `no-profile` if missing; compute the shape; if not `Double`, nothing (counted `no-double` in the day summary, not logged per bar). If `Double`, find the peaks and the waist (§3) and apply step 3. The first bar that passes steps 2–3 **freezes** the setup for the day: old peak, new peak, waist, δ and the setup bar (logged `PS-17 SETUP`). Later bars do not re-evaluate the shape.
3. **Newer distribution (§14 item 3).** Long setup when (a) `Session.rthOpen < waist`, (b) the setup bar's close > waist and (c) the profile's POC row (the raw argmax) is above the waist; the new peak is then the upper peak and the old peak the lower one. Short setup is the mirror (§5a). Otherwise `no-newer-side` (Info, rate-limited per day; shape checks continue on later bars). An RTH open exactly at the waist is not on either side.
4. **`Variant = NextDay` (sweep, §14 item 7).** On the last RTH value bar of a session, build the full-session RTH profile and apply steps 2–3 with the session's last close in place of the setup bar's close; a pass stores tomorrow's setup. On the next session the setup is live from its first RTH 5m bar if `Session.rthOpen > waist` (long; open on the new side) — otherwise `open-wrong-side` (spent). Touch, waist-lost and HL then follow steps 5–6 from the first completed RTH 5m bar; HLs before 09:45 ET are skipped (`before-0945`). No intraday setup is formed in `NextDay` mode.
5. **Touch and waist-lost (§14 item 5).** δ = max(1 tick, `WaistTolFrac` × (new peak − old peak)), frozen at the setup (equality qualifies throughout). On each completed RTH 5m bar after the setup bar while no touch is recorded: close < waist − δ → spend (`waist-lost`); else low ≤ waist + δ → record the **touch bar**.
6. **HL and entry (§14 items 5, 6).** Count the completed RTH 5m bars after the touch bar (the touch bar itself is never counted and cannot be the HL; it is the previous bar for the first counted bar). On each counted bar: close < waist − δ → spend (`hl-failed`); else if low > the previous 5m bar's low **and** close > waist, it is the **HL bar**; if no HL appears within `HlBars` (6) counted bars → spend (`hl-timeout`). On the HL bar: planned entry = HL high + 1 tick. Structural stop = waist − `StopFrac` × (waist − old peak); widened stop = min(structural, entry − `m_floorTicks` × tick). **Stop check (AV-07 / VW-04 bug class):** `StopOk(+1, entry, structural)` **and** `StopOk(+1, entry, widened)` — each stop at least 1 tick below the planned entry — otherwise skip `stop-beyond-entry` (setup spent); both checks run **before** `proposeSize`. Target per §5; `no-target` (spent) if it is not at least 1 tick above the entry. Gates: `entryOpen()` (`entry-cutoff`, spent), `EventBlackout` / `newsWindow()` (`event-blackout` / `news`, kept, wait continues), `Side` (`side-off`, spent). Then q = `proposeSize(+1, entry, structural, widened)`; q < 1 → `size-0` (spent; a later HL would be a different setup bar, as PS-14 §4 step 7). Then `exitPlan` and buy stop `PS17LE` at the entry through `(entryOpen() ? m_le : null)?.Send(entry, m_q)`.
7. **Attempts (§14 item 9).** One setup per day, one HL stop per setup, one entry per trading day. A setup is spent by a fill, `waist-lost`, `hl-failed`, `hl-timeout`, `stop-beyond-entry`, `no-target`, `side-off`, `size-0`, `entry-cutoff`, `open-wrong-side`, `roll-window` or the session end.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`; §14 item 10).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Working-stop lifecycle** | Direct lifecycle, no `sandboxBook()`. On each closed Data1 bar while the stop is working: (a) fill check — position open → filled, setup spent; **same-bar fill and exit:** while flat, working and `!GxArmed` means the stop filled and GX closed the trade on the same bar (`gxNoteEmbeddedFillStop`, `_CustomSignal.Strategy.CS:8108–8116`): setup spent, never resend; (b) a completed 5m close < waist − δ → cancel (`hl-failed`); (c) cancel at the entry cut-off (`entry-cutoff`), on `rollResetOn(1)` (`roll-window`) and at the day reset; (d) while `EventBlackout` or `newsWindow()` holds, or outside RTH value bars, do not resend (paused); (e) otherwise resend on each RTH value bar through `(entryOpen() ? m_le : null)?.Send(entry, m_q)`; `exitPlan` again only when `q != m_restQty \|\| !GxArmed`. Every cancel clears the working stop and calls `exitDisarm()` (`:8119`) when `GxArmed` while flat. Entry, stops and target are frozen at the HL bar; q is recomputed on each send. | PS-13 spec 49 §5 |
| **Initial stop** | Waist − `StopFrac` (0.25) × (waist − old peak), frozen at the HL bar; widened to `m_floorTicks` ticks below the entry when closer. `PS17LS`. `StopOk` on both the structural and the widened stop before `proposeSize` (§4 step 6). | Cat. PS-17 "inside the lower distribution by 0.25 × waist-to-lower-POC distance, floored" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()` into `m_floorTicks` behind `m_floorResolved`, with `m_floorResolved = false` in `StartCalc` / `resetRun`; never per call as the port (`:213`). @ES floor 14 ticks. A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | `TargetMode = DistExtreme` (default): the RTH session high so far at the HL bar (the upper distribution's high), frozen; `TargetMode = DevVah`: the VAH of the developing RTH range profile at the HL bar. `no-target` if not at least 1 tick above the entry. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = target − entry`. | Cat. PS-17 "upper distribution's high / developing VAH"; §14 item 6 |
| **Session flatten** | `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (15:55 ET, early-close aware). | Cat. §2.1 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | §14 item 8 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 0`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "PS17"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: buy stop `PS17LE` (`m_le`) / sell stop `PS17SE` (`m_se`), `OrderCreator.Stop`, `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`): `PS17LS` / `PS17SS`, `PS17LT` / `PS17ST`, `PS17LX` / `PS17SX`, `PS17LF` / `PS17SF`. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (the newer distribution is the lower one; mirror)
| Item | Short rule |
|---|---|
| Newer side | `Session.rthOpen > waist`, setup close < waist, POC row below the waist; new peak = lower peak, old peak = upper peak. `NextDay`: `Session.rthOpen < waist` next session. |
| Touch | Completed RTH 5m bar after the setup bar with high ≥ waist − δ. |
| Waist lost | Completed RTH 5m close > waist + δ: `waist-lost` before the touch, `hl-failed` after. |
| LH | First counted bar with high < the previous 5m high and close < waist, within `HlBars`. |
| Entry | Sell stop `PS17SE` at LH low − 1 tick. |
| Stop | Waist + `StopFrac` × (old peak − waist); widened to `m_floorTicks` above the entry when closer; `StopOk` on both, each at least 1 tick above the entry. `PS17SS`. |
| Target | RTH session low so far at the LH bar (`DevVah` mirror: developing VAL); at least 1 tick below the entry. `PS17ST`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): size = min(capital allocation, `RiskPct` (0.01) risk at the widened stop including the point value, `MaxAdvPct` (0.2) volume cap). Inputs `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (`_PortSize.FixedContractsDefault`, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 2`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`), replacing the port's 3-argument `sized()` (`:222`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule (§9).
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-17 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** Setups on completed RTH 5m bars with ET close from 12:00 (`Intraday`); entries from 09:45 ET (Prog §7.6a) until the entry cut-off (about 15:30 ET).
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- **News.** As §4 "Event semantics": detection runs through the blackout; an HL inside it is skipped (kept); a working stop pauses. `NewsExitMinutes` default 0 = off.
- **Holidays.** On an early-close day the flat-by and the entry cut-off move earlier; with a 13:00 ET close the setup window (12:00 → cut-off) is empty or very short, so half days rarely trade. `NextDay` does not store a setup from a half day.
- **Rolls.** `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement (`Off` on a non-futures symbol); no setup on a roll-window day (`IsRollWindow(day) \|\| rollOn(1)`); `rollResetOn(1)` clears the setup. `NextDay` does not carry a setup across a roll splice.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `Variant` | enum `EPs17Variant { Intraday, NextDay }` | Intraday | — | Intraday, NextDay | Sweep axis (Cat. PS-17) | Same-day waist or next session's first test |
| `TargetMode` | enum `EPs17Target { DistExtreme, DevVah }` | DistExtreme | — | DistExtreme, DevVah | Fixed | Session extreme or developing VAH / VAL |
| `WaistTolFrac` | double | 0.10 | × peak-to-peak distance | (0, 0.5] | Fixed | δ around the waist (at least 1 tick) |
| `HlBars` | int | 6 | 5m bars | 1–24 | Fixed | Bars allowed for the HL after the touch bar |
| `StopFrac` | double | 0.25 | × (waist − old peak) | (0, 1] | Fixed | Stop depth inside the old distribution |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

The setup start (12:00 ET), the entry start (09:45 ET), the waist smoothing (3 rows) and the shape thresholds (`ProfileMath.SHAPE_*`) are constants. `EPs17Target` is named so it does not clash with GX `ETargetMode`.

```csharp
public enum ESide { Both, LongOnly, ShortOnly }       // default Both
public enum EPs17Variant { Intraday, NextDay }       // default Intraday
public enum EPs17Target { DistExtreme, DevVah }      // default DistExtreme
```

`Gate` and `ExitMode` are dropped.

**Input validation.** `StartCalc` checks `0 < WaistTolFrac <= 0.5`, `1 <= HlBars <= 24`, `0 < StopFrac <= 1`, `0 <= NewsExitMinutes <= 120` and `NoEntryMinutesBeforeFlat >= 0`; any value outside its range logs an `Error` naming the input and throws `ArgumentException`. Enum inputs are typed; no `Enum.Parse` or reflection.

### 8.2 Long / Short input pairs
No Long/Short pairs: the shape, waist, HL and stop rules are symmetric in the profile, and `Side` selects the sides.

## 9. Logging
Prog §8, prefix `PS-17`. Per-line `File.AppendAllText` through the base trace.
- `PS-17 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `Variant`, `WaistTolFrac`, `HlBars`, `StopFrac`, `TargetMode`, `Side`, `shape(ProfileMath 0.60/0.50/0.25)`, `daily(Data2)`, `family(PS)`.
- `PS-17 SETUP time() side() oldPeak() newPeak() waist() delta() poc() rthOpen() close() rows()` once per setup (Journal); `PS-17 TOUCH time() low()`; `PS-17 HL time() entry() stop() target() targetSrc()`; `PS-17 DAY setups() noDouble() noNewer()` once per day (Journal).
- **Skip reasons** through `logSkip(reason, detail)` (`_CustomSignal.Strategy.CS:6140`; Info, rate-limited per reason per trading day: the detail is written on the first occurrence, later ones are counted in the summaries), each with the reason, risk$ (when a stop exists) and the binding cap or rule:

| Reason | When | Setup |
|---|---|---|
| `no-profile` | range profile missing or coverage < 0.95 | — (next 5m bar) |
| `no-newer-side` | `Double` but the open / close / POC test fails | — (next 5m bar) |
| `waist-lost` | 5m close beyond waist ∓ δ before the touch | spent |
| `hl-failed` | 5m close beyond waist ∓ δ after the touch (cancels a working stop) | spent |
| `hl-timeout` | no HL within `HlBars` counted bars | spent |
| `before-0945` | `NextDay`: HL bar closes before 09:45 ET | kept |
| `open-wrong-side` | `NextDay`: next RTH open not on the new side | spent |
| `stop-beyond-entry` | structural or widened stop not ≥ 1 tick beyond the planned entry | spent |
| `no-target` | target not ≥ 1 tick beyond the entry | spent |
| `size-0` | sizer q < 1 | spent |
| `side-off` | `Side` blocks the side | spent |
| `roll-window` | roll-window day or `rollResetOn(1)` | cleared |
| `event-blackout` / `news` | HL inside the tier-1 blackout / `NewsExitMinutes` window | kept (wait continues) |
| `entry-cutoff` | HL after the cut-off, or a working stop cancelled at the cut-off | spent |
| `position-open` | an HL forms while a position is open | — |

- `PS-17 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with `TimeSpan.ToString(@"hh\:mm", CultureInfo.InvariantCulture)`.
- Journal-level lines written from `CalcBar` are guarded once per setup or on change. Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()`.

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Chart volume setting.** Every futures series on the chart (Data1 and the daily Data2) must use Build Volume On = Trade Volume.
- **Test (Cat. PS-17).** K-FL (fake waists: the same rules at a random row between the two peaks instead of the waist); report longs and shorts separately (K-DR) and the two `Variant` cells separately. **Kill:** < 30 events in the W-M dev window → park as inconclusive; ≤ 0 R → kill.
- **Frequency check (native trace).** Count completed-5m shape checks from 12:00 ET, `Double` bars, setups, `no-newer-side`, touches, `waist-lost`, HLs, `hl-failed` / `hl-timeout`, stops sent, fills and each skip reason on the @ES 2024 smoke run; compare with the §1 synthetic estimate (about 1.9–2.7 fills per month). If `Double` fires on most sessions, report the share of completed RTH profiles that are `Double` and check §14 item 2 first.
- **Off-MC tests** (new `tests/Ps17Tests`, AV-07 layout): pure `internal static class _Ps17Rules` outside `#if !PS17_OFFMC`. Cases: `DoublePeaks` finds a pair iff `ProfileMath.ProfileShape` returns `Double` (random histograms); waist = lowest smoothed row strictly between the peaks, tie rule; newer side with open below / close above / POC above; open exactly at the waist → no side; δ at least 1 tick; touch on the setup bar ignored; close below waist − δ before the touch → `waist-lost`, on the touch bar the close wins; HL on counted bar 6 accepted, bar 7 → `hl-timeout`; touch bar cannot be the HL; close equal to waist − δ is not a crossing; `StopOk` on the structural and widened stop before `proposeSize`; `no-target` when the session high is within 1 tick; `DevVah` target; `NextDay` open on the old side → `open-wrong-side`, HL before 09:45 → `before-0945`; blackout HL skipped with the wait continuing; working stop cancelled at the cut-off; `rollResetOn(1)` before any early return; one entry per day; invalid inputs → Error + throw; short mirror.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + daily (Data2, `AdvDataStream = 2`), Offline, chart from 2023-12-01, data through 2024-12-31 only, `AllocationPct = 0.50`, `TraceLevel = Journal`; re-insert the signal after the compile.

## 11. Acceptance criteria
Prog §6 plus the catalogue §2.3 controls. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_17_DoubleDistributionWaist.Strategy.CS` in place (§14 item 11); keep `[IOGMode(IOGMode.Disabled)]` and the GX exits; drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting`, `sized()`, `widen()`, `lbBar()` and the unread Data2 guard; entries `PS17LE` / `PS17SE`, `OrderCreator.Stop`, `Contracts.UserSpecified`. **Never add the file to `PLStudies.csproj`.**
- [ ] RTH 5m bars by ET clock buckets, tested through `IsRthValueBarEt`, never `IsRth()`; header §8: "Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."; `RangeProfiles.enabled = true`; range profile from the 09:30 ET stamp (exclusive).
- [ ] `ProfileMath.ProfileShape` on dense rows; `_Ps17Rules.DoublePeaks`, waist, newer side, δ, touch, waist-lost, HL, entry, stop, target, `NextDay`, short mirror (§3–§5a).
- [ ] `StopOk` on both the structural and the widened stop before `proposeSize`; once-per-run `ensureFloor()` with `m_floorResolved = false` in `StartCalc` / `resetRun`; event calendar in `Create()`; `newsWindow()`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `rollResetOn(1)` on every closed Data1 bar before any early return.
- [ ] `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`, `BreakEven = EBreakEven.Off`, `TrailMode = ETrailMode.None`, `MaxHoldDays = 0`, `mkt.BarMinutes = barMinutes(1)`.
- [ ] Nested `ESide`, `EPs17Variant`, `EPs17Target`; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) \|\| rollOn(1)`; `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement, the non-futures `Off` line and the header roll line kept.
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; the 4-argument `proposeSize` on the entry path; `Contracts.UserSpecified`; `optionalCostFloor(1)`. `NoEntryMinutesBeforeFlat` (constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- [ ] `SandboxCompile` counts on `main` @ `78c79f7` (counting run, 7123 checks passed): `:203` gate hosts 54 (`>= 54`), `:233` wired 61 (`>= 61`), `:256` `books` 22 (`>= 22`), `:389` `cutHosts` / `cutOwn` 49 / 67 (`>= 49` / `>= 49`), `:453` `sandboxBook` windows 56 (`>= 56`), `:990–991` `flatBy` / `gx` == 141, `:994` `mf` 8 (`>= 8`), `:1063` `maxHold1` 3, `:1066` `holds == 36 && byHeader == 12`, `:1241` `table` 214 (`>= 213`), `:1326` `gateHosts` 61 (`>= 61`), `cutHosts` 49 (`>= 49`), `d2Hosts` 94 (`>= 94`), `:1361` `sideWired` / `sideHosts` 7 / 9. **PS-17 effect:** dropping `Gate` / `hostGate` / `entryCutoff()` for the own-entry `entryOpen()` pattern lowers `:203`, `:233`, `:389` `cutHosts`, `:1326` `gateHosts` and `cutHosts` by 1 each and raises `cutOwn` by 1; dropping `sandboxBook()` with `m_resting.On = true` lowers `:256` and `:453` by 1 each; dropping the unread Data2 guard lowers `d2Hosts` by 1. The port already selects `ESessionExit.FlatBy` with `exitBar()`, so `flatBy` / `gx` stay 141; `holds`, `mf`, `table` and `sideWired` / `sideHosts` unchanged (the nested `ESide` does not use `sideAllows`). Every count PS-17 lowers is exactly at its floor on `78c79f7`, so the PS-17 PR lowers each of those floors by 1, naming PS-17. Recompute at PR time.
- [ ] Add a dedicated PS-17 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, stop entries on both sides, no `hostGate`, no `sandboxBook`, `StopOk` on structural and widened stop before `proposeSize`, event calendar enabled, RTH test not `IsRth()`, `ProfileMath.ProfileShape` on dense rows, not `ProfileShape(VpExtra)` on a developing profile).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Setup: from 12:00 ET, the developing RTH 1-minute volume profile is a double distribution (ProfileMath Double test on the raw rows), with the RTH open on the old side of the waist and the close and POC on the new side. Waist = the lowest smoothed row between the two peaks. Entry: after the first pullback to the waist ± 0.10 × peak distance, the first 5m HL that closes above the waist within 6 bars; buy stop 1 tick above it. Stop: waist − 0.25 × (waist − old peak), floored. Target: session high so far (the new distribution's far edge). Flat 15:55 ET. Short mirror when the lower distribution is newer. Variant: the same waist on the next session's first test.

## 14. Open decisions for Ettienne (each with a recommended default)

**11 open items**, each with a recommended default and the reason. Items 2 (shape test and window), 3 (newer side) and 6 (target) carry design-risk flags from the frequency sanity check.
1. **Data layout — Recommended: Data1 = @ES 1-minute (24h), Data2 = 1-day (ADV20), `AdvDataStream = 2`; the profile is the 1-minute volume profile of the current RTH session (from 09:30 ET, exclusive start); the port's unread Data2 guard is dropped. Chart from 2023-12-01 for a 2024 run.** Reason: the volume profile is what the engine already builds, and the catalogue's "30m TPO" only describes the reading; a TPO count would need a new engine. Alternative: a 30-minute TPO profile (new engine work). (§2, §3.)
2. **Shape test and window (design-risk flag) — Recommended: `ProfileMath.ProfileShape(denseVols, ValueAreaPercent) == Double` on the raw rows of the developing RTH range profile, checked on every completed RTH 5m bar with ET close from 12:00 until the entry cut-off; the first bar that also passes item 3 freezes the setup for the day.** Reason: it is the engine's own `Double` definition (the catalogue names `ProfileShape`), and the port's call on the developing profile can never return `Double`. Synthetic: 1.9–2.7 fills per month with item 3 as recommended. Alternatives: one snapshot at the 12:00 ET bar (0.3–0.75 per month with the POC rule); a 3-row smoothed histogram (changes fills by ≤ 0.4 per month). (§1, §3, §4 step 2.)
3. **Newer distribution (design-risk flag) — Recommended: long when the RTH open is below the waist, the setup bar's close is above it and the POC row is above it (short mirror).** Reason: "with the upper distribution POC newer" (Cat. PS-17) reads as the new distribution holding the POC; the open-on-the-old-side test makes "newer" a time order, not just a location. Without the POC rule the synthetic fills rise to 2.8–4.3 per month, above the catalogue's 1–3. Alternative: open/close test only, no POC rule. (§4 step 3.)
4. **Waist — Recommended: the lowest row of the 3-row centred mean strictly between the POC row and the second peak (ties: nearest the peaks' midpoint, then lower).** Reason: Levy and Keller trade the LVN between the distributions; the port's midpoint of the HVN peaks is not an LVN. Alternative: the deepest engine LVN (`e.lvns`) between the peaks, which may be missing when the valley is wider than the LVN width cap (`MaxLvnFractionOfRange` 0.12). (§3.)
5. **Touch and HL — Recommended: δ = max(1 tick, 0.10 × peak-to-peak distance); a touch is a completed RTH 5m bar after the setup bar with low ≤ waist + δ; the HL is the first completed 5m bar after the touch bar with a higher low and a close above the waist, within `HlBars` = 6 bars; a 5m close below waist − δ spends the setup (`waist-lost` / `hl-failed`).** Reason: the HL is PS-13's locked Hl definition (spec 49 §4 step 7), and the close rule is Keller's "the waist decides which bell is accepted". Alternative: δ = 0.25 × peak distance (the port's proximity; about 40% more fills). (§4 steps 5–6.)
6. **Stop and target (design-risk flag) — Recommended: stop waist − 0.25 × (waist − old peak), floored, `StopOk` on the structural and the widened stop before `proposeSize`; target the RTH session high so far at the HL bar (`TargetMode = DistExtreme`), `no-target` if within 1 tick.** Reason: the stop is the catalogue's; the session high is the new distribution's high, which the catalogue names first. About 0.06–0.14 `no-target` skips per month in the replay at the defaults. Alternative: the developing VAH (`DevVah`), which is often inside the new distribution and closer. (§5.)
7. **Variant — Recommended: `Intraday` as the primary build; `NextDay` built as the registered sweep cell (the completed session's double distribution, the same waist on the next session's first test, open on the new side required).** Reason: the catalogue's sweep is "intraday vs next-day → 2"; `NextDay` gives about 0.3–1.5 fills per month in the replay. Alternative: build `Intraday` only. (§4 step 4.)
8. **Exit — Recommended: single target, GX flat-by 15:55 ET, no break-even, no trail, no time stop.** Reason: the catalogue gives one target and the idea is intraday. (§5.)
9. **Attempts — Recommended: one setup per day (frozen at the first qualifying bar), one HL stop per setup, one entry per trading day; `size-0` spends the setup.** Reason: a later HL after a skip would be a different signal bar; PS-14 spends on `size-0` for the same reason. Alternative: keep waiting for a second HL within `HlBars`. (§4 step 7.)
10. **Sides — Recommended: both sides, the short side as the written mirror (lower distribution newer), `Side = Both`.** Reason: Keller's B-profile reading is symmetric; the port is long only. Report sides separately (K-DR). Alternative: long only (Levy's example). (§5a.)
11. **File — Recommended: rebuild in place**, keeping `sandbox/_PS_17_DoubleDistributionWaist.Strategy.CS` and the class name. Reason: no derived class depends on it and the order-name prefix stays `PS17`. (Current code.)

**Frequency sanity check.** Recommended: accept the §1 synthetic estimate (about 1.9–2.7 fills per month on @ES at the recommended defaults) and verify it on the native 2024 smoke trace before any performance read; if setups appear on most sessions, revisit item 2 first.

## 15. Sources
Cat. PS-17, §2.1, §2.3; Keller B1 §2.2 (`/workspace/educator-notes/keller-b1-part2.md`); `specs/strategies/00-programme-overview.md` rev 1.73 §3–§8, §7.6a, §7.9; `specs/strategies/49-ps-13-volume-accumulation-breakout-first-touch.md` (Rev 1.3, Hl and event semantics); `specs/strategies/50-ps-14-rejection-ledge-revisit-fade.md`; `specs/strategies/48-dv-06-end-of-trend-day-cluster-pullback.md`; `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-17); the *Strategy-planning phase* Page queue row 54; code on `origin/main` @ `78c79f7`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_ProfileMath.Function.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_17_DoubleDistributionWaist.Strategy.CS`, `sandbox/_PS_13_RotationVolumeLevel.Strategy.CS`, `sandbox/_PS_14_RejectionLedgeRevisit.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `tests/SandboxCompile/Program.cs`; synthetic replay `/workspace/b17-diag/replay.py` (`ps17`).

## 16. Traceability
| Rule | Where specified |
|---|---|
| Developing profile, dense rows, `ProfileMath` shape | §3; §14 items 1–2 |
| Newer distribution | §4 step 3; §14 item 3 |
| Waist | §3; §14 item 4 |
| Touch, waist-lost, HL | §4 steps 5–6; §14 item 5 |
| Event semantics (first send, touch, crossing, position, blackout, roll, cut-off) | §4 "Event semantics" |
| Stop, target, structural and widened stop check | §4 step 6; §5; §14 item 6 |
| `NextDay` variant | §4 step 4; §14 item 7 |
| Frequency sanity check | §1; §10; §14 |
| `SandboxCompile` counts | §12 |
