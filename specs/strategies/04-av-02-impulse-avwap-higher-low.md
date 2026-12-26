# AV-02 · Impulse-origin AVWAP higher-low continuation — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Percent input defaults in §8 are fractions, as in PS-02 §8.

**Rev 1.9 (draft), Saturday 26 Dec 2026 (CT)** — records that **PR #239** (`93dda951`, merged into `main` as `187dc61` on 2026-12-26) completed the full-spec rebuild of `sandbox/_AV_02_ImpulseOriginAVWAP.Strategy.CS` to this spec (rev 1.8 rules), including per-input header §17 blocks, off-MC `tests/Av02Tests/` 160/160, and the native MultiCharts .NET64 verification on EttienneMiniPC (`PLTR` 1-minute and 5-minute, `FixedContracts` = 2, 2024: one startup no-cost-row `Warning` and one no-15-minute-series `Warning`, no trades, kept running; `@ES` 15-minute + `@ES` 1 Day, 2024: `floorTicks(14)`, `ThreeCap` skipped 156 setups at Info, and `FixedContracts` = 2 closed 120 trades across long and short sides, with T1 partials, trail updates, AVWAP-loss exits and Info skips; 0 compile errors, 0 runtime errors, 0 exceptions). **Trailing-start trigger aligned to `_GenericExit`:** in `TargetMode = Trail`, shared `_GenericExit` `ETrailStart.AtTrigger` (`TrailStartUnit` `RMultiple`, `TrailStartValue` 1.0) starts the trail on the closed bar's **close** (long: close ≥ entry + 1 R; short: close ≤ entry − 1 R; GX spec §4.4), while §5a said the bar's low and §5 said "+1 R" without naming the price. Ettienne approved the spec alignment on 2026-12-26, the same close-based alignment he asked for on VW-01 on 2026-12-25, so shared `_GenericExit` stays unchanged and §5 / §5a now say close. The "Current code on `main`" section, §6, §8.0, §9, §12 and §14 item 9 are updated to the rebuilt code; the rev 1.8 notes that described the catalogue port are replaced, and the rev 1.8 changelog entry below is kept as history. Docs only.

**Rev 1.8 (draft), Monday 21 Dec 2026 (CT)** — aligned with `origin/main` @ `47e07d0` (after #226, #227, #229 and #230) so Coder can review the spec against the code, in the style of PS-02 spec 01 rev 1.10 / 1.11. `sandbox/_AV_02_ImpulseOriginAVWAP.Strategy.CS` on `main` is the 2026-11-15 catalogue port with later shared fixes, **not** the full-spec rebuild that Ettienne confirmed on 2026-11-22 (`specs/batch1-full-spec-plan.md`, decision 3; only PS-02 has been rebuilt, #172). This revision keeps the approved target rules (§§1–13) and records what the code does today in the new **Current code** section after §2, in the §6 sizing rewrite, the §8 code-input table and the §14 code-gap items. Changes: target file name corrected to `_AV_02_ImpulseOriginAVWAP`; §2 data layout (code: Data1 1-minute + Data2 15-minute); cost floor `optionalCostFloor(1)` (#230) and the superseded 1%-equity skip (§5, §5a); §6 rewritten for the #159 shared three-cap sizer, `AdvDataStream` and the M-PORT `MinOfProposed` default (#226) and add legs (#227); §8 code inputs (9 `[Input]`s); §9 logging as coded; §12 checklist status; §14 new items on the code gaps and the resolved no-cost-row rule (Ettienne 2026-12-20). Docs only.

**Rev 1.7 (draft), 11 Nov 2026 (EST)** — owner short-side answers applied (Ettienne 2026-11-11 09:52 ET: *"1. Yes, flag it and don't trade it.  2. Yes, and big-winner rule applies to it.  3. Accept them for now and we can clarify them using testing - note that in the signals that testing needs to confirm the short side trades. 4. Get their own values.  5. Yes, trail the whole position, log an info message.  6. Make it an input setting using an enum  7. Yes keep it the same - we might have to change it later on for the short side so make a note of that."*): own-mirror short accepted pending test confirmation; Long/Short input pairs (§8.2); T1-SKIPPED rule (Prog §7.2a); `TradesPerDay` typed-enum input (answer 6).

**Rev 1.6 (draft), 11 Nov 2026 (EST)** — short side (swing-high anchor) written out rule by rule in new §5a (Ettienne 2026-11-11 09:36 ET: *"Please review the strategies thoroughly and make sure that where shorts are involved, we have clarity around handling the short scenario's."*); conventions in Prog §7.9. No owner-approved rule changed in meaning.

**Rev 1.5 (draft), 10 Nov 2026 (EST)** — add inputs (`AddMode` etc., default None) per Prog §7.7, owner-approved 22:06 ET.

**Rev 1.4 (draft), 10 Nov 2026 (EST)** — §8.1 Variants added: every true variation is selectable via Inputs, default = primary (owner, 20:31 ET). Multi-value inputs are typed C# enums, not ints or strings (owner, 20:34 ET; Prog §3 rules 8–9).

**Rev 1.1 (draft), 10 Nov 2026 (EST)** — owner answers of 19:44 ET applied (costs, 2 contracts, news exit, holdout scope; Prog rev 1.1). Batch 1, build order #4. Shared rules: [00-programme-overview.md](00-programme-overview.md) (*Prog §x*). Catalogue: § AV-02 (merged DV-12 touch arm). Target file: `sandbox/_AV_02_ImpulseOriginAVWAP.Strategy.CS`, class `_AV_02_ImpulseOriginAVWAP` (rev 1.8: the file on `main`; earlier revisions named `_AV_02_ImpulseAvwapHigherLow`, which does not exist). Stage: sandbox. Acceptance policy: `catalogue-default`.

## 1. Purpose and edge (with sources)
- **Mechanism.** After an impulse leg from a significant low, the AVWAP anchored at that low is the impulse buyers' average cost. The first pullback toward it, if it holds with a higher low, shows them defending; late shorts who sold the pullback are trapped (Cat. AV-02; Shannon: AVWAPs from significant lows act as support).
- **Evidence.** Grade **E**, practitioner only. AVWAP practice has no published controlled statistics; Telonics' AVWAP bounce rates (51.14% from yesterday's high, 52.37% monthly) sit inside noise (Cat. §0 item 3). Final-synthesis cites Tickfloor: a POC pullback did worse than a plain 50% retracement. So AV-02 must beat a fake anchor, a matching SMA and the **same HL rule at a 50% retracement**.
- **Scope in batch 1.** The **intraday arm** only (Page build order item 4: "ES/NQ intraday first, then its separately registered 60m/daily swing arm"). The 60m swing arm is outlined in §10 as a later registration. The DV-12 blind-limit touch arm (Dale) is a later arm too.

## 2. Instruments and timeframes
@ES, then @NQ; CL/GC later. **Data1 = @ES 15-minute** (anchor timeframe, AVWAP, HL and orders), dxFeed continuous unadjusted, 24h Globex template. **PROPOSED – owner to confirm:** a single 15m stream for the intraday arm. The catalogue's "5m anchor / 15m swing (intraday)" is ambiguous; one stream keeps the M-AVWAP P2 placebo available (P2 needs `AvwapLimits.dataStream = 1`). Bar Magnifier 1-minute. Warm-up: 20 sessions.

## Current code on `main` (rev 1.9, checked on `origin/main` @ `187dc61`)
The file on `main` is `sandbox/_AV_02_ImpulseOriginAVWAP.Strategy.CS` (class `_AV_02_ImpulseOriginAVWAP`, base `_VolumeProfileFuturesBase`). **Rev 1.9: it is now the full-spec rebuild of this spec.** PR #239 (`93dda951`, merged into `main` as `187dc61` on 2026-12-26) replaced the 2026-11-15 catalogue port, completing the 2026-11-22 decision 3 full-spec rebuild for AV-02 (`specs/batch1-full-spec-plan.md`). PS-02 (#172), PS-01 (#235), VW-01 (#237) and AV-02 are rebuilt; AV-01 and OF-01 remain. The rebuild was checked off-MC (`tests/Av02Tests/` 160/160) and natively in MultiCharts .NET64 on EttienneMiniPC: `PLTR` 1-minute and 5-minute, `FixedContracts` = 2, 2024, one startup `Warning` (no cost row, `floorTicks(0)`) and one `Warning` (no 15-minute signal series, no trades), kept running to 2024-12-31; `@ES` 15-minute (Data1, 2024) + `@ES` 1 Day (Data2), `floorTicks(14)`, `roll(Table)`: `ThreeCap` read ADV20 from Data2 Daily and skipped 156 setups at Info (`Allocation` 138, `AdvWarmup` 18), and `FixedContracts` = 2 closed 120 trades across long and short sides (46 positive-R, 74 negative-R; 69 stop, 46 flat-by, 5 trail-through), with 14 T1 partials, 713 trail updates, 12 AVWAP-loss exits and 231 Info skips; 0 compile errors, 0 runtime errors, 0 exceptions. The code's `RulesVersion` string (`spec04-rev1.8`) and header still name spec rev 1.8; rev 1.9 changes no trading rule except the written Trail-mode trailing-start price (below), which now matches what GX does.

| Item | Target (this spec) | Code on `main` (PR #239 rebuild) |
|---|---|---|
| Data | §2: Data1 = 15-minute (PROPOSED single stream) | 15-minute signal series: Data1 if Data1 is 15-minute, else Data2 if Data2 is 15-minute (the old port layout, Data1 1-minute + Data2 15-minute, still works). With no 15-minute series the strategy logs one `Warning` and takes no trades. Anchors, pullbacks, HL/LH triggers and the trail level run on closed 15-minute signal bars; pending-entry resend, sizing and the GX exit bar run on every closed Data1 bar. `ThreeCap` needs the daily series on `AdvDataStream` (§6) |
| Anchor | Newest confirmed zigzag low; AVWAP from `UsableFrom`; `maxAgeSessions = 5` (PROPOSED) | Newest confirmed PRICEACTION AtrZigZag low (`ImpulseAtrLong` × ATR(20)); short: zigzag high (`ImpulseAtrShort`). The anchor AVWAP is accumulated by the strategy from its own 15-minute ring starting at the extreme bar (typical price × volume) and used from confirmation (§3 VERIFY: `_AvwapManager` back-fills only while the extreme bar is inside its ring, and P2 needs Data1). M-AVWAP is used only for the P2 shadow; recorded in the CFG line (`anchorAvwap(strategy ring from the zigzag extreme bar; …)`). A newer same-side anchor replaces it; anchors end at a roll or after `AnchorMaxAgeSessions` 5 |
| Impulse high | Highest high from the anchor bar | Highest 15-minute signal high from the anchor bar, tracked until the pullback starts (short: lowest low) |
| First pullback | First bar whose low enters [AVWAP − 0.25 σ, AVWAP + 0.5 σ]; fails on a close < AVWAP − 1 σ or a low < anchor low | First closed signal bar after confirmation whose low enters [AVWAP − `TouchLowerSigma` × σ, AVWAP + `TouchUpperSigma` × σ] (short mirror); fails on a close < AVWAP − 1 σ or any low < the anchor low. Only the first pullback per anchor |
| Trigger | Confirmed fractal HL (second PRICEACTION instance); buy-stop = HL confirming bar high + 1 tick | Same: confirmed fractal (strength 3) `EPivotLabel.HL` with price > anchor low inside that pullback; buy-stop `AV02LE` = confirming bar high + 1 tick (short: LH, sell-stop `AV02SE` = confirming bar low − 1 tick). Re-sent on every closed Data1 bar while pending. If both sides trigger on the same bar, the long is evaluated first |
| Window | 09:45–15:00 ET, RTH bars | RTH signal bars, `EntryStartHHMM` 945 to `EntryEndHHMM` 1500, plus `NoEntryMinutesBeforeFlat` 25 and the flat-by cutoff; roll-window days, tier-1 `EventBlackout` and the news window block entries |
| Sides | Long and short (§5a) | Long and short: `Side` enum `ESide { Both, LongOnly, ShortOnly }`, default `Both`; short side marked `SHORT SIDE UNCONFIRMED` |
| Initial stop | Farther of HL − 1 tick and AVWAP − 1 σ, floored | Same, with `StopSigmaLong/Short` 1.0, widened to `optionalCostFloor(1)` resolved once at startup behind `m_floorResolved` (#230) |
| Target | Half at the impulse high, runner on the AVWAP trail (EX-04) | Embedded GX: `TargetMode = ImpulseHigh` → `ScaleOutThenRunner`, 50% at the frozen impulse extreme (`AV02LT1` / `AV02ST1`), runner on the EX-04 AVWAP trail (`ETrailMode.BarExtreme` fed by `GxTrailLow` / `GxTrailHigh`, `ETrailStart.AfterT1`); T1 already passed → T1 skipped, whole position trails (`ETrailStart.Immediately`, `AV02 Info: T1-SKIPPED`); `TargetMode = Trail` → no fixed target, `ETrailStart.AtTrigger`, `RMultiple` 1.0 |
| Trailing start (Trail mode) | +1 R on the closed bar's **close** (rev 1.9) | Shared `_GenericExit` `ETrailStart.AtTrigger`: closed bar close ≥ entry + 1 R (short: close ≤ entry − 1 R) starts the trail |
| Invalidation | Close below the anchor low before T1 | Coded via `GxInvalidate`: 15-minute close below the anchor low (short: above the anchor high) before the trail is on; AVWAP-loss close (long: close < AVWAP − `TrailOffsetTicks` ticks; short mirror) after the trail activates |
| Session exit | Flat at 15:45 ET bar | GX `SessionExit = FlatBy`, `FlatByHHMM` from `FlatHHMM` 1545 (early-close aware); no overnight |
| Trades per day | `TradesPerDay` enum | `TradesPerDay` enum `ETradesPerDay { OnePerInstrument, OnePerSide, Unlimited }`, default `OnePerInstrument`; one trade per anchor |
| News / events / adds | Blackout, `NewsExitMinutes`, `AddMode` | Tier-1 `EventBlackout` blocks entries; `NewsExitMinutes` input (default 0 = off) passed to GX; `AddMode` enum `EAddMode { None, OnNewPullback }`, default `None`, with `MaxAdds`, `AddContracts`, `AddMinRLong/Short`, `AddStopMode`; adds armed with `portfolioArmAdd`, and `onAddFill` closes the old segment R |
| `ExitMode` | — | Removed (with `Gate`), as in PS-01 and VW-01 |
| Sizing | #159 ThreeCap | `sizerNeeds(...)` in `StartCalc`; `proposeSize(a.Side, a.Trigger, a.Structural, a.Widened)` while the entry stop is pending; q < 1 → `SKIP risk-budget` at Info and the anchor's attempt is used |
| Rule inputs | §8 typed inputs and §8.2 Long/Short pairs | 36 `[Input]`s (plus inherited `TraceLevel`), including the Long/Short pairs; each documented in header §17 |
| Event tags | `logSignal("AV02", …)` | Coded on armed HL/LH triggers and side-off skips; ctx carries the P2 AVWAP, SMA and 50% retracement shadows |

## 3. Engines
| Need | Engine / member |
|---|---|
| Impulse anchor (confirmed low that starts a ≥ 3 ATR leg) | PRICEACTION on Data1 with `PriceActionConfig.pivotMode = EPivotMode.AtrZigZag`, `atrMultiple = ImpulseAtr` (3.0), engine `atrLength` 20. A zigzag low is confirmed only when price has rallied ≥ 3 × ATR from it, which is the impulse definition (Cat. §2.2 "significant swing … usable from the confirmation bar") |
| AVWAP from the anchor + σ | M-AVWAP `AvwapEvents = EAvwapAnchor.SwingLow` (long) / `SwingHigh` (short); `_Avwap.Value`, `Sigma`, `Band(k)`, `UsableFrom`, `Direction`; `AvwapLimits.maxAgeSessions = 5` (**PROPOSED**); `placebos = EAvwapPlacebo.P2` for the control |
| HL trigger | Second PRICEACTION instance on Data1, `pivotMode = EPivotMode.Fractal`, strength per Futures preset (fractal N = 3 on 15m, Cat. §2.1), via `ExtraPriceAction` with role `"hl"` |
| Session, news, roll, cost floor, sizing, journal | As PS-02 §3 |

**VERIFY before coding (Coder):** `AvwapLimits.backfillBars` is documented as "PRICEACTION strength + 1" (fractal pivots). A zigzag low can confirm many bars after its extreme. Confirm that `_AvwapManager` back-fills from the extreme bar for `EPivotMode.AtrZigZag` pivots. If it does not, compute the anchor AVWAP in the strategy from a price-volume ring starting at the pivot's `extremeBar` (the AVWAP is computed from the anchor bar forward but used only from confirmation; Cat. §2.2), and keep M-AVWAP only for its P2 twin.

## 4. Entry rules (long shown; the short side from a confirmed swing high is written out in §5a)
1. **Anchor:** the newest confirmed zigzag pivot low (impulse ≥ 3 × ATR). The anchor AVWAP is usable from `UsableFrom` (confirmation). A newer confirmed zigzag low replaces it (`replaceSameType`). Anchors are invalidated at a roll.
2. **Impulse high** H = the highest high from the anchor bar up to the current bar, tracked until the pullback starts.
3. **First pullback:** after confirmation, the first bar whose low enters the touch zone [AVWAP − `TouchLowerSigma` × σ, AVWAP + 0.5 σ] (default lower edge 0.25 σ; Cat. AV-02 rule line). Only the first such pullback per anchor is traded. The pullback fails, and the anchor is done, if a 15m close < AVWAP − 1 σ or any low < the anchor low occurs before a trigger.
4. **Trigger:** within that pullback, a fractal pivot low (role `"hl"`) confirmed with `EPivotLabel.HL` and price > anchor low. Buy-stop `AV02LE` = confirming bar high + 1 tick.
5. **Order life:** re-sent each bar until filled, the pullback fails (step 3), or the entry cut-off. **PROPOSED – owner to confirm.**
6. **Window:** entries 09:45–15:00 ET on RTH bars (last 15m bar close 15:00; **PROPOSED – owner to confirm** 15:00 rather than 15:30 so a 15m trade has room); not on roll-window days, `EventBlackout` bars or early-close days after the cut-off. Anchors may come from earlier sessions (multi-session anchors, reset at rolls; Page).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | min(HL − 1 tick, AVWAP − 1 σ at the trigger bar) for a long, i.e. the **farther** of the two. Floored at the cost floor from the planned entry (ES 14, NQ 19, CL 15 ticks). **Max:** none (rev 1.8: the old "widened risk > 1% equity → skip" is superseded; the #159 shared sizer measures qR on the widened stop and skips only when q = 0, §6). **Rev 1.8, cost floor:** `optionalCostFloor(1)` (#230): a symbol with no cost row logs one startup `Warning` and keeps the stop unchanged. Frozen at entry. | Cat. AV-02; Cat. §2.1 |
| **Targets** | `TargetMode = ImpulseHigh` (primary): T1 = impulse high H (frozen at the trigger), limit `AV02LT1`. q ≥ 2: ⌊q/2⌋ at T1, runner trailed. q = 1: `SingleLotMode` (default ExitAtT1). If the fill is already at or above H, T1 is skipped and the whole position trails, with the Info line `AV02 Info: T1-SKIPPED …` (Prog §7.2a, **Owner-approved 2026-11-11 09:52 ET**: *"Yes, trail the whole position, log an info message."*). `TargetMode = Trail` (sweep): no fixed target; whole position trailed. | Cat. AV-02 ("the impulse high (b usually ≥ 1), then trail EX-04"; sweep {impulse high, trail}). Half-and-trail reading **PROPOSED – owner to confirm** |
| **Break-even** | None specified; not added. | Cat. AV-02 |
| **Trailing (EX-04 on the impulse AVWAP)** | Activation: after T1 fills (ImpulseHigh) or once a closed bar's **close** ≥ entry + 1 R (Trail mode, **PROPOSED**). This is shared `_GenericExit` `ETrailStart.AtTrigger` (`TrailStartUnit` `RMultiple`, `TrailStartValue` 1.0; GX spec §4.4: long close ≥ entry + d). **Rev 1.9:** earlier revisions said "+1 R" without naming the price; Ettienne approved on 2026-12-26 that the spec follows the close-based GX rule, as VW-01 did on 2026-12-25, so shared `_GenericExit` stays unchanged. Rule: stop = max(stop, anchor AVWAP − 2 ticks) each closed bar (one-way), and exit at market on the first 15m close < AVWAP − 2 ticks. | Cat. EX-04 |
| **Time stop / max hold** | Intraday arm: flat at the close of the 15:45 ET bar (`FlatHHMM` = 1545 on 15m bars, so the `MarketNextBar` exit fills at 15:45, before 15:55). Early close: last bar ending ≥ 5 min before the close. No overnight. | Cat. §2.1; **PROPOSED** bar-alignment |
| **Invalidation** | Before T1: a 15m close below the anchor low → market exit (the impulse origin is gone). **PROPOSED – owner to confirm** (usually at or beyond the stop, so rarely binding). After the trail activates: the AVWAP-loss close. | Cat. AV-02 "fails when"; EX-04 |
| **Adds** | `AddMode` (`EAddMode`, default **None**: the catalogue and the notes do not add; Shannon not available). With `OnNewPullback`: a new confirmed 15m HL that holds above the impulse AVWAP + 0.25σ (buy-stop above it) while the position is open and the last close is ≥ average entry + `AddMinR` × R (the current 1R, re-based on each add fill: Prog §7.7, PR #118 §3a, owner-approved 22:35 ET); `AddContracts` 1 per add, at most `MaxAdds` (2); the stop for the whole position is raised per `AddStopMode` (default `RaiseToAddLow` = that HL − 1 tick, one-way). Adds join the runner. An add that fails the open-risk check is skipped (`SKIP add-risk`). Chart only until M-PORT supports adds (Prog §7.7). **Rev 1.8:** M-PORT add legs are built (#227); adds need MM `AddPolicy = AllowWithinCap` (default `Refuse`). **Owner-approved 2026-11-10 22:06 ET** | Prog §7.7 |
| **Re-entry** | One trade per anchor. A new trade needs a new confirmed anchor. Trades per day are set by `TradesPerDay` (`ETradesPerDay`, **Owner-approved 2026-11-11 09:52 ET**, answer 6: *"Make it an input setting using an enum"*): `OnePerInstrument` (the first fill of either side ends the day), `OnePerSide` (at most one long and one short per day), `Unlimited` (only the one-per-anchor rule). Default `OnePerInstrument` (**Owner-approved 2026-11-11 10:08 ET** (Ettienne: *"1. Yes   2. Yes   3. Yes   4. Yes"*), answer 2). Always one open position at a time. | Cat. AV-02 "first pullback" |
| **News** | Entry blackout: no entry while `EventBlackout` (−2/+10 min, tier-1). **News exit:** `NewsExitMinutes` (int minutes; default 0 = off, **PROPOSED – owner to confirm** the default). When > 0, at the last bar close before release − N (rule `0 < MinutesTo(EEventTier.T1) < N + bar minutes`, Prog §7.6) the strategy flattens with `AV02LX`, reason `NEWS`, stops arming entries until release + 10 min, and the setup's attempt is used. When ≤ 0, an open trade holds through the release with its stop. | Owner 2026-11-10; Cat. §2.1; Prog §7.6 |
| **Holiday / roll** | Prog §7.6. A roll invalidates all anchors (M-AVWAP); no entries on the roll-window day. | Manual §4.7 |
| **Orders and fills** | Buy-stop entry; stop `AV02LS`; T1 `AV02LT1`; market exits `AV02LX`. Magnifier 1m; stop-first. | Prog §4, §7.1 |
| **MM interaction** | Prog §7.5; arm every bar the stop is pending. `PortfolioFamily = "AV"`. | |
| **Same-bar precedence** | MM force-close → stop → T1 → news exit → FlatBy → anchor-low invalidation → AVWAP-loss close → trail update. | Prog §7.4 |

### 5a. Short side, rule by rule (from a confirmed swing high)
Source status: the catalogue states "short mirrors from a confirmed swing high" without short numbers; Shannon is not available (Prog §11 item 5). The numeric short rules below are **PROPOSED (mirror; source long-only)**, same numbers as the long. Owner-approved add mechanics keep their meaning, mirrored. Conventions: Prog §7.9. `side = −1` in every log line.
**Short side unconfirmed** (**Owner-approved 2026-11-11 09:52 ET**, answer 3: *"Accept them for now and we can clarify them using testing - note that in the signals that testing needs to confirm the short side trades."*): these own-mirror short rules are accepted for now. The implemented signal must say so in its header and short branch, and testing must confirm the short trades (Prog §7.9 item 11; §10 and §12 below).

| Item | Short rule |
|---|---|
| Anchor | The newest confirmed zigzag pivot **high** with a down impulse ≥ 3 × ATR; its AVWAP usable from confirmation; a newer confirmed zigzag high replaces it; invalidated at a roll. Long and short anchors are tracked independently (one of each may exist). |
| Impulse low | L = the **lowest low** from the anchor bar to the current bar, tracked until the pullback starts. |
| First pullback | The first bar whose **high** enters the zone **[AVWAP − 0.5 σ, AVWAP + `TouchLowerSigma` × σ]** (`TouchLowerSigma` is the far-side edge: below AVWAP for longs, **above** for shorts; default 0.25 σ). Fails, anchor done, on a 15m close **> AVWAP + 1 σ** or any **high > the anchor high** before a trigger. |
| Trigger and entry | A fractal pivot **high** (role `"lh"`) confirmed with **`EPivotLabel.LH`** and price **< anchor high**; **sell-stop** `AV02SE` = confirming bar **low − 1 tick**. Order life and window (09:45–15:00 ET) as the long. |
| Initial stop | **max(LH + 1 tick, AVWAP + 1 σ)** at the trigger bar, i.e. the farther of the two, widened **upward** to entry + cost floor; frozen (rev 1.8: the shared sizer resizes on the widened stop; the old "> 1% equity → skip" is superseded). `AV02SS`. |
| Targets | `ImpulseHigh` mode, short: T1 = impulse **low** L (frozen at the trigger), buy-to-cover limit `AV02ST1`, ⌊q/2⌋, runner trailed. If entry ≤ L at the fill, T1 is skipped and the whole position trails, with the Info line `AV02 Info: T1-SKIPPED …` (Prog §7.2a, **Owner-approved 2026-11-11 09:52 ET**: *"Yes, trail the whole position, log an info message."*). The member keeps its name `ImpulseHigh` (= "the impulse extreme"). `Trail` mode as the long. |
| Break-even | None. |
| Trailing (EX-04) | After T1, or once a closed bar's **close ≤ entry − 1 R** (Trail mode): shared `_GenericExit` `ETrailStart.AtTrigger` (GX spec §4.4: short close ≤ entry − d). **Rev 1.9:** earlier revisions said the bar's low; Ettienne approved on 2026-12-26 the close-based GX rule, so shared `_GenericExit` stays unchanged. stop = **min(stop, anchor AVWAP + 2 ticks)** each closed bar, capped one tick above the last close; market exit on the first 15m close **> AVWAP + 2 ticks**. |
| Invalidation | Before T1: a 15m close **above the anchor high** → `AV02SX`. After the trail activates: the AVWAP-reclaim close above. |
| Adds (`OnNewPullback`) | A new confirmed 15m **LH** that holds **below AVWAP − 0.25 σ** (sell-stop below it) while last close **≤ average entry − `AddMinR` × R**; whole-position stop **lowered** to that **LH + 1 tick**, never raised; R re-base with `side = −1`; `AV02SA1`, `AV02SA2`. |
| Re-entry | One trade per anchor; trades per day per `TradesPerDay` (§5 Re-entry), counted across both sides for `OnePerInstrument`. |
| Time / session / news / holiday / roll | Side-blind; exits `AV02SX`. |
| MFE / MAE / risk %, reports | Prog §7.9 items 2 and 8. |
| Short-specific notes | A swing-high anchor after a sell-off is often followed by fast short-covering rallies through AVWAP; the 1 σ far-side stop and the "high > anchor high" fail rule bound this. |

## 6. Sizing, risk and M-PORT
**Rev 1.8: rewritten to the code on `main` and to the shared rules after #226 / #227.** Sizing is the #159 shared three-cap sizer (Prog §7.8.1), on the chart and in Portfolio Trader alike. The earlier text (`Contracts` = 2 fixed, "future %-risk sizing") is superseded (Prog §7.8.3).
- **Inputs (code names):** `SizingMode` (`ESizingMode { ThreeCap, FixedContracts }`, default `ThreeCap`), `AllocationPct` (0 = class default: 0.5 futures, 0.3 stocks / ETFs), `RiskPct` (default 0.01, range (0, 1]; PS-02 names the same sizer input `RiskFractionPct`), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics mode only), `AdvDataStream` (0 = not set). Passed with `sizerNeeds(SizerInputs.Of(...))` as the first statement of `StartCalc`.
- **Size:** `q = proposeSize(side, entry, stop)` = min(qA, qR, qV) on the cost-floor-widened stop. `AdvDataStream` names the separate daily series for ADV20; 0, a missing series, a series that is not 1-day, or Data1 stops `ThreeCap` at StartCalc with a `SIZE Error`. All caps use floor.
- **Zero:** q < 1 skips the entry (the sizer's rate-limited `size 0 (<cap>)` line) and ends the day (`m_done = true`). There is no separate 1%-equity skip (Prog §7.8.1 item 5, D-10 decision D13).
- **Mechanics mode:** `SizingMode = FixedContracts` trades `FixedContracts` with no caps.
- **Arming / M-PORT:** **rev 1.9:** the PR #239 rebuild calls `proposeSize(a.Side, a.Trigger, a.Structural, a.Widened)` while the entry stop is pending and re-sends the resting entry stop on every closed Data1 bar; `proposeSize` arms M-PORT through `portfolioArm`. AV-02 overrides `PortfolioFamily` = `"AV"`. `_PortfolioRiskManager` has four inputs (`TotalRiskCapPct` 0.1, `TieBreakSeed` 1, `AddPolicy` default `Refuse`, `ClusterCapPct` 0 = profile; #227); its default sizing is `MinOfProposed` = min(armed q, book size, book allocation) since #226 (Ettienne 2026-12-17). **Rev 1.9:** the PR #239 rebuild codes `AddMode = OnNewPullback` adds (default `None`), armed with `portfolioArmAdd`; they need the MM `AddPolicy = AllowWithinCap` (default `Refuse`; #227, Prog §7.7); the §5 "Chart only until M-PORT supports adds" text is superseded.

## 7. Session, news, holiday and roll handling
Prog §7.6.

## 8. Native inputs (header §17)
### 8.0 Inputs in the code on `main` (rev 1.9)
**Rev 1.9:** after PR #239 (`93dda951`, merged into `main` as `187dc61` on 2026-12-26), `sandbox/_AV_02_ImpulseOriginAVWAP.Strategy.CS` on `main` has 36 `[Input]`s (plus the inherited base `TraceLevel`), each documented in header §17. The rev 1.8 table of the catalogue port's 9 inputs (`Gate`, `ExitMode` and the sizer / `NoEntryMinutesBeforeFlat` inputs) is superseded.

The rebuilt inputs, in declaration order: `Side` (enum `ESide { Both, LongOnly, ShortOnly }`), `ImpulseAtrLong/Short`, `TouchLowerSigmaLong/Short`, `TouchUpperSigmaLong/Short`, `TargetMode` (enum `ETargetMode { ImpulseHigh, Trail }`), `StopSigmaLong/Short`, `TrailOffsetTicksLong/Short`, `AddMode` (enum `EAddMode`), `MaxAdds`, `AddContracts`, `AddMinRLong/Short`, `AddStopMode`, `TradesPerDay` (enum `ETradesPerDay`), `AnchorMaxAgeSessions`, `SingleLotMode`, `EntryStartHHMM`, `EntryEndHHMM`, `FlatHHMM`, `NewsExitMinutes`, `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream`, `ControlArm`, `AcceptancePolicy`, `MaxSingleTradeNetProfitPct`, `OutlierRemovalPct`, `NoEntryMinutesBeforeFlat`.

These are the §8 rule inputs and §8.2 Long/Short pairs below, which the port had only as hard-coded values. The tables below remain the spec's input definitions; percent inputs are fractions from 0 to 1.

### 8.1 Target inputs (spec rev 1.7)
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide` | Both | — | enum | Fixed | Direction |
| `ImpulseAtr` | double | 3.0 | × ATR(20) anchor TF | fixed | Fixed (Cat.) | Zigzag reversal size = impulse |
| `TouchLowerSigma` | double | 0.25 | σ below AVWAP | {0.25, 0.50} | Tuned | Lower edge of the touch zone |
| `TouchUpperSigma` | double | 0.5 | σ above AVWAP | fixed | Fixed (Cat. rule line) | Upper edge |
| `TargetMode` | enum `ETargetMode { ImpulseHigh, Trail }` | ImpulseHigh | — | enum | Tuned | Target arm |
| `StopSigma` | double | 1.0 | σ | fixed | Fixed | AVWAP − kσ stop leg |
| `TrailOffsetTicks` | int | 2 | ticks | fixed | Fixed (EX-04) | Trail offset |
| `AddMode` | enum `EAddMode { None, OnNewPullback }` | None | — | enum | Fixed per registration | Allow adds (Prog §7.7) |
| `MaxAdds` / `AddContracts` / `AddMinR` | int / int / double | 2 / 1 / 1.0 | adds / contracts / R | 0–4 / 1–5 / 0.5–3 | Fixed (**PROPOSED**) | Add limits and the in-profit gate |
| `AddStopMode` | enum `EAddStopMode { RaiseToAddLow, KeepCurrent }` | RaiseToAddLow | — | enum | Fixed | Stop handling on an add fill |
| `TradesPerDay` | enum `ETradesPerDay { OnePerInstrument, OnePerSide, Unlimited }` | OnePerInstrument (owner-approved 2026-11-11 10:08 ET) | — | enum | Fixed per registration | Daily trade cap (**Owner-approved 2026-11-11 09:52 ET**) |
| `AnchorMaxAgeSessions` | int | 5 | sessions | 1–10 | Fixed (**PROPOSED**) | Anchor expiry |
| `EntryStartHHMM` 945, `EntryEndHHMM` 1500, `FlatHHMM` 1545, `SingleLotMode`, `NewsExitMinutes` 0, `RiskFractionPct`, `ControlArm`, `AcceptancePolicy`, `MaxSingleTradeNetProfitPct`, `OutlierRemovalPct` | as PS-02 §8 | | | | | |

Batch-1 sweep = `TouchLowerSigma` {0.25, 0.5} × `TargetMode` {ImpulseHigh, Trail} = 4. The catalogue's third axis (anchor TF {15m, 60m}) becomes the separately registered 60m swing arm (Page), so the catalogue total of 8 is preserved across the two arms. The reading of the catalogue's "±0.25σ / ±0.5σ" sweep as the zone's lower edge is **PROPOSED – owner to confirm**.

### 8.1 Variants (true variations, all selectable via Inputs; default = primary)

A variant is an alternative rule, not a different value of a swept number (Prog §3 rules 8–9). Every variant below is a native `[Input]`. A true on/off switch is a `bool`. Every multi-value choice is a **typed C# enum** declared below, with named members only: no integer codes, no strings. The default is always the primary rule, and it is set in the constructor, never by member order. Enum `[Input]`s are already used by compiled repo studies (`_CustomSignal.TraceLevel` and others, Prog §3 rule 9). Whether the chart and Portfolio Trader optimizers can sweep an enum input is **not yet verified**; Coder checks it on the MiniPC (Prog §9). Inputs marked *sweep axis* are also part of the registered sweep. Controls (`ControlArm`) and the offline evaluator setting (`AcceptancePolicy`) are not trading variants and are not listed.

| Variant | Input | Type | Values | Default (primary) | What it changes | Source |
|---|---|---|---|---|---|---|
| Target structure | `TargetMode` | enum `ETargetMode` | `ImpulseHigh`, `Trail` | `ImpulseHigh` | *Sweep axis.* ImpulseHigh = half at the impulse high, runner on the AVWAP trail; Trail = no fixed target, trail activates at +1 R on the closed bar's close (rev 1.9) | Cat. AV-02 |
| Adds | `AddMode` (with `MaxAdds`, `AddContracts`, `AddMinR`, `AddStopMode`) | enum `EAddMode`; int; int; double; enum `EAddStopMode` | `None`, `OnNewPullback`; 0–4; ≥ 1; R; `RaiseToAddLow`, `KeepCurrent` | `None` / 2 / 1 / 1.0 / `RaiseToAddLow` | Adds to a winner on the spec's own trigger; raises the whole-position stop | Prog §7.7; owner 22:06 ET |
| Single-contract handling | `SingleLotMode` | enum `ESingleLotMode` | `ExitAtT1`, `RunnerOnly` | `ExitAtT1` | When q = 1: exit at T1, or hold the single contract as a runner | Owner 2026-11-10; Prog §7.2 |
| Daily trade cap | `TradesPerDay` | enum `ETradesPerDay` | `OnePerInstrument`, `OnePerSide`, `Unlimited` | `OnePerInstrument` (owner-approved 2026-11-11 10:08 ET) | How many fills per instrument per day, across or per side | **Owner-approved 2026-11-11 09:52 ET** |

**Enum declarations** (nested `public enum` types in the strategy class; the input property uses the enum type, e.g. `[Input] public EStopMode StopMode { get; set; }`):

```csharp
// Shared enums (Prog §3 rule 9), declared identically in every batch-1 file:
// ESide, ESingleLotMode, EControlArm, EAcceptancePolicy
public enum EAddMode { None, OnNewPullback }              // default None (source does not add)
public enum EAddStopMode { RaiseToAddLow, KeepCurrent }     // default RaiseToAddLow
public enum ETargetMode { ImpulseHigh, Trail }       // default ImpulseHigh
public enum ETradesPerDay { OnePerInstrument, OnePerSide, Unlimited } // default OnePerInstrument (owner-approved 2026-11-11 10:08 ET)
```

**Future variants (not built in batch 1, no input yet):** (1) the **60m/daily swing arm** (Page build item 4; §10), a separate registration, proposed `Arm` of type `public enum EArm { Intraday15m, Swing60m }` (default Intraday15m); (2) the **DV-12 blind-limit touch arm** (Dale), later. The numeric touch-edge sweep (`TouchLowerSigma`) stays a parameter.

### 8.2 Long / Short input pairs (**Owner-approved 2026-11-11 09:52 ET**, answer 4: *"Get their own values."*; Prog §7.9 item 12)
Each input below is replaced by a Long/Short pair. Wherever §4, §5, §5a, §8 or §8.1 name the single input, longs read the `…Long` member and shorts the `…Short` member. Short defaults equal the long defaults at first (**PROPOSED**), so the first run is symmetric; sweeps run per side (Prog §7.9 item 12, optimizer note). Inputs not listed stay single (side-blind).
| Single input (replaced) | Pair | Type | Default long / short | Range |
|---|---|---|---|---|
| `ImpulseAtr` | `ImpulseAtrLong` / `ImpulseAtrShort` | double | 3.0 / 3.0 | as the single input it replaces |
| `TouchLowerSigma` | `TouchLowerSigmaLong` / `TouchLowerSigmaShort` | double | 0.25 / 0.25 | as the single input it replaces |
| `TouchUpperSigma` | `TouchUpperSigmaLong` / `TouchUpperSigmaShort` | double | 0.5 / 0.5 | as the single input it replaces |
| `StopSigma` | `StopSigmaLong` / `StopSigmaShort` | double | 1.0 / 1.0 | as the single input it replaces |
| `TrailOffsetTicks` | `TrailOffsetTicksLong` / `TrailOffsetTicksShort` | int | 2 / 2 | as the single input it replaces |
| `AddMinR` | `AddMinRLong` / `AddMinRShort` | double | 1.0 / 1.0 | as the single input it replaces |

## 9. Logging
Prefix `AV-02`. `AV-02 ANCHOR tag(<_Avwap.Tag>) low() extremeTime() usable() atr()`; `AV-02 PULLBACK t() low() avwap() sigma()`; `AV-02 FAIL reason(close<avwap-1s|below-anchor)`. Skip reasons: `no-anchor`, `pullback-failed`, `no-hl`, `event-blackout`, `roll-window`, `risk-budget`, `after-cutoff`, `daily-limit`. `logSignal("AV02", …)` on every trigger, ctx with the P2 AVWAP, the SMA(bars since anchor) and the 50% retracement price of anchor→H.


**Rev 1.9, code on `main`:** the PR #239 rebuild logs with prefix `AV-02`: `CFG` (`AV-02 CFG v(spec04-rev1.8)`), `ANCHOR`, `PULLBACK`, `FAIL`, `Info: SKIP <reason>`, `T1`, `TRAIL`, `ADD`, `AVWAP-LOSS`, `INVALIDATION`, `NEWS-EXIT` and `EXIT`, plus `AV02 Info: T1-SKIPPED` and `logSignal("AV02", …)` with the P2 AVWAP, SMA and 50% retracement shadows. On a symbol with no cost row it logs one startup `Warning` and keeps running; with no 15-minute signal series it logs one `Warning` and takes no trades.
## 10. Test plan
- Windows and costs: Prog §4–5; validation ends 31 Dec 2024 (fixed cut 2025-01-01, Prog §5.1, owner-approved). G0-a, G0-b. G0-d applies to the AVWAP level arm (Cat. §2.6 "AV level arms").
- **Controls (Cat. AV-02):** K-FL-anchor (AVWAP anchored at a random bar 20–60 bars before confirmation); K-SMA (SMA of length = bars since anchor); **50% retracement benchmark**: the identical HL rule with the touch zone at the 50% retracement of anchor → H (Tickfloor). Also M-AVWAP P2 (volume-shuffled) as a logged shadow. **Kill:** not better than the 50% retracement (Cat.); also the K-FL/K-SMA comparisons (Cat. §0: each AVWAP idea must beat a fake anchor and a plain SMA).
- **Later swing arm (separate registration, not batch 1):** Data1 60m, anchors from 60m zigzag lows (3 × ATR60), HL on 60m, overnight holding with AV-01's swing rules (max hold, roll flatten, weekend), K-FL-anchor at ±0.5 ATR20d. Needs owner sign-off before coding.
- **Short-side confirmation (Prog §7.9 item 11, owner-approved 09:52 ET):** the smoke run must produce short fills; review the first 20 short trades (or all if fewer) bar by bar against §5a (setup, trigger, order type and price, stop, T1, trail, exit reason); record `short-confirmed(<date>, n=<k>)` in the run sheet before any development read.

## 11. Acceptance criteria
Prog §6 + the AV-02 kill. `catalogue-default`.

## 12. Implementation checklist
**Rev 1.9 status:** PR #239 (`93dda951`, merged into `main` as `187dc61` on 2026-12-26) completed the full-spec rebuild (decision 3 of 2026-11-22), with `tests/Av02Tests/` 160/160 and the native MultiCharts .NET64 smoke runs on EttienneMiniPC (see "Current code on `main`"). The boxes below are ticked for the rebuilt code; the §10 test plan, controls and acceptance gates, and the 20-trade short review, are still to be run.

- [x] VERIFY M-AVWAP back-fill with zigzag pivots (§3); choose M-AVWAP or a local accumulator; record the choice in the CFG line.
- [x] Two PRICEACTION instances: zigzag (anchor) and fractal (HL, role `"hl"`).
- [x] Pullback state machine per anchor; trigger; stop/target/trail; 15m flatten alignment.
- [x] Control shadows (P2, SMA, 50% retracement) in the event log.
- [x] Off-MC tests: anchor replacement, first-pullback-only, failure conditions, trail monotonicity.
- [x] `NewsExitMinutes` input and rule (Prog §7.6; PS-02 §12), with off-MC tests for the window edge (`MinutesTo` = N + B is not reached, N + B − ε is).
- [x] Native compile + smoke.
- [x] Header and short-branch comment `// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)` until the 20-trade short review is recorded.
- [x] Long/Short input pairs per §8.2 (short defaults = long defaults); `T1-SKIPPED` rule and Info line (Prog §7.2a) where the spec has a T1.

## 13. Header mapping
Trigger: after a confirmed ≥ 3 ATR impulse from a 15m low, the first pullback into AVWAP − 0.25 σ … AVWAP + 0.5 σ that prints a confirmed HL above the anchor low → buy-stop above the HL bar. Management: stop at the farther of HL − 1 tick and AVWAP − 1 σ (floored); half off at the impulse high; runner trailed at AVWAP − 2 ticks. Exit: stop, T1, a 15m close below AVWAP − 2 ticks after T1, a close below the anchor low, or flat at 15:45 ET.

## 14. Open questions for Ettienne
1. Single 15m stream for the intraday arm.
2. Touch-zone sweep read as the lower edge {0.25 σ, 0.5 σ}, upper edge fixed at 0.5 σ.
3. Impulse high then trail = half at H, runner on the AVWAP trail; Trail arm activates at +1 R on the closed bar's close (rev 1.9).
4. Entry cut-off 15:00 ET and flatten at the 15:45 bar; anchor expiry 5 sessions; one trade per day.
5. Anchor-low invalidation before T1.
6. Prog §10 batch-wide items.
7. ~~**Short side (rev 1.6, §5a):** accept the PROPOSED swing-high mirror with identical numbers (3 × ATR impulse, touch zone with the 0.25 σ edge above AVWAP, 1 σ stop, anchor-high invalidation)?~~ **Owner-approved 2026-11-11 09:52 ET**: accepted for now; testing must confirm the short trades.
8. ~~One trade per instrument per day across both sides (a long and a short anchor can both be live on one day)? PROPOSED: yes, the first fill uses the day.~~ **Owner-approved 2026-11-11 09:52 ET**: typed-enum input `TradesPerDay`, default `OnePerInstrument` (**Owner-approved 2026-11-11 10:08 ET** (Ettienne: *"1. Yes   2. Yes   3. Yes   4. Yes"*)).
9. ~~**Rev 1.8, full-spec rebuild still pending:** the code on `main` is the catalogue port. Should Coder rebuild AV-02 to this spec (decision 3 of 2026-11-22, `specs/batch1-full-spec-plan.md`), as PS-02 was rebuilt, or keep the port for now? Until then the code differs from the target on: long only (no short side), no confirmed fractal HL trigger (the pullback bar's own high is the buy-stop), no first-pullback-only rule, no close < AVWAP − 1 σ failure, no 09:45–15:00 entry window, a full exit at the impulse high (no half-and-runner, no AVWAP trail), no anchor-low invalidation exit, anchor max age 10 sessions (engine default) instead of 5, no `TradesPerDay` input, no adds, no rule inputs or Long/Short pairs, and no news handling (§ "Current code").~~ **Rev 1.9: resolved by PR #239** (`93dda951`, merged into `main` as `187dc61` on 2026-12-26), which rebuilt AV-02 to this spec (long and short, zigzag anchor with the AVWAP from the extreme bar, first-pullback-only with the close < AVWAP − 1 σ failure, 09:45–15:00 entry window, confirmed fractal HL/LH trigger, half at the impulse extreme with the AVWAP runner trail and Trail mode, anchor invalidation and AVWAP-loss exits, `AnchorMaxAgeSessions` 5, `TradesPerDay`, adds, rule inputs and Long/Short pairs, news handling).
10. ~~Cost floor on a symbol with no cost row~~ **Resolved (Ettienne, 2026-12-20):** all signals log one startup `Warning` and keep running with stops unchanged; AV-02 uses `optionalCostFloor(1)` since #230.
11. ~~**Trailing-start trigger price (rev 1.9):** in `TargetMode = Trail`, §5a said the closed bar's low (short: low ≤ entry − 1 R) and §5 said "+1 R" without naming the price, while shared `_GenericExit` `ETrailStart.AtTrigger` uses the closed bar's close.~~ **Aligned (Ettienne, 2026-12-26):** AV-02 follows the close-based GX rule (long: close ≥ entry + 1 R; short: close ≤ entry − 1 R); `_GenericExit` stays unchanged.

## 15. Sources
Cat. AV-02 (+ DV-12), §0 item 3, §2.1, §2.2, §2.6, EX-04; Shannon, *Maximum Trading Gains with Anchored VWAP* (practitioner, via Cat. v1 AV family prior); final-synthesis (Tickfloor 50% retracement benchmark via R1); engines manual §4.7 (M-AVWAP), §4.8 (PRICEACTION), §5.23; Strategy-planning Page (item 4).
