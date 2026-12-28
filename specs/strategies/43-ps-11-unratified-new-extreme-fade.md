# PS-11 · Unratified new extreme (POC refuses to follow) → confirmed fade — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2 and M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `ExtensionAtrLong` / `ExtensionAtrShort` (1.5) are ATR5 multiples; none of them is a percentage. The 70% value area of the developing profile is the engine's `ProfileMath.ValueAreaExpansion` setting, not a strategy input.

**Rev 1.0 (draft), Monday 28 Dec 2026 (CT).** First Batch 14 spec for PS-11 (build-order row 43 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after A2-27), written for Coder's technical review and Ettienne's §14 decisions. The Batch 14 scope (A2-27, PS-11, AV-07, rows 42–44) follows Ettienne's standing instruction of 2026-12-28 to keep Coder continuously busy on merged strategy specs; its scope confirmation is pending. Checked against `origin/main` @ `010044b` (the locked Batch 13 specs and overview rev 1.62 are on `main`): `specs/trading-idea-catalogue.md` (PS-11; §2.1 δ / ATR units; §2.2 confirmed HL / LH), `specs/strategies/00-programme-overview.md` rev 1.62, `specs/strategies/27-ps-10-developing-poc-migration-join.md` (developing Own RTH profile, the closest relative), `specs/strategies/29-ps-03-confirmed-failed-break-rotation.md` and `specs/strategies/40-sp-07-failed-failure-balance-rebreak.md` (ATR5, pending-stop lifecycle, HL definition, same-bar fill-and-exit), `specs/strategies/39-ps-23-profile-shape-next-session-tilt.md` and `specs/strategies/41-a2-14-weekly-avwap-reclaim-swing.md` (structure, citation style, `SandboxCompile` checklist), `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-11 port review), and the live code (`_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_11_UnratifiedNewExtreme.Strategy.CS`, `sandbox/_AV_11_BreakAvwapPullback.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3–13 review lessons are built in (RTH bars tested by explicit ET close time through `IsRthValueBarEt`, never `IsRth()`; `rollResetOn(1)` checked on every closed Data1 bar before any early return; the intra-bar order roll check → day reset → `exitBar()` → pending-stop lifecycle with the same-bar fill-and-exit check → new-bar detection → setup; `exitDisarm()` on every cancel path and the day reset; exact boundary equality; explicit `FinalTargetUnit`; `BreakEven = Off`; `GxMinutesToNews = minutesToNews()`; `barMinutes(1)`; `XLong` / `XShort` pairs; explicit GX fields; the own-entry `entryOpen()` pattern; `IsRollWindow(day) || rollOn(1)`; the event calendar enabled in `Create()`; once-per-run `ensureFloor()` behind `m_floorResolved`; an explicit RTH / ≥ 09:45 ET resend gate for a pending stop, because `entryOpen()` turns true again at 18:00 ET; the `trigger-passed` check at the arm and on the first resend after a pause; closed bars only; the `SandboxCompile` invariants and live counts; invariant `HH:mm` log formatting). Rules the sources do not settle are marked **PROPOSED – owner to confirm** and listed in §14. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** A new session high without the developing POC following is a probe that has not attracted business. Late breakout buyers are long at prices nobody else values (Cat. PS-11 "Why it might work"; Keller B1, POC refusal = unratified move).
- **Source.** PS · Keller B1 (POC refusal = unratified move); R4. Author's operationalisation (Cat. PS-11).
- **Evidence.** **D** · untested · Lit: Book. The fade family is (−) by default (Telonics) (Cat. PS-11).
- **Rules (Cat. PS-11):** *Filter:* new session high ≥ 1.5 × ATR5 above the developing POC; the developing POC has not moved up during the last 60 min; after 11:00. *Entry:* a confirmed 5m LH plus a close below the developing VAH. *Stop:* session high + 1 tick (or floor). *Target:* developing POC.
- **Sweep (Cat. PS-11):** POC stall window ∈ {30, 60} min → 2. `StallWindow` is the registered sweep axis (§8.1).
- **Frequency (est.):** 2–4 per month (Cat. PS-11). **Fails when:** a trend day where the POC catches up later (Cat. PS-11).
- **Needs:** F-DEV; ✓ M-SWING (Cat. PS-11). **Readiness:** buildable now on the merged base (Cat. PS-11).
- **Test · Kill (Cat. PS-11):** K-RT on days with new highs. **Kill:** ≤ 0 R, or the same as the plain LH-after-new-high entry (§10, §14 item 10).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 5-minute (Cat. PS-11). ES first; NQ as replication.
- **Chart layout (PROPOSED – owner to confirm, §14 item 9).** Data1 = @ES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series for `ThreeCap` (ADV20) as **Data2**, so the research chart sets `AdvDataStream = 2` (the input default stays 0 = not set, Prog §7.8.1). The port requires Data2 but never reads it: it only checks `IsExist(2)` (`:197`, `logMissingData("Data2")`) and builds 5-minute bars from 1-minute Data1 with `((int)tod.TotalMinutes) % 5` and the ring `lbBar(i)` (`:176`, `:199`, `:202–203`). The rebuild builds the RTH 5-minute bars and the 24-hour 5-minute bars (ATR5) from closed Data1 bars, drops the Data2 guard and `requireRing(1, 2000, "PS-11 lookback")` (`:183`), and puts the daily series on Data2. Alternative: Data2 = 5-minute read with `HtfClosedBar(2, …)` (`_CustomSignal.Strategy.CS:4037`; closed-bar rule `htfBarZeroClosed` / `HtfClosedIndex`, `:4024–4033`) and the daily series on Data3 (`AdvDataStream = 3`), as PS-10.
- **Signal stream.** Developing Own RTH profile on Data1; 5-minute new-extreme, LH / HL and close tests on bars built from closed Data1 bars. GX `ExitMarket.BarMinutes` is the **Data1 minutes**, `barMinutes(1)` (the port hard-codes `mkt.BarMinutes = 1`, `:238`).
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (`sessionClock`, `_VolumeProfileFuturesBase.Strategy.CS:377`).
- **RTH bars (Batch 6 B1 lesson).** `IsRth()` (`_VolumeProfileFuturesBase.Strategy.CS:256`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (`IsRthValueBarEt`, `_VolumeProfileFuturesBase.Strategy.CS:423` → `_CmeSessionClock.Function.CS:373`). The port gates on `IsRth()` (`:191`, `:193`). A built 5-minute bar counts only when its ET start is at or after 09:30 and its ET close is at or before the RTH value end; a bar cut short by an early close is not counted.
- **Data.** 1m · W-M; developing profile approximate on 1m, parity-checked in W-T (Cat. PS-11).

## Current code on `main` (checked on `origin/main` @ `010044b`)
`sandbox/_PS_11_UnratifiedNewExtreme.Strategy.CS` (class `_PS_11_UnratifiedNewExtreme`, base `_VolumeProfileFuturesBase`, 286 lines) is a sandbox port with later shared fixes (the #159 sizer, the flat-by cut-off, `NoEntryMinutesBeforeFlat`). It uses GX for exits (`GxOrderPrefix = "PS11"; createGxOrders();`, `:174`; `exitBar()`, `:188`; `arm()`, `:223–240`) but enters through the old gate path: `Gate` / `ExitMode` inputs (`:160–161`), `entryGateNeeds` (`:181`), `hostGate` (`:255–259`), `entryCutoff()` (`:247–254`), `honorExit()` (`:263`) and the resting book `sandboxBook()` / `m_resting` (`:169`, `:192`, `:208`, `:267–284`). Educator review status: **major gaps** (`batch-02.md`): short only; the new-high extension uses a 1-minute ATR-5 (`averageTrueRange(Bars, 5)`, `:200`) instead of the 5-minute ATR; the POC stall snapshots `m_poc60` when `tod % 60 == 0` (`:198`) and compares on the same bar (`:201`), so the hour bar always looks stalled and the test is "not moved since the last HH:00 stamp", not "has not moved for 60 minutes". PS-11 is in `SizerBatch2` (`tests/SandboxCompile/Program.cs:494`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Developing profile | `RthProfile()`, Own RTH (as PS-10) (§14 item 1) | `RangeProfileAfter(1, m_open, Bars.Time[0])` from the first `IsRth()` bar (`:191`, `:195`) |
| ATR5 | PS-03's 24-hour 5-minute ATR(14) built from Data1 (§14 item 2) | `averageTrueRange(Bars, 5)` on 1-minute bars (`:200`) |
| New extreme | A complete RTH 5-minute bar with a high strictly above every earlier complete RTH 5-minute high of the session, ET close strictly after 11:00, extension ≥ 1.5 × ATR5 above the developing POC (§14 items 2, 4) | `Session.rthHigh >= dev.poc + 1.5 * atr` on any 5-minute mark after `m_rthStart + 90` (`:199–201`) |
| POC stall | Every 5-minute POC sample in (t − W, t] at or below the sample at t − W, W = `StallWindow` (60) (§14 item 3) | `|dev.poc − m_poc60| <= tick` vs the last HH:00 snapshot (`:198`, `:201`) |
| LH | First later complete RTH 5-minute bar with a high strictly below the previous bar's high and a close strictly below the developing VAH (§14 item 5) | 5-bar high < previous 5-bar high and `Close[0] < dev.vah` (`:202–204`) |
| Entry | Sell-stop `PS11SE` 1 tick below the LH bar low; pending-stop lifecycle with the same-bar fill-and-exit check after `exitBar()` (§14 item 6) | sell-stop 1 tick below the last 1-minute low (`:205`), resting book |
| Stop | Session high + 1 tick, widened once to the stored cost floor (§14 item 7) | `widen(false, entry, Session.rthHigh + tickSize())` with `optionalCostFloor(1)` per call (`:206`, `:211–218`) |
| Target | Developing POC at the arm, frozen; GX SingleTarget in points (§14 item 8) | `dev.poc` (`:207–208`) |
| Long side | Mirror: unratified new session low → long, nested `ESide` default `Both` (§14 item 10) | short only |
| Exit | Flat-by 15:55 ET (`FlatByHHMM = -1`) | `flatByExchangeHhmm(m_flatOverride)` (`:233`) |
| Rolls | No entry on a roll-window day; day state cleared on `rollResetOn(1)` | no roll check |
| News | Tier-1 `EventBlackout`; `NewsExitMinutes` | calendar not enabled |
| Entry cut-off | `entryOpen()` with `NoEntryMinutesBeforeFlat` (25) | `hostGate` / `entryCutoff()` |
| PortfolioFamily | `"PS"` | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present (`:156`) |

### Rebuild in place (§14 item 11)
- Keep the file and class name `sandbox/_PS_11_UnratifiedNewExtreme.Strategy.CS` / `_PS_11_UnratifiedNewExtreme` and rebuild it in place. No derived class depends on it.
- Drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting`, `sized()`, `widen()` (replaced by the once-per-run floor), `lbBar` / `requireRing`, `RangeProfiles.enabled = true` and the `m_poc60` snapshot; send the entry stop through `(entryOpen() ? m_se : null)?.Send(` and size with the direct 4-argument `proposeSize`. Keep the entry as a stop order `PS11SE`, `Contracts.UserSpecified` (`:174`), and add the long buy-stop `PS11LE`, `Contracts.UserSpecified`.

## 3. Engines
- **F-DEV (developing RTH profile), as PS-10 (spec 27 §3).** `VpExtra RthProfile()` (`_VolumeProfileFuturesBase.Strategy.CS:527–530`) returns the developing Own RTH profile, `DevelopingExtra(DevProfileDataStream)`, when `OwnProfileWindow == EOwnProfileWindow.Rth` and `DevelopingSource == EDevelopingSource.Own`, else `null`. It carries `poc`, `vah`, `val` (`VpExtra`, `_VolumeProfileBase.Strategy.CS:129–148`), `isDeveloping = true` and `approximate` when built from 1-minute bars. The Own RTH window includes only `IsRthValueBarEt` bars (`includeBarInProfile`, `_VolumeProfileFuturesBase.Strategy.CS:519–523`). `Create()` sets `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` and `StartCalc` re-applies both **before** `base.StartCalc()` (as PS-10). Use only a profile with `poc > 0` and `vah > val`; otherwise skip `no-profile` (once per day).
- **POC samples.** On each complete RTH 5-minute bar, store `(closeTimeEt, dev.poc)` read from `RthProfile()` on the Data1 bar that completes it; cleared at the day reset. The stall test reads these samples only (§4 step 3).
- **ATR5 (closed bars), as PS-03 / SP-07.** The simple mean of the last 14 closed **24-hour** 5-minute true ranges built from closed Data1 bars (ET clock buckets, overnight and Globex bars included), where a true range whose bar and the previous 5-minute bar are not exactly 5 minutes apart uses high − low of that bar (spec 26 I14) (spec 29 §3; spec 40 §3); `NaN` in warm-up → `warmup`. The port's 1-minute `averageTrueRange(Bars, 5)` (`:200`) is withdrawn (educator "1-minute ATR units").
- **5-minute bars.** RTH 5-minute bars built from closed Data1 bars by ET clock buckets, completed when the Data1 bar that ends the bucket closes; the session high / low of the strategy is the max / min of complete RTH 5-minute highs / lows (`m_hi5` / `m_lo5`). `Session.rthHigh` / `Session.rthLow` (`_VolumeProfileFuturesBase.Strategy.CS:392`, updated on RTH value bars at `:459–463`) equal those values on a 5-minute boundary and are used for the stop.
- **F-SESS.** `sessionClock`, `tradingDayKey` (`_VolumeProfileFuturesBase.Strategy.CS:374`), `GlobexDate` (`:273`), `IsRollWindow` (`_CustomSignal.Strategy.CS:3502`), `rollOn(1)` (`:4557`), `rollResetOn(1)` (`:4500`), `ResetBars` (`:4518`). PS-11 reads no prior or composite profile, so `profileCrossesRoll` is not needed; a roll inside the session clears the day (§7).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`. `Create()` enables the calendar exactly as `sandbox/_PS_24_OvernightBreak.Strategy.CS:650`. `newsWindow()` as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069`; `minutesToNews()` (`sandbox/_PS_19_PoorHighRun.Strategy.CS:783`), `ensureFloor()` (`:767`) and `barMinutes(int ds)` (`:798`) are strategy-private helpers copied into the file.
- **M-DAILY.** Not used; `NeedsDaily` stays `false`. `ThreeCap` reads ADV20 from the Data2 daily series through `AdvDataStream` (`_CustomSignal.Strategy.CS:6442–6452`).
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded `_GenericExit`, not changed. **IOG:** keep `[IOGMode(IOGMode.Disabled)]`. PRICEACTION, `RangeProfiles`, `_TodNormaliser` and composites are not used. No shared engine is changed.

## 4. Entry rules (short shown: unratified new session high; the long side is written out in §5a)
All checks run on a closed Data1 bar (`Bars.Status == EBarState.Close`).

**Intra-bar order (on each closed Data1 bar; matching `sandbox/_PS_19_PoorHighRun.Strategy.CS:503–517` and the AV-11 / PS-03 same-bar pattern).** (00) **Roll reset:** check `rollResetOn(1)` on **every** closed Data1 bar, before any early return; on a hit, cancel any pending stop (with `exitDisarm()` when `GxArmed` while flat) and clear the day's setup (`roll-window`). (0) Day reset (step 1), **before** `exitBar()`. (1) Set `GxMinutesToNews = minutesToNews()`; run `exitBar()`. (2) Pending-stop lifecycle (§5), **after** `exitBar()`, including the same-bar fill-and-exit check (while flat, `m_armed && !GxArmed`), because GX drops the arm inside `exitBar()` (`gxNoteEmbeddedFillStop`, `_CustomSignal.Strategy.CS:8108–8116`). (3) New completed RTH 5-minute bar and 24-hour 5-minute bar built from Data1 (once per Data1 bar); the POC sample. (4) New extreme, LH and arm.

1. **Day reset.** On the first Data1 bar of a new trading day (`tradingDayKey`), cancel any pending stop left from the previous day (`exitDisarm()` when `GxArmed` while flat), clear the attempt flag, the built-bar state, `m_hi5` / `m_lo5`, the POC samples and the setup. `StartCalc` clears all state.
2. **New extreme (§14 items 2, 4).** On a new complete RTH 5-minute bar with high `h`, ET close `t` strictly after 11:00 (`ExtremeStartHHMM` 1100; the first qualifying bar is the 11:05 bar) and `h > m_hi5` (strictly above every earlier complete RTH 5-minute high of the session; `m_hi5` is updated after the test): read `dev = RthProfile()` (usable, §3; else `no-profile`) and `atr = ATR5` (`NaN` → `warmup`). **Extension:** `h − dev.poc >= ExtensionAtrShort × atr` (1.5; Cat. PS-11 "≥ 1.5 × ATR5 above the developing POC"); otherwise `not-extended` (Verbose). **Stall:** step 3. When both pass, the bar is the day's **setup** (short): store `hiRef = h` and the setup time; a later qualifying new high replaces it; a later new high that fails either test clears it (the probe has been ratified or is not extended). Exact equality: `h == m_hi5` is not a new high; an extension equal to the threshold passes.
3. **POC stall (§14 item 3).** W = `StallWindow` (`Sixty` → 60 minutes, `Thirty` → 30). `p0` = the POC sample of the complete RTH 5-minute bar whose ET close is exactly `t − W` (or the latest sample at or before `t − W` when that bar is missing; none → `warmup`). The developing POC **has not moved up** when every sample with ET close in `(t − W, t]` — including the new-extreme bar's own sample — is `<= p0` (Cat. PS-11 "the developing POC has not moved up during the last 60 min"). Otherwise `poc-following` (Verbose). A POC that rose and fell back inside the window fails (the window is tested sample by sample, not end-to-end); a POC that fell passes.
4. **LH (§14 item 5).** After the setup bar, on each later complete RTH 5-minute bar of the same session while the setup is live and no stop is armed: the **LH bar** is the first bar whose high is strictly below the previous complete RTH 5-minute bar's high **and** whose close is strictly below the developing VAH read from `RthProfile()` on that bar (Cat. PS-11 "a confirmed 5m LH plus a close below the developing VAH"; the bar-level HL / LH definition of A2-11 / SP-07, spec 35 §4 step 4, spec 40 §4 step 5). A bar with a lower high but a close at or above the VAH is not the LH; the search continues.
5. **Arm.** Trigger = LH bar low − 1 tick. If `Bars.Close[0] <= trigger`, skip `trigger-passed` (consumes the attempt). Structural stop = `hiRef + 1 tick`; target = `dev.poc` on the LH bar (§5). Check every gate of step 6, the sizer (q ≥ 1), `stop-beyond-entry` and `no-target`; then `exitPlan` and the first `Send` of sell-stop `PS11SE` (`m_se`) through `(entryOpen() ? m_se : null)?.Send(trigger, m_q)` in the same `CalcBar`.
6. **Gates.** No arm or send on a roll-window day (`IsRollWindow(day) || rollOn(1)`), during `EventBlackout`, inside the `NewsExitMinutes` window (`newsWindow()`), before 09:45 ET (Prog §7.6a; always met after 11:00), after the entry cut-off (`entryOpen()` false), while a position is open (`position-open`), when the day's attempt is used (`attempt-used`), or when `Side` blocks the side (`side-off`).
7. **Attempts.** One attempt per trading day, both sides together (port `m_done`, `:207`). Consumed when the stop is first armed, or by a `size-0` / `stop-beyond-entry` / `no-target` / `trigger-passed` / `side-off` skip at the arm. An `event-blackout`, `news` or `entry-cutoff` block at the arm does **not** consume the attempt; the LH stays found and the arm is retried on the next closed Data1 bar while the setup and LH are still valid. A cancelled or expired stop does not give the attempt back; a stop that fills and is closed on the same bar also uses it.
8. **Side.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`). `StallWindow` (nested `EStallWindow { Thirty, Sixty }`, default `Sixty`). `ControlArm` (nested `EControlArm { Off, PlainLh }`, default `Off`): `PlainLh` skips the extension and stall tests (step 2 then only needs a new extreme after 11:00), which is the catalogue's kill control (§10, §14 item 10).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Pending-stop lifecycle** | Direct lifecycle, no `sandboxBook()`, run **after** `exitBar()` (intra-bar step (2)). On each closed Data1 bar while the stop is armed (`m_armed`): (a) fill check — position open → filled; **same-bar fill and exit:** while flat, `m_armed && !GxArmed` means the resting stop filled and GX closed the trade on the same bar (GX drops the arm, `gxNoteEmbeddedFillStop`, `_CustomSignal.Strategy.CS:8108–8116`): the attempt stays used, clear the pending stop, the setup and the armed state, and never resend or re-arm (the AV-11 pattern, `sandbox/_AV_11_BreakAvwapPullback.Strategy.CS:850–851`); (b) cancel if a completed RTH 5-minute bar makes a high strictly above the LH bar's high (`lh-broken`), if any closed Data1 bar trades strictly above `hiRef` (`new-extreme`, the structural stop is gone), on a roll-window day or `rollResetOn(1)` (`roll-window`), or at the entry cut-off (`entry-expired`); (c) while `EventBlackout` or `newsWindow()` holds, do not resend (paused), and on the first resend after the pause cancel `trigger-passed` if `Bars.Close[0] <= trigger`; (d) otherwise, only on an RTH bar at or after 09:45 ET, resend through `(entryOpen() ? m_se : null)?.Send(trigger, m_q)`; `exitPlan` again only when `q != m_restQty`. **Cancel paths:** every cancel — `lh-broken`, `new-extreme`, `roll-window`, `entry-expired`, `trigger-passed` on the first resend after a pause, `size-0` while pending, and the day reset — clears the pending stop, `m_armed` and `m_restQty`, and calls `exitDisarm()` (`_CustomSignal.Strategy.CS:8119`) when `GxArmed` while flat (as AV-11 `cancelPending`, `sandbox/_AV_11_BreakAvwapPullback.Strategy.CS:1077–1081`). The trigger, stop and target are frozen at the arm; q is recomputed on each send (`size-0` while pending cancels, attempt used). The pending stop stays inside the session and is never carried overnight. | AV-11 / SP-07 §5 |
| **Initial stop** | `hiRef + 1 tick` (the session high of the setup), widened to `m_floorTicks` ticks above the trigger when closer. `PS11SS`. If the stop is not at least 1 tick above the trigger, skip `stop-beyond-entry`. | Cat. PS-11 "session high + 1 tick (or floor)" |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` (`_CustomSignal.Strategy.CS:7654`), resolved **once per run** by `ensureFloor()` into `m_floorTicks` behind `m_floorResolved`, with `m_floorResolved = false` in `StartCalc` / `resetRun` (as `sandbox/_PS_19_PoorHighRun.Strategy.CS:478–480`); never `optionalCostFloor(1)` per call as the port's `widen()` (`:213`). A symbol with no row in `InstrumentConfig.costs` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | The developing POC read on the LH bar, frozen at the arm. `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = trigger − target`. Skip `no-target` when the target is not at least 1 tick below the trigger. No minimum R (Cat. PS-11 sets none; R is logged). | Cat. PS-11 "target developing POC" |
| **Session flatten** | `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (15:55 ET, early-close aware). | Prog §7.6 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`. | Cat. PS-11 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1`, `GxConfig.MaxHoldDays = 0`, `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1`, `GxConfig.NewsExitMinutes = NewsExitMinutes`, all set explicitly. `GxOrderPrefix = "PS11"`. Before every `exitBar()`, `GxMinutesToNews = minutesToNews()`. | Prog §7.1 |
| **Orders** | Entry: sell-stop `PS11SE` (`m_se`) / buy-stop `PS11LE` (`m_le`), `OrderCreator.Stop`, `Contracts.UserSpecified`, quantity in `Send`. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7557`): `PS11SS` / `PS11LS`, `PS11ST` / `PS11LT`, `PS11SX` / `PS11LX`, `PS11SF` / `PS11LF`. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Long side, rule by rule (unratified new session low; mirror)
| Item | Long rule |
|---|---|
| New extreme | A complete RTH 5-minute bar with low `l < m_lo5`, ET close strictly after 11:00, `dev.poc − l >= ExtensionAtrLong × ATR5`; `loRef = l`. |
| Stall | Every POC sample in `(t − W, t]` is `>= p0` (the POC has not moved down). |
| HL | First later complete RTH 5-minute bar whose low is strictly above the previous bar's low and whose close is strictly above the developing VAL. |
| Entry | Buy-stop `PS11LE` 1 tick above the HL bar high; `trigger-passed` if `Bars.Close[0] >= trigger`. |
| Cancel | `hl-broken` (a 5-minute low strictly below the HL bar's low); `new-extreme` (a trade strictly below `loRef`). |
| Stop | `loRef − 1 tick`, cost-floored. `PS11LS`. |
| Target | Developing POC on the HL bar, frozen. `PS11LT`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (`_PortSize.FixedContractsDefault`, mechanics only), `AdvDataStream` (0 = not set; the research chart sets `AdvDataStream = 2`, §2). `sizerNeeds(SizerInputs.Of(...))` is the first statement in `StartCalc` (port `:180`). Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5). The stop always exists, so `_PortSize.Propose`'s missing-stop rejection (`_PortMM.Function.CS:818`) does not arise.
- **Size** q = `proposeSize(side, trigger, structuralStop, widenedStop)` (`_CustomSignal.Strategy.CS:6516`) at the arm and on each pending bar, replacing the port's 3-argument `sized()` helper (`:222`).
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule (§9).
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }`. PS-11 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** New extremes, LH / HL and arms on complete RTH 5-minute bars with ET close strictly after 11:00; entries until the entry cut-off; the pending stop is resent only on RTH bars at or after 09:45 ET and never overnight.
- **Entry cut-off.** `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` (`gxPastFlatCutoff`, `_CustomSignal.Strategy.CS:7939`), every entry sent through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks the arm and pauses a pending stop; `NewsExitMinutes` (default 0 = off) through `newsWindow()` and `GxConfig.NewsExitMinutes`.
- **Holidays.** Early closes move the RTH value end, the flat-by and the entry cut-off; a 5-minute bar cut short by an early close is not counted. A no-RTH date has no setup.
- **Rolls.** `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement (`Off` on a non-futures symbol, port `:174`, `:182`); no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`); `rollResetOn(1)` on any closed Data1 bar clears the day's setup and cancels a pending stop (`roll-window`). PS-11 uses only the same session's developing profile, so no prior-profile roll check applies.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `StallWindow` | enum `EStallWindow { Thirty, Sixty }` | Sixty | minutes | Thirty, Sixty; sweep both | Sweep axis (Cat. PS-11) | Window over which the developing POC must not follow |
| `ControlArm` | enum `EControlArm { Off, PlainLh }` | Off | — | Off, PlainLh | Research control | `PlainLh` drops the extension and stall filters (kill control) |
| `ExtensionAtrLong` / `ExtensionAtrShort` | double | 1.5 | × ATR5 | > 0 | Fixed (Cat. PS-11) | Minimum distance of the new extreme from the developing POC |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

The 11:00 ET start (`ExtremeStartHHMM`) and the ATR5 length (14) are constants in the file (Cat. PS-11), not inputs.

```csharp
public enum ESide { Both, LongOnly, ShortOnly }                          // default Both
public enum EStallWindow { Thirty, Sixty }                               // default Sixty
public enum EControlArm { Off, PlainLh }                                 // default Off
```

`Gate` and `ExitMode` are dropped.

**Input validation.** `StartCalc` checks `ExtensionAtrLong` / `ExtensionAtrShort > 0`, `0 <= NewsExitMinutes <= 120` and `NoEntryMinutesBeforeFlat >= 0`; any value outside its range logs an `Error` naming the input and throws `ArgumentException`, so the study stops. Enum inputs are typed; no `Enum.Parse` or reflection.

### 8.2 Long / Short input pairs
Every numeric input that shapes a level, stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12). `Side`, `StallWindow`, `ControlArm` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix `PS-11`. Per-line `File.AppendAllText` through the base trace.
- `PS-11 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `StallWindow`, `ControlArm`, `Side`, `family(PS)`.
- `PS-11 EXTREME side() time() extreme() poc() atr5() ext() p0() maxPoc()` on a qualifying new extreme (Info); `PS-11 LH time() high() close() vah() trigger()` / `PS-11 HL …` (Journal, on change); `PS-11 ARM side() trigger() stop() target() R() q()`.
- **Skip reasons** through `logSkip(reason, detail)` (`_CustomSignal.Strategy.CS:6140`; Info, rate-limited per reason per trading day), each with the reason, risk$ (when a stop exists) and the binding cap or rule:

| Reason | When | Attempt |
|---|---|---|
| `warmup` | ATR5 `NaN` or no POC sample at or before `t − W` | — |
| `no-profile` | `RthProfile()` null or not usable | — |
| `not-extended` | extension < `ExtensionAtr` × ATR5 (Verbose) | — |
| `poc-following` | a POC sample in the window moved toward the extreme (Verbose) | — |
| `trigger-passed` | `Bars.Close[0]` already through the trigger at the arm or on the first resend after a pause | used |
| `stop-beyond-entry` | widened stop not ≥ 1 tick beyond the trigger | used |
| `no-target` | developing POC not ≥ 1 tick beyond the trigger | used |
| `size-0` | sizer q < 1 at the arm or while pending | used |
| `side-off` | `Side` blocks the side | used |
| `lh-broken` / `hl-broken` | pending stop cancelled by a 5-minute high above the LH (low below the HL) | used |
| `new-extreme` | pending stop cancelled by a trade beyond `hiRef` / `loRef` | used |
| `entry-expired` | pending stop cancelled at the entry cut-off | used |
| `roll-window` | roll-window day or `rollResetOn(1)` | kept (no arm) / used (pending) |
| `event-blackout` / `news` | tier-1 blackout / `NewsExitMinutes` window at the arm | kept |
| `entry-cutoff` | `entryOpen()` false at the arm | kept |
| `position-open` | a position is open | kept |
| `attempt-used` | the day's attempt is used | — |

- `PS-11 EXIT reason() px() R() mfe() mae()`.
- **Time formatting.** `time()` prints ET `HH:mm` with `TimeSpan.ToString(@"hh\:mm", CultureInfo.InvariantCulture)`.
- Journal-level lines written from `CalcBar` are guarded once per day or on change (`tests/SandboxCompile/Program.cs:408`). Keep `DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);` before `base.StartCalc()` (port `:183`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-11).** K-RT on days with new highs / lows. **Kill:** ≤ 0 R, or the same as the plain LH-after-new-high entry: run `ControlArm = PlainLh` on the same chart and compare (§14 item 10). Report shorts and longs separately (K-DR). The catalogue's "Fails when" (trend day where the POC catches up later) is reported as the share of stopped trades on days whose final POC is above `hiRef`.
- **Off-MC tests** (new `tests/Ps11Tests`, PS-10 / SP-07 layout): pure `internal static class _Ps11Rules` outside `#if !PS11_OFFMC`; `gen.sh` copies the sandbox file into `Generated/`. Cases: new extreme only after 11:00 (11:00 bar excluded, 11:05 included); `h == m_hi5` is not new; extension equal to 1.5 × ATR5 passes; ATR5 from 24-hour 5-minute bars with the I14 gap rule; stall passes when every sample ≤ p0, fails when one sample rises then falls back, passes when the POC falls; 30- vs 60-minute windows; missing `t − W` bar uses the latest earlier sample; LH needs a lower high **and** a close below the developing VAH; close equal to VAH is not below; later qualifying new high replaces the setup, failing new high clears it; sell-stop 1 tick below the LH low; `trigger-passed` at the arm and after a blackout pause; stop `hiRef` + 1 tick and floor widening from the stored `m_floorTicks`; target = POC at the arm, `no-target` when not 1 tick below; `lh-broken` and `new-extreme` cancel; pending stop cancelled at the cut-off and not resent at 18:00; same-bar fill and exit while flat (`m_armed && !GxArmed`) never resends; every cancel path disarms GX while flat; `rollResetOn(1)` before any early return cancels a pending stop; blackout / news / cut-off at the arm keep the attempt; `ControlArm = PlainLh` skips extension and stall; invalid inputs → Error + throw; long mirror.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + daily (Data2, `AdvDataStream = 2`), Offline, data through 2024-12-31 only, $100,000, `AllocationPct = 0.50`, `TraceLevel = Journal`; re-insert the signal after the compile.

## 11. Acceptance criteria
Prog §6 plus the catalogue §2.3 controls. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_11_UnratifiedNewExtreme.Strategy.CS` in place (§14 item 11); keep `[IOGMode(IOGMode.Disabled)]` and the GX exits; drop `Gate`, `ExitMode`, `entryGateNeeds`, `hostGate`, `entryCutoff()`, `honorExit()`, `sandboxBook()`, `m_resting`, `sized()`, `widen()`, `lbBar` / `requireRing`, `RangeProfiles.enabled` and `m_poc60`; add `PS11LE`. **Never add the file to `PLStudies.csproj`.**
- [ ] `DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;` in `Create()` and in `StartCalc` before `base.StartCalc()`; `RthProfile()`; Data1-built RTH 5-minute bars and 24-hour 5-minute bars (ATR5); RTH tested by ET close time through `IsRthValueBarEt`, never `IsRth()`; drop the unused Data2 guard; header §8: "Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."; `NeedsDaily` not set.
- [ ] New extreme, extension, sample-by-sample POC stall, LH with the developing-VAH close, sell-stop entry, pending-stop lifecycle **after** `exitBar()` with the same-bar fill-and-exit check, `exitDisarm()` on every cancel path and the day reset, stop, frozen POC target, long mirror (§3–§5a).
- [ ] Once-per-run `ensureFloor()` with `m_floorResolved = false` in `StartCalc` / `resetRun`; event calendar in `Create()`; `newsWindow()`; `GxMinutesToNews = minutesToNews()` before `exitBar()`; `rollResetOn(1)` on every closed Data1 bar before any early return; explicit RTH / ≥ 09:45 ET resend gate.
- [ ] `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (replacing `flatByExchangeHhmm(m_flatOverride)`), `TargetMode = ETargetMode.SingleTarget`, `FinalTargetUnit = ETriggerUnit.Points`, `BreakEven = EBreakEven.Off`, `TrailMode = ETrailMode.None`, `mkt.BarMinutes = barMinutes(1)`.
- [ ] Nested `ESide`, `EStallWindow`, `EControlArm`; Long/Short pairs; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`; `RollDetection = ERollDetection.Table; RollTableFromProfile = true;` as one statement, the non-futures `Off` line and the header `// Engine settings enabled: … RollDetection = Table (the CME roll-date table` line kept (`:1239` `table >= 213` is at its exact floor).
- [ ] Keep the sizer-batch requirements: `sizerNeeds(...)` first in `StartCalc`; six sizer `[Input]`s; the 4-argument `proposeSize` on the entry path; `Contracts.UserSpecified`; `optionalCostFloor(1)`. `NoEntryMinutesBeforeFlat` (constructor default 25, header §17) and exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }`; every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`.
- [ ] `SandboxCompile` counts on `main` @ `010044b` (counting run, 6596 checks passed): `:203` gate hosts 66 (`>= 66`), `:233` wired 73 (`>= 73`), `:256` `books` 27 (`>= 27`), `:387` `cutHosts` / `cutOwn` 60 / 54 (`>= 60` / `>= 45`), `:451` `sandboxBook` windows 68 (`>= 68`), `:988–989` `flatBy` / `gx` == 138, `:992` `mf` 10, `:1064` `holds == 35 && byHeader == 11`, `:1239` `table` 213, `:1324` `gateHosts` 73, `cutHosts` 60, `d2Hosts` 102 (`>= 100`). Recompute at PR time (the Batch 12–13 rebuild PRs #293–#298 and the A2-27 rebuild move several of these). **PS-11 effect:** the port carries `Gate` / `hostGate` / `entryCutoff()`, `sandboxBook()` with `m_resting.On = true` (`:208`) and `logMissingData("Data2")` (`:197`). Moving to the own-entry `entryOpen()` pattern lowers `:203`, `:233`, `:387` `cutHosts`, `:1324` `gateHosts` and `cutHosts` by 1 each and raises `cutOwn` by 1. Dropping `sandboxBook()` lowers `:256` and `:451` by 1 each. Dropping the unused Data2 guard (§14 item 9) lowers `d2Hosts` by 1. The port already selects `ESessionExit.FlatBy` with `exitBar()`, so `flatBy` / `gx` stay 138; `mf`, `holds` and `sideWired` / `sideHosts` (the port has no `Side`) unchanged. **Exactly at their floors on `010044b`:** `:203` (66), `:233` (73), `:256` (27), `:451` (68), `:1239` `table` (213), `:1324` `gateHosts` (73) and `cutHosts` (60). The PR that takes a count below its floor lowers it, naming PS-11.
- [ ] Add a dedicated PS-11 block to `tests/SandboxCompile/Program.cs` (`PortfolioFamily`, no-cost-row Warning once, order names, no `hostGate`, no `sandboxBook`, no `RangeProfileAfter`, no `NeedsDaily`, same-bar fill-and-exit check after `exitBar()`, `exitDisarm()` in the cancel helper, pending stop cancelled at the cut-off, event calendar enabled, RTH test not `IsRth()`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: a new RTH session high on a 5-minute bar after 11:00 ET at least 1.5 × ATR5 above the developing POC, with the developing POC not higher at any 5-minute sample of the last 60 minutes than it was 60 minutes ago. Entry: the first later 5-minute lower high that closes below the developing VAH; sell-stop 1 tick below its low. Stop: session high + 1 tick, ≥ floor. Target: developing POC at the arm. Flat 15:55 ET. Long mirror at a new session low.

## 14. Open decisions (owner to confirm)

**11 open questions.** Each item has a recommended default; none is locked yet.
1. **Developing profile — PROPOSED – owner to confirm: the developing Own RTH profile `RthProfile()` (`DevelopingSource = Own`, `OwnProfileWindow = Rth`), as PS-10.** Alternative: keep the port's `RangeProfileAfter(1, rthStart, now)`. (§3.)
2. **ATR and extension — PROPOSED – owner to confirm: ATR5 = PS-03's 24-hour 5-minute ATR(14) built from Data1 with the I14 gap rule; extension = new extreme − developing POC ≥ 1.5 × ATR5, measured on the new-extreme bar.** Alternative: RTH-only 5-minute ATR. (§3, §4 step 2.)
3. **POC stall — PROPOSED – owner to confirm: sample the developing POC on every complete RTH 5-minute bar; the POC "has not moved up" when every sample in (t − W, t] is at or below the sample at t − W, with W = `StallWindow` = 60 minutes (sweep 30).** Alternative: compare only the end points (POC at t ≤ POC at t − W). (§4 step 3.)
4. **New-extreme timing — PROPOSED – owner to confirm: the new-extreme bar must close strictly after 11:00 ET; the latest qualifying new extreme replaces the setup, and a new extreme that fails the filters clears it.** Alternative: the filter only at the LH bar, with the extreme made any time after 09:30. (§4 step 2.)
5. **LH — PROPOSED – owner to confirm: the first later complete RTH 5-minute bar with a high strictly below the previous 5-minute high and a close strictly below the developing VAH (A2-11 / SP-07 bar-level definition).** Alternative: a PRICEACTION layer-0 confirmed 5-minute pivot LH on a 5-minute Data2 (as PS-10). (§4 step 4.)
6. **Entry — PROPOSED – owner to confirm: sell-stop 1 tick below the LH bar low, valid until the session's entry cut-off, never carried overnight; cancelled by `lh-broken` or `new-extreme`; `trigger-passed` at the arm and on the first resend after a pause.** Alternative: market on the LH bar's close. (§4 step 5, §5.)
7. **Stop — PROPOSED – owner to confirm: session high of the setup + 1 tick, widened once to the cost floor.** (§5.)
8. **Target — PROPOSED – owner to confirm: the developing POC read at the arm and frozen (GX SingleTarget in points); no minimum R; `no-target` only when the POC is not 1 tick beyond the trigger.** Alternative: a live target that follows the developing POC. (§5.)
9. **Data layout — PROPOSED – owner to confirm: build the 5-minute bars from Data1, drop the unused Data2 guard, daily series on Data2, `AdvDataStream = 2`.** Alternative: Data2 = 5-minute through `HtfClosedBar` and the daily series on Data3. (§2.)
10. **Long side and kill control — PROPOSED – owner to confirm: mechanical long mirror at an unratified new session low, `Side` default `Both` (the port is short only); the plain LH-after-new-extreme control runs natively through `ControlArm = PlainLh`.** Alternative: short only, and the control offline. (§5a, §10.)
11. **File — PROPOSED – owner to confirm: rebuild in place**, keeping `sandbox/_PS_11_UnratifiedNewExtreme.Strategy.CS` and the class name. (Current code.)

## 15. Sources
Cat. PS-11, §2.1, §2.2, §2.3; `specs/strategies/00-programme-overview.md` rev 1.63 §3–§8, §7.6a, §7.9; `specs/strategies/27-ps-10-developing-poc-migration-join.md`; `specs/strategies/29-ps-03-confirmed-failed-break-rotation.md`; `specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md`; `specs/strategies/40-sp-07-failed-failure-balance-rebreak.md`; `/workspace/educator-notes/sandbox-studies/batch-02.md` (PS-11); the *Strategy-planning phase* Page queue row 43; code on `origin/main` @ `010044b`: `_VolumeProfileBase.Strategy.CS`, `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `_PortMM.Function.CS`, `_CmeSessionClock.Function.CS`, `sandbox/_PS_11_UnratifiedNewExtreme.Strategy.CS`, `sandbox/_AV_11_BreakAvwapPullback.Strategy.CS`, `sandbox/_PS_19_PoorHighRun.Strategy.CS`, `sandbox/_PS_24_OvernightBreak.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Developing Own RTH profile | §3; §14 item 1 |
| New high ≥ 1.5 × ATR5 above developing POC, after 11:00 | §4 step 2; §14 items 2, 4 |
| POC not moved up during the last 60 min | §4 step 3; §14 item 3 |
| Confirmed 5m LH + close below developing VAH | §4 step 4; §14 item 5 |
| Sell-stop below the LH; pending-stop lifecycle | §4 step 5; §5; §14 item 6 |
| Stop session high + 1 tick; target developing POC | §5; §14 items 7–8 |
| Kill control (plain LH after new high) | §10; §14 item 10 |
| `SandboxCompile` counts | §12 |
