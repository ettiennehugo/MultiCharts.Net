# AV-01 · Swing-high AVWAP reclaim (swing sleeve) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Percent input defaults in §8 are fractions, as in PS-02 §8.

**Rev 1.9 (draft), Saturday 26 Dec 2026 (CT)** — records that **PR #241** (`6a59407`, merged into `main` as `4c82534` on 2026-12-26) completed the full-spec rebuild of `sandbox/_AV_01_SwingHighAVWAP.Strategy.CS` to this spec (rev 1.8 rules), including per-input header §17 blocks, off-MC `tests/Av01Tests/` 154/154, and the native MultiCharts .NET64 verification on EttienneMiniPC (`PLTR` 1-minute, `FixedContracts` = 2, 2024: one startup no-cost-row `Warning` (`floorTicks(0)`) and one layout `Warning` (Data1 not 15-minute or Data2 not 60-minute, no trades), kept running to 2024-12-31; `@ES` 15-minute (Data1) + `@ES` 60-minute (Data2) + `@ES` 1 Day (Data3, `AdvDataStream` = 3), 2024: `floorTicks(14)`, `roll(Table)`, `ThreeCap` read ADV20 from Data3 Daily and skipped 24 setups at Info (`Allocation`), and `FixedContracts` = 2 closed 14 trades across long and short sides, with 4 T1 partials, 72 trail updates, 2 invalidations, 1 trail-close and 9 hold lines; 0 compile errors, 0 runtime errors, 0 exceptions). **Trailing-start trigger aligned to `_GenericExit`:** in `TargetMode = Trail`, shared `_GenericExit` `ETrailStart.AtTrigger` (`TrailStartUnit` `RMultiple`, `TrailStartValue` 1.0) starts the trail on the closed bar's **close** (long: close ≥ entry + 1 R; short: close ≤ entry − 1 R; GX spec §4.4), while §5a said the bar's low and §5 said "+1 R" without naming the price. Ettienne approved the spec alignment on 2026-12-26, the same close-based alignment he approved for AV-02 earlier on 2026-12-26 and asked for on VW-01 on 2026-12-25, so shared `_GenericExit` stays unchanged and §5 / §5a now say close. **Exit-reason label order:** shared `_GenericExit` checks `INVALIDATE` before `TIME`, so on a bar where a host invalidation (INVALIDATION, TRAIL-CLOSE or ROLL) and the max-hold exit are both due, the exit is labelled with the invalidation reason; the market exit itself (price and bar) is the same, and only the reason label differs from the §5 same-bar precedence order. The "Current code on `main`" section, §6, §8.0, §9, §12 and §14 items 6 and 10 are updated to the rebuilt code; the rev 1.8 notes that described the catalogue port are replaced, and the rev 1.8 changelog entry below is kept as history. Docs only.

**Rev 1.8 (draft), Monday 21 Dec 2026 (CT)** — aligned with `origin/main` @ `47e07d0` (after #226, #227, #229 and #230) so Coder can review the spec against the code, in the style of PS-02 spec 01 rev 1.10 / 1.11. `sandbox/_AV_01_SwingHighAVWAP.Strategy.CS` on `main` is the 2026-11-15 catalogue port with later shared fixes, **not** the full-spec rebuild that Ettienne confirmed on 2026-11-22 (`specs/batch1-full-spec-plan.md`, decision 3; only PS-02 has been rebuilt, #172). This revision keeps the approved target rules (§§1–13) and records what the code does today in the new **Current code** section after §2, in the §6 sizing rewrite, the §8 code-input table and the §14 code-gap items. Changes: target file name corrected to `_AV_01_SwingHighAVWAP`; §2 data layout (code: Data1 1-minute + Data2 60-minute + daily); cost floor `optionalCostFloor(1)` (#230) and the superseded 1%-equity skip (§5, §5a); §6 rewritten for the #159 shared three-cap sizer, `AdvDataStream` and the M-PORT `MinOfProposed` default (#226) and add legs (#227); §8 code inputs (8 `[Input]`s); §9 logging as coded (daily checks line); §12 checklist status; §14 new items on the code gaps and the resolved no-cost-row rule (Ettienne 2026-12-20). Docs only.

**Rev 1.7 (draft), 11 Nov 2026 (EST)** — owner short-side answers applied (Ettienne 2026-11-11 09:52 ET: *"1. Yes, flag it and don't trade it.  2. Yes, and big-winner rule applies to it.  3. Accept them for now and we can clarify them using testing - note that in the signals that testing needs to confirm the short side trades. 4. Get their own values.  5. Yes, trail the whole position, log an info message.  6. Make it an input setting using an enum  7. Yes keep it the same - we might have to change it later on for the short side so make a note of that."*): short arm approved, `Side` default `Both`, big-winner rule on the short arm too (answer 2); own-mirror short rules pending test confirmation (answer 3); Long/Short input pairs (§8.2); T1-SKIPPED rule (Prog §7.2a).

**Rev 1.6 (draft), 11 Nov 2026 (EST)** — PROPOSED short mirror (swing-low AVWAP loss) written out in new §5a, gated by `Side` default `LongOnly` (Ettienne 2026-11-11 09:36 ET: *"Please review the strategies thoroughly and make sure that where shorts are involved, we have clarity around handling the short scenario's."*); conventions in Prog §7.9. No owner-approved rule changed in meaning.

**Rev 1.5 (draft), 10 Nov 2026 (EST)** — add inputs (`AddMode` etc., default None) per Prog §7.7, owner-approved 22:06 ET.

**Rev 1.4 (draft), 10 Nov 2026 (EST)** — §8.1 Variants added: every true variation is selectable via Inputs, default = primary (owner, 20:31 ET). Multi-value inputs are typed C# enums, not ints or strings (owner, 20:34 ET; Prog §3 rules 8–9).

**Rev 1.1 (draft), 10 Nov 2026 (EST)** — owner answers of 19:44 ET applied (costs, 2 contracts, news exit, holdout scope, big-winner rule; Prog rev 1.1). Batch 1, build order #5. Shared rules: [00-programme-overview.md](00-programme-overview.md) (*Prog §x*). Catalogue: § AV-01. Target file: `sandbox/_AV_01_SwingHighAVWAP.Strategy.CS`, class `_AV_01_SwingHighAVWAP` (rev 1.8: the file on `main`; earlier revisions named `_AV_01_SwingHighAvwapReclaim`, which does not exist). Stage: sandbox. Acceptance policy: **`big-winner-trend`** (owner, 2026-11-10 19:44 ET: "yes, use the big-winner rule"), predeclared in the header before any result is read.

## 1. Purpose and edge (with sources)
- **Mechanism.** Everyone who bought since the last significant swing high is under water while price is below that swing-high AVWAP, so they sell rallies to get out at break-even. When price reclaims and holds above it, that supply has been absorbed; the cohort is back in profit and the shorts from the high are under water (Cat. AV-01). Shannon: buy strength after a pullback that recovers above a swing-high AVWAP; stop below the most recent higher low.
- **Evidence.** Grade **E**, practitioner only, untested. No controlled study of swing-anchored AVWAPs on futures was found (Cat. v1 AV family prior, searched 20 Oct 2026); Telonics AVWAP bounces are inside noise (Cat. §0 item 3). The test must beat a fake anchor and a matching-length SMA.
- **Horizon.** Swing: days to weeks (owner: scalps to swings of days–weeks, a month as a soft limit). This is the only batch-1 strategy that holds overnight and over weekends.

## 2. Instruments and timeframes
@ES, then @NQ swing sleeve; CL/GC/ZN later (Cat. AV-01) after M8/M9. Streams (same root, same 24h Globex template, unadjusted):
- **Data1 = 15-minute:** HL trigger, orders.
- **Data2 = 60-minute:** swing-high anchor, AVWAP, reclaim signal (`SignalTf = H60`). Closed Data2 bars only (M-MTF `HtfClosed`; manual §4.12; P2 rule: a Data2 bar is used only once its close time ≤ the Data1 bar time).
- **Daily:** M-DAILY (`NeedsDaily = true`) for ATR20d and the trend filter.
- Warm-up: 60 sessions (50-day filter + anchors). Anchors older than the last roll splice are dropped (Cat. AV-01 data line).

## Current code on `main` (rev 1.9, checked on `origin/main` @ `4c82534`)
The file on `main` is `sandbox/_AV_01_SwingHighAVWAP.Strategy.CS` (class `_AV_01_SwingHighAVWAP`, base `_VolumeProfileFuturesBase`). **Rev 1.9: it is now the full-spec rebuild of this spec.** PR #241 (`6a59407`, merged into `main` as `4c82534` on 2026-12-26) replaced the 2026-11-15 catalogue port, completing the 2026-11-22 decision 3 full-spec rebuild for AV-01 (`specs/batch1-full-spec-plan.md`). PS-02 (#172), PS-01 (#235), VW-01 (#237), AV-02 (#239) and AV-01 are rebuilt; OF-01 remains. The rebuild was checked off-MC (`tests/Av01Tests/` 154/154) and natively in MultiCharts .NET64 on EttienneMiniPC: `PLTR` 1-minute, `FixedContracts` = 2, 2024, one startup `Warning` (no cost row, `floorTicks(0)`) and one layout `Warning` (needs Data1 = 15-minute and Data2 = 60-minute, no trades), kept running to 2024-12-31 16:00; `@ES` 15-minute (Data1) + `@ES` 60-minute (Data2) + `@ES` 1 Day (Data3, from 2023-10-02, `AdvDataStream` = 3), 2024, `floorTicks(14)`, `roll(Table)`: `ThreeCap` read ADV20 from Data3 Daily, found 390 anchors and 122 reclaims, and skipped 24 setups at Info (`Allocation`), and `FixedContracts` = 2 closed 14 trades across long and short sides (11 long: 3 positive-R, 8 negative-R; 3 short: 1 positive-R, 2 negative-R; 11 stop, 2 invalidation, 1 trail-close), with 4 T1 partials, 72 trail updates and 9 hold lines; 0 compile errors, 0 runtime errors, 0 exceptions. The short side took 3 trades in that run but stays `SHORT SIDE UNCONFIRMED` until the §10 20-trade short review is recorded. The code's `RulesVersion` string (`spec05-rev1.8`) and header still name spec rev 1.8; rev 1.9 changes no trading rule except the written Trail-mode trailing-start price (below), which now matches what GX does.

| Item | Target (this spec) | Code on `main` (PR #241 rebuild) |
|---|---|---|
| Data | Data1 = 15-minute, Data2 = 60-minute, daily | Data1 = 15-minute (HL/LH trigger, orders, GX management), Data2 = 60-minute (anchor zigzag, anchor AVWAP, ATR14(60m) for δ60, reclaim, cancel, invalidation and trail closes, read through M-MTF `HtfClosedBar`, P2 rule), and the daily series on `AdvDataStream` (normally Data3) for `ThreeCap` ADV20 and M-DAILY. Any other Data1 / Data2 layout logs one startup `Warning` and takes no trades |
| Anchor | Newest confirmed 60m zigzag swing high (`AnchorK` 3) | Newest confirmed 60m PRICEACTION AtrZigZag swing high (`AnchorKLong` × ATR(20) of Data2; short: swing low, `AnchorKShort`). The anchor AVWAP is a local accumulator from the extreme bar (M-AVWAP is not used) and expires after 30 sessions; a roll splice drops the anchors. Long and short anchors are tracked independently |
| Daily filter | Prior completed daily close > SMA50 | `DailyContext.PrevClose > DailyContext.Sma200` with `DailyConfig.smaLength = 50` (as spec); `TrendFilter = Tsmom` uses TSMOM(252). Short mirror: prior close < SMA50 |
| Reclaim | ≥ 10 consecutive 60m closes below AVWAP, then a 60m close above AVWAP + δ60 | ≥ `BarsBelowMinLong` closed signal-TF closes below the AVWAP, then a close above AVWAP + δ60, δ60 = max(2 ticks, 0.10 × ATR14(60m)). `SignalTf = M15` counts 15m closes against the 60m AVWAP. A close inside [AVWAP, AVWAP + δ60] neither extends nor resets the spell |
| Trigger | First 15m fractal HL above the AVWAP; buy-stop = confirming bar high + 1 tick | Same: first confirmed 15m fractal (strength 3) `EPivotLabel.HL` above the AVWAP after the reclaim; buy-stop `AV01LE` = confirming bar high + 1 tick (short: LH, sell-stop `AV01SE` = confirming bar low − 1 tick). Re-sent on every closed Data1 bar while pending, behind `hostGate` |
| Setup cancel | 60m close back below AVWAP − δ60 | Coded: a signal-TF close below AVWAP − δ60 before the fill cancels the setup (short: above AVWAP + δ60) and logs `CANCEL` plus a `reclaim-cancel` skip |
| Window | 09:45–15:30 ET RTH | RTH signal bars, `EntryStartHHMM` 945 to `EntryEndHHMM` 1530, none on or after an early-close flat-by cutoff; roll-window days, the roll lead, tier-1 `EventBlackout` and the news window block entries |
| Sides | `Side` default `Both` incl. the §5a short arm | Long and short: `Side` enum `ESide { Both, LongOnly, ShortOnly }`, default `Both`; short side marked `SHORT SIDE UNCONFIRMED` |
| Initial stop | HL − 1 tick, minimum max(0.3 × ATR20d, cost floor) | Same: HL − 1 tick (short: LH + 1 tick), widened to at least max(`SwingFloorAtr20dLong/Short` × ATR20d, `optionalCostFloor(1)`), the floor resolved once at startup behind `m_floorResolved` (#230) |
| Target | Half at the anchor swing high, runner on the new impulse AVWAP trail (60m) | Embedded GX: `TargetMode = SwingHigh` → `ScaleOutThenRunner`, 50% at the anchor swing extreme (`AV01LT1` / `AV01ST1`), runner on the EX-04 trail of the new impulse AVWAP (15m, anchored at the entry HL/LH bar), updated on closed 60m bars through `GxTrailLow` / `GxTrailHigh` (`ETrailStart.AfterT1`). T1 already passed at the planned entry → T1 skipped, whole position trails (`ETrailStart.Immediately`, `AV01 Info: T1-SKIPPED`); a fill that gaps through T1 is handled by GX `Open` `SkipT1`. `TargetMode = Trail` → no fixed target, `ETrailStart.AtTrigger`, `RMultiple` 1.0 |
| Trailing start (Trail mode) | +1 R on the closed bar's **close** (rev 1.9) | Shared `_GenericExit` `ETrailStart.AtTrigger`: closed bar close ≥ entry + 1 R (short: close ≤ entry − 1 R) starts the trail |
| Trail level | stop = max(stop, newAVWAP − 2 ticks) | GX moves host `GxTrailLow` / `GxTrailHigh` levels one more tick and only tightens, so the host passes impulse AVWAP ∓ (`TrailOffsetTicks` − 1) ticks; the 60m trail-close check uses the full offset |
| Invalidation | 60m close below AVWAP − δ60 before T1 | Coded via `GxInvalidate`: before T1 (trail not on), a 60m close below the anchor AVWAP − δ60 (short: above AVWAP + δ60), reason `INVALIDATION`; after the trail is on, a 60m close beyond the impulse AVWAP ∓ `TrailOffsetTicks`, reason `TRAIL-CLOSE` |
| Hold | Overnight / weekend; max hold 20 sessions; roll flatten 1 session before the roll | GX `SessionExit = HoldOvernight`, `MaxHoldDays = MaxHoldSessions` (default 20 trading sessions), exit at the 15:45 ET cutoff (early-close aware) of the last session; overnight and weekend holds allowed |
| Roll | Flatten at the 15:45 ET bar of the last session before the roll date | Coded via `GxInvalidate`, reason `ROLL`: flatten at the 15:45 ET bar of the session `RollFlattenSessions` before a Table roll date (`ROLL-EXIT`); entries blocked in the lead (`roll-lead` skip). `SessionsToRoll` counts weekdays only; holidays are not removed |
| News / events / adds | Blackout, `NewsExitMinutes`, `AddMode` | Tier-1 `EventBlackout` (−2/+10 min) blocks entries; `NewsExitMinutes` input (default 0 = off) passed to GX; `AddMode` enum `EAddMode { None, OnNewPullback }`, default `None`, with `MaxAdds`, `AddContracts`, `AddMinRLong/Short`, `AddStopMode`; adds armed with `portfolioArmAdd`, and `onAddFill` closes the old segment R |
| `Gate` / `ExitMode` | — | Removed, as in PS-01, VW-01 and AV-02 |
| Sizing | #159 ThreeCap | `sizerNeeds(...)` first in `StartCalc`; `proposeSize(a.Side, a.Trigger, a.Structural, a.Widened)` while the entry stop is pending; q < 1 → `SKIP risk-budget` at Info. No separate margin skip |
| Rule inputs | §8 typed inputs and §8.2 Long/Short pairs | 34 `[Input]`s (plus inherited `TraceLevel`), including the Long/Short pairs; each documented in header §17 |
| Acceptance | `big-winner-trend` | Header §18 `big-winner-trend`; `AcceptancePolicy` default `BigWinnerTrend` |
| Event tags | `logSignal("AV01", …)` | Coded on armed HL/LH triggers and skips; ctx carries the K-FL fake-anchor AVWAP, SMA control and δ60 |

## 3. Engines
| Need | Engine / member |
|---|---|
| Swing-high anchor (k × ATR on 60m) | PRICEACTION extra instance on Data2, `pivotMode = EPivotMode.AtrZigZag`, `atrMultiple = AnchorK` (3.0), role `"anchor"` |
| AVWAP from the swing high | M-AVWAP with `AvwapLimits.dataStream = 2`, `AvwapEvents = EAvwapAnchor.SwingHigh` (long side), `maxAgeSessions = 30` (**PROPOSED**). Same back-fill VERIFY as AV-02 §3; fall back to a local Data2 accumulator if needed |
| HL trigger | PRICEACTION main engine on Data1 (fractal, N = 3 on 15m per Cat. §2.1) |
| Trend filter | **Daily close > 50-day SMA** (primary, Cat. AV-01). M-DAILY's SMA length is configurable: `DailyConfig.smaLength` (default 200) drives the property named `Sma200` (`_DailyContext.Function.CS` l.28/132). So set `smaLength = 50` through the protected config and read `Sma200` as SMA50 (comment the misleading name). Compare it with `PrevClose`, the same level-close series. Alternative per the catalogue: `Tsmom(n) > 0` (RG-06). **PROPOSED – owner to confirm** SMA50 as primary. No engine change is needed |
| Runner trail (EX-04 on the new impulse AVWAP) | A second AVWAP anchored at the entry HL bar on Data1 (local accumulator, or M-AVWAP `SwingLow` on Data1 if a second manager is supported — VERIFY) |
| Session, news, roll, cost floor, sizing, journal | As PS-02 §3 |

## 4. Entry rules (long only in the catalogue; a PROPOSED short mirror is in §5a)
The catalogue writes AV-01 long-side ("buy strength"). Batch 1 implements **both sides** (`Side` default `Both`; **Owner-approved 2026-11-11 09:52 ET**, answer 2: *"Yes, and big-winner rule applies to it."*): the long as the catalogue describes it, and the short mirror (swing-low AVWAP loss) written out in §5a. The K-DR drift check is reported per side.
1. **Anchor:** the newest confirmed 60m zigzag swing high (reversal ≥ `AnchorK` × ATR on 60m); AVWAP usable from confirmation.
2. **Filter:** at the prior completed daily close, close > SMA50 (or the chosen alternative).
3. **Reclaim signal:** after ≥ 10 consecutive closed 60m bars with close below the anchor AVWAP, a 60m close above AVWAP + δ60, with δ60 = max(2 ticks, 0.10 × ATR14(60m)) (**PROPOSED – owner to confirm** δ60, by analogy with Cat. §2.1 δ). `SignalTf = M15` (sweep arm): the same on 15m closes (≥ 10 bars below on 15m).
4. **Trigger:** after the reclaim, the first Data1 15m fractal pivot low labelled `EPivotLabel.HL` whose price is above the AVWAP. Buy-stop `AV01LE` = confirming bar high + 1 tick.
5. **Setup cancel:** a 60m close back below AVWAP − δ60 before the fill cancels the setup (**PROPOSED – owner to confirm**); a new reclaim needs a fresh ≥ 10-bar spell below.
6. **Window:** entry orders are sent only on RTH bars 09:45–15:30 ET (**PROPOSED – owner to confirm**; the stop may fill on the next RTH bar), not on a roll-window day, not in `EventBlackout`, and not within `RollFlattenSessions` of the next roll.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | HL − 1 tick (Shannon). **Minimum:** the larger of the swing cost floor 0.3 × ATR20d and the instrument cost floor (ES 14, NQ 19 ticks), measured from the planned entry. **Maximum:** none (rev 1.8: the old "widened risk > 1% equity → skip" is superseded; the #159 shared sizer measures qR on the widened stop and skips only when q = 0, §6). **Rev 1.8, cost floor:** `optionalCostFloor(1)` (#230): a symbol with no cost row logs one startup `Warning` and keeps the stop unchanged. Frozen at entry; works 24h on the Globex chart. | Cat. AV-01 ("floored at the swing cost floor (≥ 0.3 × ATR20d)"); Cat. §2.1 |
| **Targets** | `TargetMode = SwingHigh` (primary): T1 = the anchor swing-high price + 0 (retest), limit `AV01LT1`. q ≥ 2: ⌊q/2⌋ at T1, runner trailed. q = 1: `SingleLotMode` (default ExitAtT1). `TargetMode = Trail`: no fixed target. | Cat. AV-01 ("swing high + 0 (retest), then trail EX-04"; sweep {swing high, trail}). Half-and-trail reading **PROPOSED – owner to confirm** |
| **Minimum reward** | None in the catalogue; b journaled. If entry ≥ T1 at fill (gap through the swing high), T1 is skipped and the whole position goes to the trail, with the Info line `AV01 Info: T1-SKIPPED …` (Prog §7.2a, **Owner-approved 2026-11-11 09:52 ET**: *"Yes, trail the whole position, log an info message."*). | |
| **Break-even** | None specified; not added. | Cat. AV-01 |
| **Trailing (EX-04 on the new impulse AVWAP)** | Anchor = the entry HL bar. Activation: after T1 (SwingHigh) or once a closed bar's **close** ≥ entry + 1 R (Trail mode, **PROPOSED**). This is shared `_GenericExit` `ETrailStart.AtTrigger` (`TrailStartUnit` `RMultiple`, `TrailStartValue` 1.0; GX spec §4.4: long close ≥ entry + d). **Rev 1.9:** earlier revisions said "+1 R" without naming the price; Ettienne approved on 2026-12-26 that the spec follows the close-based GX rule, as AV-02 did earlier on 2026-12-26 and VW-01 on 2026-12-25, so shared `_GenericExit` stays unchanged. Rule: stop = max(stop, newAVWAP − 2 ticks) at each closed **60m** bar, and exit at market on the first 60m close < newAVWAP − 2 ticks. Using the 60m close rather than EX-04's 5m close for a swing hold is **PROPOSED – owner to confirm**. | Cat. AV-01; EX-04 |
| **Time stop / max hold** | Max hold `MaxHoldSessions` = 20 trading sessions (≈ one month, the owner's soft limit): market exit at the RTH close bar (15:45 ET 15m bar) of session 20. **PROPOSED – owner to confirm** (the catalogue states no time stop; the Page says each swing consumer needs an explicit maximum hold). | Owner horizon; Page decisions item 1 |
| **Overnight / weekend** | Allowed. Overnight and weekend gap risk is accepted: a stop gapped through fills at the next bar's open (MC behaviour) and is reported as gap slippage. Overnight margin is checked in the run sheet. | Cat. AV-01 "holds overnight (swing) → gap risk" |
| **Invalidation** | A **60m close below the original swing-high AVWAP − δ60** before T1 → market exit (the reclaim failed). **PROPOSED – owner to confirm.** | Mechanism in Cat. AV-01 |
| **Adds** | `AddMode` (`EAddMode`, default **None**: the catalogue and the notes do not add; Shannon not available). With `OnNewPullback`: a new confirmed 15m HL above the new impulse AVWAP (buy-stop above it; adds are placed only inside the entry window and are then held with the swing position) while the position is open and the last close is ≥ average entry + `AddMinR` × R (the current 1R, re-based on each add fill: Prog §7.7, PR #118 §3a, owner-approved 22:35 ET); `AddContracts` 1 per add, at most `MaxAdds` (2); the stop for the whole position is raised per `AddStopMode` (default `RaiseToAddLow` = that HL − 1 tick, one-way). Adds join the runner. An add that fails the open-risk check is skipped (`SKIP add-risk`). Chart only until M-PORT supports adds (Prog §7.7). **Rev 1.8:** M-PORT add legs are built (#227); adds need MM `AddPolicy = AllowWithinCap` (default `Refuse`). **Owner-approved 2026-11-10 22:06 ET** | Prog §7.7 |
| **Re-entry** | One trade per anchor/reclaim. After a stop-out, a new trade needs a new reclaim (a new ≥ 10-bar spell below the AVWAP and a new close above). | Cat. AV-01 |
| **News** | Entry blackout: no entry orders in `EventBlackout` (−2/+10 min, tier-1). **News exit:** `NewsExitMinutes` (int minutes; default 0 = off, **PROPOSED – owner to confirm**). When > 0, at the last closed **15m** bar before release − N (`0 < MinutesTo(EEventTier.T1) < N + 15`, Prog §7.6) the whole swing position is flattened with `AV01LX`, reason `NEWS`, and entries stay blocked until release + 10 min. This applies overnight too (e.g. an 08:30 release is exited from the 08:15 bar close when N = 5). A `NEWS` exit ends that reclaim; a new trade needs a new reclaim. Note: with N > 0 a 20-session swing will usually be cut by a tier-1 release (several per month), which changes the strategy's character, so a non-zero value is a separate registered trial. When ≤ 0 the position holds through news with its stop. | Owner 2026-11-10; Prog §7.6 |
| **Holiday** | Full-close days: no bars; the position is held. Early close: no new entry orders after the cut-off; the position is held over the early close. ES/NQ `_CmeHolidays`; CL/GC/ZN M8 tables (2016–2026; outside that range S4 refuses in-advance use, so runs stay inside it). | Prog §7.6; M-INSTR M8 |
| **Roll** | Unadjusted continuous data: a position held across the splice would book the roll gap as P&L. So: **flatten at the 15:45 ET bar of the last session before the roll date** (`RollFlattenSessions` = 1) and block new entries from 1 session before the roll; anchors are dropped at the splice (M-AVWAP invalidate-on-roll). ES/NQ roll dates from `RollDetection = ERollDetection.Table` (PR #116 Globex-day keying); M9 leaves detection at the literal 8-point gap. The roll exit is journaled `ROLL`. **PROPOSED – owner to confirm** the 1-session lead. | Cat. AV-01 data line; manual §4.7, §4.13 |
| **Orders and fills** | Buy-stop entry; stop `AV01LS` (24h); T1 `AV01LT1` (trade-through); market exits `AV01LX`. Bar Magnifier 1m on Data1. | Prog §4, §7.1 |
| **MM interaction** | Prog §7.5. In PT the MM's daily-loss flatten (`ForceClosePosition`, fills at the bar-T close) can close a swing position intraday; the strategy then logs `FLAT-BY-MM` and does not re-enter that anchor. `PortfolioFamily = "AV"`. | Check 7 |
| **Same-bar precedence** | MM force-close → stop → T1 → news exit → roll flatten → max-hold exit → invalidation (60m close) → AVWAP-trail close → trail update. **Rev 1.9, exit-reason label:** shared `_GenericExit` checks `INVALIDATE` before `TIME`, so when a host invalidation (INVALIDATION, TRAIL-CLOSE or ROLL, all sent through `GxInvalidate`) and the max-hold exit are due on the same bar, the exit is labelled with the invalidation reason instead of `MAXHOLD`. The market exit itself (price and bar) is the same; only the reason label differs. `_GenericExit` is unchanged. | Prog §7.4 |

### 5a. Short side: swing-low AVWAP loss (approved arm, rules unconfirmed until tested)
**Status: short arm approved** (**Owner-approved 2026-11-11 09:52 ET**, answer 2: *"Yes, and big-winner rule applies to it."*). The catalogue and Shannon describe AV-01 long only ("buy strength after a pullback that recovers above a swing-high AVWAP"); the short rules below are our own mirror (rev 1.6), accepted for now and unconfirmed until testing confirms the short trades (note below). `Side` (`ESide`) default is now **`Both`**. The short arm is registered alongside the long with its own controls; the losing-side rule (Prog §6 item 12) applies. **Acceptance:** `big-winner-trend` applies to the short arm too (§11). Conventions: Prog §7.9. `side = −1` in every log line.
- **Mechanism (mirror, PROPOSED).** Everyone who sold since the last significant swing low is under water while price is above that swing-low AVWAP, so they cover on dips. When price loses and holds below it, that demand is gone; the longs from the low are now under water and sell rallies, so a rally that fails below the AVWAP is the entry.
**Short side unconfirmed** (**Owner-approved 2026-11-11 09:52 ET**, answer 3: *"Accept them for now and we can clarify them using testing - note that in the signals that testing needs to confirm the short side trades."*): these own-mirror short rules are accepted for now. The implemented signal must say so in its header and short branch, and testing must confirm the short trades (Prog §7.9 item 11; §10 and §12 below).

| Item | Short rule (own mirror; values from the `…Short` inputs, §8.2) |
|---|---|
| Anchor | The newest confirmed 60m zigzag swing **low** (reversal ≥ `AnchorK` × ATR on 60m); AVWAP usable from confirmation. Long and short anchors are tracked independently. |
| Daily filter | At the prior completed daily close, close **< SMA50** (`Sma50`), or TSMOM **< 0** (`Tsmom`). |
| Loss signal | After ≥ `BarsBelowMin` (10) consecutive closed 60m bars with close **above** the anchor AVWAP, a 60m close **below AVWAP − δ60** (same δ60). `SignalTf = M15` mirrors on 15m. |
| Trigger and entry | After the loss, the first Data1 15m fractal pivot **high** labelled **`EPivotLabel.LH`** whose price is **below** the AVWAP (the rally that fails below it). **Sell-stop** `AV01SE` = confirming bar **low − 1 tick**. |
| Setup cancel | A 60m close back **above AVWAP + δ60** before the fill; a new signal needs a fresh ≥ 10-bar spell above. |
| Window | As the long (orders sent 09:45–15:30 ET RTH bars; not on roll-window days, `EventBlackout`, or within `RollFlattenSessions` of the roll). |
| Initial stop | **LH + 1 tick** (above the recent lower high), widened **upward** to at least entry + max(`SwingFloorAtr20d` × ATR20d, instrument floor); frozen; works 24h (rev 1.8: the shared sizer resizes on the widened stop; the old "> 1% equity → skip" is superseded). `AV01SS`. |
| T1 | `SwingHigh` mode, short: T1 = the anchor swing-**low** price − 0 (retest), buy-to-cover limit `AV01ST1`, ⌊q/2⌋; the member name `SwingHigh` means "the anchor swing extreme". If entry ≤ T1 at fill (gap through the swing low), T1 is skipped and the whole position goes to the trail, with the Info line `AV01 Info: T1-SKIPPED …` (Prog §7.2a, **Owner-approved 2026-11-11 09:52 ET**: *"Yes, trail the whole position, log an info message."*). `Trail` mode as the long. |
| Break-even | None. |
| Trailing (EX-04, new impulse AVWAP) | Anchor = the entry LH bar. After T1, or once a closed bar's **close ≤ entry − 1 R** (Trail mode): shared `_GenericExit` `ETrailStart.AtTrigger` (GX spec §4.4: short close ≤ entry − d). **Rev 1.9:** earlier revisions said the bar's low; Ettienne approved on 2026-12-26 the close-based GX rule, so shared `_GenericExit` stays unchanged. stop = **min(stop, newAVWAP + 2 ticks)** at each closed **60m** bar, capped one tick above the last close; market exit on the first 60m close **> newAVWAP + 2 ticks**. |
| Invalidation | Before T1: a 60m close **above the original swing-low AVWAP + δ60** → `AV01SX`. |
| Max hold / overnight / weekend / holiday / roll / news | As the long: 20 sessions; overnight and weekend holds allowed; flatten before the roll; `NewsExitMinutes` per §5. |
| Adds (`OnNewPullback`) | A new confirmed 15m **LH below the new impulse AVWAP** (sell-stop below it; inside the entry window) while last close **≤ average entry − `AddMinR` × R**; whole-position stop **lowered** to that **LH + 1 tick**, never raised; R re-base with `side = −1`; `AV01SA1`, `AV01SA2`. |
| Re-entry | One trade per anchor/loss; after a stop-out a new trade needs a new ≥ 10-bar spell above and a new close below. |
| MFE / MAE / risk %, reports | Prog §7.9 items 2 and 8; short results are never pooled with the long primary in its acceptance verdict. |
| Short-specific risks | (a) **Overnight gap-up / squeeze risk:** the only batch-1 swing short. A stop gapped through fills at the next bar's open (MC) and is journaled as gap slippage; the `actualToPlanned` > 1.00 / > 1.10 counts are reported by side. CME overnight price limits and downside-only RTH circuit breakers do not cap a rally (**VERIFY** the current CME rules before any run). (b) **Drift:** ES/NQ drift up over 20-session horizons, so the short arm faces a structural headwind; K-DR and the controls (K-FL-anchor, K-SMA) are run on the short arm separately. (c) The big-winner policy (`big-winner-trend`) applies to both arms (owner-approved 09:52 ET). |

## 6. Sizing, risk and M-PORT
**Rev 1.8: rewritten to the code on `main` and to the shared rules after #226 / #227.** Sizing is the #159 shared three-cap sizer (Prog §7.8.1), on the chart and in Portfolio Trader alike. The earlier text (`Contracts` = 2 fixed, "future %-risk sizing") is superseded (Prog §7.8.3).
- **Inputs (code names):** `SizingMode` (`ESizingMode { ThreeCap, FixedContracts }`, default `ThreeCap`), `AllocationPct` (0 = class default: 0.5 futures, 0.3 stocks / ETFs), `RiskPct` (default 0.01, range (0, 1]; PS-02 names the same sizer input `RiskFractionPct`), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics mode only), `AdvDataStream` (0 = not set). Passed with `sizerNeeds(SizerInputs.Of(...))` as the first statement of `StartCalc`.
- **Size:** `q = proposeSize(side, entry, stop)` = min(qA, qR, qV) on the cost-floor-widened stop. `AdvDataStream` names the separate daily series for ADV20; 0, a missing series, a series that is not 1-day, or Data1 stops `ThreeCap` at StartCalc with a `SIZE Error`. All caps use floor.
- **Zero:** q < 1 skips the entry (the sizer's rate-limited `size 0 (<cap>)` line) and ends the day (`m_done = true`). There is no separate 1%-equity skip (Prog §7.8.1 item 5, D-10 decision D13).
- **Mechanics mode:** `SizingMode = FixedContracts` trades `FixedContracts` with no caps.
- **Arming / M-PORT:** **rev 1.9:** the PR #241 rebuild calls `proposeSize(a.Side, a.Trigger, a.Structural, a.Widened)` while the entry stop is pending and re-sends the resting entry stop on every closed Data1 bar behind `hostGate` (no `sandboxBook`); `proposeSize` arms M-PORT through `portfolioArm`. AV-01 overrides `PortfolioFamily` = `"AV"`. `_PortfolioRiskManager` has four inputs (`TotalRiskCapPct` 0.1, `TieBreakSeed` 1, `AddPolicy` default `Refuse`, `ClusterCapPct` 0 = profile; #227); its default sizing is `MinOfProposed` = min(armed q, book size, book allocation) since #226 (Ettienne 2026-12-17). **Rev 1.9:** the PR #241 rebuild codes `AddMode = OnNewPullback` adds (default `None`), armed with `portfolioArmAdd`; they need the MM `AddPolicy = AllowWithinCap` (default `Refuse`; #227, Prog §7.7); the §5 "Chart only until M-PORT supports adds" text is superseded.
- **Overnight margin:** if the overnight margin per contract does not fit the research equity, the run is "not assessable" (Page acceptance note).

## 7. Session, news, holiday and roll handling
See §5 rows; Prog §7.6.

## 8. Native inputs (header §17)
### 8.0 Inputs in the code on `main` (rev 1.9)
**Rev 1.9:** after PR #241 (`6a59407`, merged into `main` as `4c82534` on 2026-12-26), `sandbox/_AV_01_SwingHighAVWAP.Strategy.CS` on `main` has 34 `[Input]`s (plus the inherited base `TraceLevel`), each documented in header §17. The rev 1.8 table of the catalogue port's 8 inputs (`Gate`, `ExitMode` and the sizer inputs) is superseded.

The rebuilt inputs, in declaration order: `Side` (enum `ESide { Both, LongOnly, ShortOnly }`), `AnchorKLong/Short`, `SignalTf` (enum `ESignalTf { H60, M15 }`), `TargetMode` (enum `ETargetMode { SwingHigh, Trail }`), `BarsBelowMinLong` / `BarsAboveMinShort`, `TrendFilter` (enum `ETrendFilter { Sma50, Tsmom }`), `SwingFloorAtr20dLong/Short`, `MaxHoldSessions`, `RollFlattenSessions`, `TrailOffsetTicksLong/Short`, `AddMode` (enum `EAddMode`), `MaxAdds`, `AddContracts`, `AddMinRLong/Short`, `AddStopMode`, `NewsExitMinutes`, `EntryStartHHMM`, `EntryEndHHMM`, `SingleLotMode`, `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream`, `ControlArm`, `AcceptancePolicy`, `MaxSingleTradeNetProfitPct`, `OutlierRemovalPct`.

These are the §8 rule inputs and §8.2 Long/Short pairs below, which the port had only as hard-coded values. The tables below remain the spec's input definitions; percent inputs are fractions from 0 to 1.

### 8.1 Target inputs (spec rev 1.7)
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | **Both** (owner-approved 2026-11-11 09:52 ET) | — | enum | Fixed per registration | Both = long + the §5a short arm; LongOnly / ShortOnly restrict (e.g. a flagged losing side, Prog §6 item 12) |
| `AnchorK` | double | 3.0 | × ATR(60m) | {2.0, 3.0} | Tuned | Swing significance |
| `SignalTf` | enum `ESignalTf { H60, M15 }` | H60 | — | enum | Tuned | Reclaim close timeframe |
| `TargetMode` | enum `ETargetMode { SwingHigh, Trail }` | SwingHigh | — | enum | Tuned | Target arm |
| `BarsBelowMin` | int | 10 | signal-TF bars | fixed | Fixed (Cat.) | Spell below AVWAP before a reclaim counts |
| `TrendFilter` | enum `ETrendFilter { Sma50, Tsmom }` | Sma50 | — | enum | Fixed (**PROPOSED** choice) | Daily regime filter |
| `SwingFloorAtr20d` | double | 0.3 | × ATR20d | fixed | Fixed (Cat.) | Minimum stop distance |
| `MaxHoldSessions` | int | 20 | sessions | 5–30 | Fixed (**PROPOSED**) | Time stop |
| `RollFlattenSessions` | int | 1 | sessions before roll | 1–3 | Fixed (**PROPOSED**) | Roll exit lead |
| `TrailOffsetTicks` | int | 2 | ticks | fixed | Fixed (EX-04) | Trail offset |
| `AddMode` | enum `EAddMode { None, OnNewPullback }` | None | — | enum | Fixed per registration | Allow adds (Prog §7.7) |
| `MaxAdds` / `AddContracts` / `AddMinR` | int / int / double | 2 / 1 / 1.0 | adds / contracts / R | 0–4 / 1–5 / 0.5–3 | Fixed (**PROPOSED**) | Add limits and the in-profit gate |
| `AddStopMode` | enum `EAddStopMode { RaiseToAddLow, KeepCurrent }` | RaiseToAddLow | — | enum | Fixed | Stop handling on an add fill |
| `NewsExitMinutes` | int | 0 | minutes before a tier-1 release | 0–120; ≤ 0 = disabled | Fixed (**PROPOSED** default) | Flatten the swing position and block entries N minutes before scheduled high-impact news (Prog §7.6) |
| `EntryStartHHMM` 945, `EntryEndHHMM` 1530, `SingleLotMode`, `RiskFractionPct`, `ControlArm`, `AcceptancePolicy` (**default `BigWinnerTrend`** here), `MaxSingleTradeNetProfitPct` (logged only), `OutlierRemovalPct` | as PS-02 §8 | | | | | |

Registered sweep = 2 × 2 × 2 = 8 (Cat. AV-01). Primary: k = 3, 60m signal, SwingHigh.

### 8.1 Variants (true variations, all selectable via Inputs; default = primary)

A variant is an alternative rule, not a different value of a swept number (Prog §3 rules 8–9). Every variant below is a native `[Input]`. A true on/off switch is a `bool`. Every multi-value choice is a **typed C# enum** declared below, with named members only: no integer codes, no strings. The default is always the primary rule, and it is set in the constructor, never by member order. Enum `[Input]`s are already used by compiled repo studies (`_CustomSignal.TraceLevel` and others, Prog §3 rule 9). Whether the chart and Portfolio Trader optimizers can sweep an enum input is **not yet verified**; Coder checks it on the MiniPC (Prog §9). Inputs marked *sweep axis* are also part of the registered sweep. Controls (`ControlArm`) and the offline evaluator setting (`AcceptancePolicy`) are not trading variants and are not listed.

| Variant | Input | Type | Values | Default (primary) | What it changes | Source |
|---|---|---|---|---|---|---|
| Reclaim timeframe | `SignalTf` | enum `ESignalTf` | `H60`, `M15` | `H60` | *Sweep axis.* Timeframe of the reclaim close and the HL trigger | Cat. AV-01 |
| Target structure | `TargetMode` | enum `ETargetMode` | `SwingHigh`, `Trail` | `SwingHigh` | *Sweep axis.* SwingHigh = half at the anchor swing high, runner on the 60m trail; Trail = no fixed target | Cat. AV-01 |
| Daily regime filter | `TrendFilter` | enum `ETrendFilter` | `Sma50`, `Tsmom` | `Sma50` (**PROPOSED** choice) | Above the 50-day SMA, or time-series momentum, as the long regime gate (the §5a short arm mirrors it: below SMA50 / TSMOM < 0) | Cat. AV-01 |
| Adds | `AddMode` (with `MaxAdds`, `AddContracts`, `AddMinR`, `AddStopMode`) | enum `EAddMode`; int; int; double; enum `EAddStopMode` | `None`, `OnNewPullback`; 0–4; ≥ 1; R; `RaiseToAddLow`, `KeepCurrent` | `None` / 2 / 1 / 1.0 / `RaiseToAddLow` | Adds to a winner on the spec's own trigger; raises the whole-position stop | Prog §7.7; owner 22:06 ET |
| Single-contract handling | `SingleLotMode` | enum `ESingleLotMode` | `ExitAtT1`, `RunnerOnly` | `ExitAtT1` | When q = 1: exit at T1, or hold the single contract as a runner | Owner 2026-11-10; Prog §7.2 |

**Enum declarations** (nested `public enum` types in the strategy class; the input property uses the enum type, e.g. `[Input] public EStopMode StopMode { get; set; }`):

```csharp
// Shared enums (Prog §3 rule 9), declared identically in every batch-1 file:
// ESide, ESingleLotMode, EControlArm, EAcceptancePolicy
public enum EAddMode { None, OnNewPullback }              // default None (source does not add)
public enum EAddStopMode { RaiseToAddLow, KeepCurrent }     // default RaiseToAddLow
public enum ESignalTf { H60, M15 }                   // default H60
public enum ETargetMode { SwingHigh, Trail }         // default SwingHigh
public enum ETrendFilter { Sma50, Tsmom }            // default Sma50
```

**Future variants (not built in batch 1, no input yet):** none recorded. Shannon is not available in the owner's Kindle library, so no book variant was added. `AnchorK` stays a swept parameter.

### 8.2 Long / Short input pairs (**Owner-approved 2026-11-11 09:52 ET**, answer 4: *"Get their own values."*; Prog §7.9 item 12)
Each input below is replaced by a Long/Short pair. Wherever §4, §5, §5a, §8 or §8.1 name the single input, longs read the `…Long` member and shorts the `…Short` member. Short defaults equal the long defaults at first (**PROPOSED**), so the first run is symmetric; sweeps run per side (Prog §7.9 item 12, optimizer note). Inputs not listed stay single (side-blind).
| Single input (replaced) | Pair | Type | Default long / short | Range |
|---|---|---|---|---|
| `AnchorK` | `AnchorKLong` / `AnchorKShort` | double | 3.0 / 3.0 | as the single input it replaces |
| `BarsBelowMin` | `BarsBelowMinLong` / `BarsAboveMinShort` | int | 10 / 10 | as the single input it replaces |
| `SwingFloorAtr20d` | `SwingFloorAtr20dLong` / `SwingFloorAtr20dShort` | double | 0.3 / 0.3 | as the single input it replaces |
| `TrailOffsetTicks` | `TrailOffsetTicksLong` / `TrailOffsetTicksShort` | int | 2 / 2 | as the single input it replaces |
| `AddMinR` | `AddMinRLong` / `AddMinRShort` | double | 1.0 / 1.0 | as the single input it replaces |

## 9. Logging
Prefix `AV-01`. `AV-01 ANCHOR tag() high() usable()`; `AV-01 RECLAIM t() barsBelow() avwap() delta60() filter(sma50|tsmom value)`; `AV-01 HOLD day(n)` once per session while open (MFE/MAE so far); exit reasons add `MAXHOLD`, `ROLL`, `INVALIDATION`. Skip reasons: `filter-off`, `no-anchor`, `reclaim-cancel`, `roll-lead`, `event-blackout`, `risk-budget`, `margin`. `logSignal("AV01", …)` on every reclaim + HL, with ctx carrying the fake-anchor and SMA control values.


**Rev 1.9, code on `main`:** the PR #241 rebuild logs with prefix `AV-01`: `CFG` (`AV-01 CFG v(spec05-rev1.8)`), `ANCHOR`, `RECLAIM`, `CANCEL`, `HOLD`, `TRAIL`, `TRAIL-CLOSE`, `INVALIDATION`, `ROLL-EXIT`, `NEWS-EXIT`, `ADD` and `EXIT`, plus rate-limited `Info: SKIP <reason>` lines, `AV01 Info: T1-SKIPPED` and `logSignal("AV01", …)` with the K-FL fake-anchor AVWAP, SMA control and δ60 context. On a symbol with no cost row it logs one startup `Warning` and keeps running; with Data1 not 15-minute or Data2 not 60-minute it logs one layout `Warning` and takes no trades.
## 10. Test plan
- **Windows:** W-M (60m/15m built from 1-minute): development 2016–2022 with yearly anchored folds; validation 2023 → 31 Dec 2024 (fixed cut 2025-01-01, Prog §5.1, owner-approved). The daily filter needs ≥ 50 prior days. Holdout sealed.
- **Controls (Cat. AV-01):** K-FL-anchor (AVWAP anchored at a random bar 20–60 bars before confirmation); K-SMA (SMA of length = bars since anchor); K-FL ±0.5 ATR20d for swing ideas (Cat. §2.3). **Kill:** real anchor ≤ either fake.
- **Gates:** G0-a, G0-b; G0-c roll handling (multi-session anchors); G0-d for the AVWAP level arm.
- **Low frequency:** the catalogue estimates 1–3 trades per month per instrument (an estimate). If validation has < 100 trades the verdict is **inconclusive**; do not relax filters.
- Report overnight gap slippage separately from regular slippage.
- **Short-side confirmation (Prog §7.9 item 11, owner-approved 09:52 ET):** the smoke run must produce short fills; review the first 20 short trades (or all if fewer) bar by bar against §5a (setup, trigger, order type and price, stop, T1, trail, exit reason); record `short-confirmed(<date>, n=<k>)` in the run sheet before any development read.

## 11. Acceptance criteria
Prog §6 + the AV-01 kill, under **`big-winner-trend`** (header standard, Acceptance policy), for the long arm **and the short arm** (**Owner-approved 2026-11-11 09:52 ET**, answer 2: *"Yes, and big-winner rule applies to it."*), each also judged per side (Prog §6 item 12):
- The 10% largest-winner cap is **not** applied.
- **Trader's equation:** cost-adjusted expectancy E = P(win) × average win − P(loss) × average loss (net of $17.00 ES / $9.48 NQ round trips, in R and $) must be > 0.
- **Top-1% trim:** E must stay > 0 after removing the largest 1% of **winning** trades (K = max(1, ⌈1% × winners⌉), rounding per Prog §10); report both E values.
- Every other gate in Prog §6 still applies (net PF ≥ 1.20, samples, drawdown, folds, no year > 50% of net, costs, controls).
- `AcceptancePolicy` input default = `BigWinnerTrend`; `MaxSingleTradeNetProfitPct` is logged but not used as a gate.

## 12. Implementation checklist
**Rev 1.9 status:** PR #241 (`6a59407`, merged into `main` as `4c82534` on 2026-12-26) completed the full-spec rebuild (decision 3 of 2026-11-22), with `tests/Av01Tests/` 154/154 and the native MultiCharts .NET64 smoke runs on EttienneMiniPC (see "Current code on `main`"). The boxes below are ticked for the rebuilt code; the §10 test plan, controls and acceptance gates, and the 20-trade short review, are still to be run.

- [x] Data2 60m setup and closed-bar reads (M-MTF), PRICEACTION zigzag on Data2, M-AVWAP on Data2 (VERIFY back-fill).
- [x] `NeedsDaily = true`, `DailyConfig.smaLength = 50`; filter = `DailyContext.PrevClose > DailyContext.Sma200` (SMA50), NaN → skip `filter-warmup`.
- [x] Reclaim state machine (bars-below counter, cancel), 15m HL trigger.
- [x] `Side` input (default `Both`); the §5a short arm (swing-low anchor, bars-above counter, 15m LH trigger, `AV01S*` orders); a side switched off logs `SKIP side-off`.
- [x] Stop with the swing floor; T1; new-impulse AVWAP trail on 60m closes; max hold; roll flatten via the roll table; holiday/early-close handling.
- [x] Off-MC tests: bars-below counter, roll-lead calculation from the table, max-hold counting across weekends and holidays, precedence.
- [x] `NewsExitMinutes` rule on 15m bars, including overnight releases (Prog §7.6).
- [x] Header §18 (Acceptance policy): `big-winner-trend` predeclared, with the big-winner premise written out (few large trend winners).
- [x] Native compile + smoke (To ≤ 12/31/2024; check that no position crosses a roll).
- [x] Header and short-branch comment `// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)` until the 20-trade short review is recorded.
- [x] Long/Short input pairs per §8.2 (short defaults = long defaults); `T1-SKIPPED` rule and Info line (Prog §7.2a) where the spec has a T1.

## 13. Header mapping
Trigger: in a daily uptrend (close > SMA50), after ≥ 10 60m closes below the AVWAP of the last 3-ATR swing high, a 60m close back above it; then the first 15m HL above the AVWAP → buy-stop above the HL bar. Management: stop 1 tick under the HL (at least 0.3 × ATR20d); half off at the swing high; runner trailed at the new impulse AVWAP − 2 ticks on 60m closes. Exit: stop, T1/trail, a 60m close back below the swing-high AVWAP, 20 sessions, or the session before a roll.

## 14. Open questions for Ettienne
1. ~~Long only in batch 1? (Rev 1.6 had `Side = LongOnly`.)~~ **Owner-approved 2026-11-11 09:52 ET**: both sides; `Side` default `Both`.
2. Trend filter: SMA50 via `DailyConfig.smaLength = 50` (primary) or TSMOM > 0?
3. δ60 = max(2 ticks, 0.10 × ATR14(60m)).
4. Max hold 20 sessions; flatten 1 session before each roll.
5. Reclaim-failure invalidation (60m close back below AVWAP − δ60) and setup cancel.
6. Trail on 60m closes; Trail arm activates at +1 R on the closed bar's close (rev 1.9); skip T1 if the fill gaps beyond it.
7. Hold over early closes, holidays and weekends (news: `NewsExitMinutes` default 0).
8. Prog §10 batch-wide items.
9. ~~**AV-01 short mirror (rev 1.6, §5a, PROPOSED):** approve the swing-low AVWAP loss short (rally fails below it, stop above the recent lower high) as a registered arm? Until then `Side` = `LongOnly`. If approved: same numbers as the long (AnchorK 3, δ60, 10 bars above, 20-session max hold), and does `big-winner-trend` apply to the short arm too, or `catalogue-default`?~~ **Owner-approved 2026-11-11 09:52 ET**: approved; `big-winner-trend` applies to the short arm; separate short values (§8.2) with short defaults = long defaults at first.
10. ~~**Rev 1.8, full-spec rebuild still pending:** the code on `main` is the catalogue port. Should Coder rebuild AV-01 to this spec (decision 3 of 2026-11-22, `specs/batch1-full-spec-plan.md`), as PS-02 was rebuilt, or keep the port for now? Until then the code differs from the target on: long only (no `Side` input, no short arm), Data1 = 1-minute with a 15-bar higher-low proxy instead of a 15m fractal HL, no δ60 margin, no RTH entry window, a full exit at the swing high (no half-and-runner, no impulse-AVWAP trail), no invalidation exit, GX `MaxHoldDays` 10 instead of 20 sessions, no roll-flatten lead, no rule inputs or Long/Short pairs, and no news handling (§ "Current code"). The header §18 acceptance policy says `catalogue-default`, not `big-winner-trend`.~~ **Rev 1.9: resolved by PR #241** (`6a59407`, merged into `main` as `4c82534` on 2026-12-26), which rebuilt AV-01 to this spec (long and short, Data1 15-minute + Data2 60-minute + daily, 60m zigzag anchor with the AVWAP from the extreme bar, δ60 reclaim and setup cancel, 09:45–15:30 ET entry window, confirmed 15m fractal HL/LH trigger, half at the anchor swing extreme with the impulse-AVWAP runner trail and Trail mode, invalidation exit, `MaxHoldSessions` 20, roll-lead flatten, rule inputs and Long/Short pairs, news handling, header §18 `big-winner-trend`).
11. ~~Cost floor on a symbol with no cost row~~ **Resolved (Ettienne, 2026-12-20):** all signals log one startup `Warning` and keep running with stops unchanged; AV-01 uses `optionalCostFloor(1)` since #230.
12. ~~**Trailing-start trigger price (rev 1.9):** in `TargetMode = Trail`, §5a said the closed bar's low (short: low ≤ entry − 1 R) and §5 said "+1 R" without naming the price, while shared `_GenericExit` `ETrailStart.AtTrigger` uses the closed bar's close.~~ **Aligned (Ettienne, 2026-12-26):** AV-01 follows the close-based GX rule (long: close ≥ entry + 1 R; short: close ≤ entry − 1 R); `_GenericExit` stays unchanged.
13. **Exit-reason label order (rev 1.9, note):** §5 same-bar precedence lists the max-hold exit before invalidation, while shared `_GenericExit` checks `INVALIDATE` before `TIME`. When both are due on one bar the exit is labelled with the invalidation reason (INVALIDATION, TRAIL-CLOSE or ROLL); the market exit itself is the same. Recorded for information; no rule change.

## 15. Sources
Cat. AV-01, §0 item 3, §2.1–2.3, §2.6, EX-04, RG-06; Shannon, *Maximum Trading Gains with Anchored VWAP*; Cat. v1 AV family prior (no controlled futures study, searched 20 Oct 2026); engines manual §4.3 (M-DAILY), §4.7, §4.8, §4.12 (M-MTF), §4.13 (rolls), §5.23; M-INSTR M8/M9; Strategy-planning Page (item 5; horizon decision).
