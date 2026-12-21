# PS-01 · Accepted balance break → first-pullback higher low (ABB-HL) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Percent input defaults in §8 are fractions, as in PS-02 §8.

**Rev 1.7 (draft), Monday 21 Dec 2026 (CT)** — aligned with `origin/main` @ `47e07d0` (after #226, #227, #229 and #230) so Coder can review the spec against the code, in the style of PS-02 spec 01 rev 1.10 / 1.11. `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS` on `main` is still the engines-manual **Example 26 port** (ported 2026-11-15, with later shared fixes), **not** the full-spec rebuild that Ettienne confirmed on 2026-11-22 (`specs/batch1-full-spec-plan.md`, decision 3; only PS-02 has been rebuilt, #172). This revision keeps the approved target rules (§§1–13) and records what the code does today in the new **Current code** section after §2, in the §6 sizing rewrite, the §8 code-input table and the §14 code-gap items. Changes: §2 data layout (code: Data1 1-minute + Data2 5-minute, plus the daily series for `ThreeCap`); §3 engines (code uses PRICEACTION on Data2 and hard-coded config values); §5 / §5a stop rows (cost floor through `optionalCostFloor(1)`, #230; the old 1%-equity skip is superseded by the shared sizer); §6 rewritten for the #159 shared three-cap sizer, `AdvDataStream` and the M-PORT `MinOfProposed` default (#226); §8 code inputs (10 `[Input]`s) and the spec inputs that are not inputs yet; §9 logging as coded; §12 checklist status; §14 new items on the code gaps and the resolved no-cost-row rule (Ettienne 2026-12-20). Docs only.

**Rev 1.6 (draft), 11 Nov 2026 (EST)** — owner short-side answers applied (Ettienne 2026-11-11 09:52 ET: *"1. Yes, flag it and don't trade it.  2. Yes, and big-winner rule applies to it.  3. Accept them for now and we can clarify them using testing - note that in the signals that testing needs to confirm the short side trades. 4. Get their own values.  5. Yes, trail the whole position, log an info message.  6. Make it an input setting using an enum  7. Yes keep it the same - we might have to change it later on for the short side so make a note of that."*): Long/Short input pairs (§8.2); T1-SKIPPED rule (Prog §7.2a); losing-side rule (Prog §6 item 12).

**Rev 1.5 (draft), 11 Nov 2026 (EST)** — short side written out rule by rule in new §5a (Ettienne 2026-11-11 09:36 ET: *"Please review the strategies thoroughly and make sure that where shorts are involved, we have clarity around handling the short scenario's."*); conventions in Prog §7.9. No owner-approved rule changed in meaning.

**Rev 1.4 (draft), 10 Nov 2026 (EST)** — §8.1 Variants added: every true variation is selectable via Inputs, default = primary (owner, 20:31 ET). Multi-value inputs are typed C# enums, not ints or strings (owner, 20:34 ET; Prog §3 rules 8–9).

**Rev 1.3 (draft), 10 Nov 2026 (EST)** — Kindle checks of Keller B1 Ch 3.3 and Keller B4 §2.4/§8.4 applied (Kindle locations; quotes read from page images, may differ slightly). The stop now goes through the balance POC; the target is a scale-out at 1 W with a runner. Rev 1.1: costs, 2 contracts, news exit, holdout. Batch 1, build order #2. Shared rules: [00-programme-overview.md](00-programme-overview.md) (*Prog §x*). Sibling: [01-ps-02-balance-break-close.md](01-ps-02-balance-break-close.md) (*PS-02 spec*). Catalogue: § PS-01. Target file: `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS`, class `_PS_01_BalanceBreakPullback`. Stage: sandbox. Acceptance policy: `catalogue-default`.

## 1. Purpose and edge (with sources)
- **Mechanism.** Same trapped participants as PS-02. Waiting for the first pullback that holds above the old edge and prints a higher low lets the market show that the old balance edge has become support (Cat. PS-01). Keller B1 card 3.3: "escape is not entry; accept or retest." Keller B4 §8.3: "every behaviour that performs well waits."
- **Keller B1 Ch 3.3 "The Balance-Break Setup" (Kindle Loc ~951–959): PS-01 = Keller entry (b), the retest.** Quote: "price returning to the broken edge/POC edge, holding it as new support/resistance, entered there with a tighter stop through the balance POC". Targets: "a measured objective (balance width projected) and/or the next composite HVN". Failed break: accepted back inside value means "the setup inverts". The rest of Keller's acceptance checklist is in PS-02 §1. Checked, not specified in Keller B1: closes, buffer, order life, break-even.
  - Keller says the entry is made *at* the held edge. The catalogue's confirmed 5m HL above the hold zone is the "holding it" evidence and stays the primary trigger. A resting limit at the edge is a possible future variant.
- **Keller B4 §2.4 / §8.4 Rule 4 (FX/crypto, not futures):** "scale at one range width. Run the remainder", against "the nearest destination" (steps 7–8; Rule 2, levels are destinations). This applies to PS-01's exits (§5).
- **Evidence.** Family **C (+)** (Keller B4 §2.4 base rates on FX/crypto; Telonics: real levels are run through +3.7 to +11.6 pp more often than fakes). **The setup itself is untested.** Final-synthesis Spec 1 notes the pullback entry alone looks random in the literature (breakout-pullback 52.1% vs 51.7%, Krueger via R4), so the edge must be carried by the acceptance gate. That is exactly what the PS-02 comparison tests.
- **Question this host answers:** does waiting for the HL add net R over the PS-02 acceptance-close entry on the **same** break events (final-synthesis §6.6 rung L3)?

## 2. Instruments and timeframes
@ES, then @NQ; CL/GC later (Cat. PS-01); 6E after M8/M9. Data1 = @ES 5-minute, dxFeed continuous unadjusted, 24h Globex template (Example 26). Composite from n completed Own RTH sessions. 1-minute trigger: **not** in the primary. The catalogue allows "1m/5m HL"; Example 26 uses 5m PRICEACTION pivots; final-synthesis Spec 1's 1m BOS trigger is a later registered ablation. Warm-up and roll warm-up as PS-02.

## Current code on `main` (rev 1.7, checked on `origin/main` @ `47e07d0`)
The file on `main` is `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS` (class `_PS_01_BalanceBreakPullback`, base `_VolumeProfileFuturesBase`), the engines-manual Example 26 port of 2026-11-15 with later shared fixes (rolls `Table`, shared sizer #159 / T-SR2, `NoEntryMinutesBeforeFlat`, cost floor #216, #230). It is **not** the full-spec version of this spec: the 2026-11-22 decision 3 (Confirmed by Ettienne, `specs/batch1-full-spec-plan.md`) asks for the full-spec rebuild, and only PS-02 has been rebuilt (#172). The sections below (§§1–13) stay the **target** rules; this section and the "rev 1.7" notes say what the code does today. Coder's job on hand-off is a spec review against this code, then any code change the review or Ettienne asks for.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| Data | §2: Data1 = 5-minute | Header §8: Data1 = 1-minute, Data2 = 5-minute. The break / acceptance, hold-zone and HL logic run on closed Data2 bars (`takeNative()`); the position block, BE and exits run on closed Data1 bars. `ThreeCap` needs the daily series on `AdvDataStream` (§6), which is then Data3 |
| Composite / balance / V | n, 0.6, V from completed sessions | `Ps01Config`: `n = 3`, `balanceOverlap = 0.6`, `ValueMigrationScore(1, Cfg.n, 0.10, 20, false)`; Own RTH re-applied in `StartCalc` |
| Acceptance | `AcceptCloses` (input) consecutive closes beyond edge + δ, δ = max(2 ticks, 0.10 × ATR5) | `acceptCloses = 2`; δ = `deltaTicks` 2 × tick, a **fixed 2 ticks** (no ATR5 term) |
| Optional acceptance flow check | `AcceptFlowCheck`, off | Not coded |
| Hold zone | 0.25 W back inside the edge | `holdW = 0.25`, same rule |
| Trigger | First layer-0 HL (short LH) confirmed after acceptance; buy-stop 1 tick above the confirming bar | Same: PRICEACTION on Data2 (`PriceActionConfig.dataStream = 2`), `NewPivotLow` / `LastLow(0)` with `EPivotLabel.HL` (short `NewPivotHigh` / `EPivotLabel.LH`); `journalArm` on the trigger |
| Order life | Re-sent until fill, cancel or 14:30; newer HL replaces the trigger | A newer HL / LH overwrites the trigger and stop. The buy-stop / sell-stop is sent from the 5-minute logic on each new closed Data2 bar while the trigger is set. `m_resting` (`RestingEntry`) is stepped in `sandboxBook()` but `m_resting.On` is never set `true` and `m_restPx` / `m_restBuy` are never set, so the shared resend path never resends PS-01's entry (§14 item 7) |
| Initial stop | `BalancePoc`: comp.poc − `StopBufferTicks` (primary); `HlPivot` variant | Always the HL pivot − 1 tick (short LH + 1 tick), i.e. the catalogue / Example 26 stop; no POC stop |
| Cost floor | M7 profile floor | `optionalCostFloor(1)` on the trigger-to-stop distance (#230): a symbol with no cost row logs one startup `Warning` and the stop stays unchanged; a cost row keeps its floor |
| Break-even | +1 R → entry | Same: closed Data1 bar high ≥ entry + `m_entryRisk` (short: low ≤ entry − risk) moves the stop to entry |
| Targets | Scale ⌊q/2⌋ at 1.0 W, runner to the nearest destination, EX-05 trail | Single full exit: limit `PS01LT` / `PS01ST` at VAH + 1.0 W / VAL − 1.0 W, `OrderExit.FromAll`; no scale-out, no runner, no trail. `ExitMode` (`EGxPreset`) is applied only through `honorExit()` if it were called; the file never calls it and never calls `exitPlan` (local `sendExits()`) |
| Failed-break exit | `FailCloses` 1 close back inside | Same: closed Data2 close < VAH − δ (short > VAL + δ) → `PS01LX` / `PS01SX` |
| Flat | 15:55 ET, early close − 5 min | `mustFlatten()` or `flatByEarlyCloseDue(-1)` |
| Entry cut-off | As PS-02 | `NoEntryMinutesBeforeFlat` 25 in `hostGate` |
| One attempt per day | Yes | `m_done`; `rollOn(1)` ends the day; `sandboxBook()` marks the day done after a fill |
| News / events | Blackout −2/+10, `NewsExitMinutes` | No `EventConfig` / `EventBlackout` / `NewsExitMinutes` in the file |
| Side filter | `Side` enum `ESide` | `Side` enum `ETradeSide { Long = 0, Short = 1, Both = 2 }` (shared sandbox enum) |
| Extra inputs | — | `Gate` (`EEntryGate`, default `Off`; optional shared entry gate, journals allowed / blocked) and `ExitMode` (`EGxPreset`, default `Off`, no effect in this file) |
| Rule inputs | §8 typed inputs and §8.2 Long/Short pairs | None: the rule values are the fixed `Ps01Config` fields |
| Sizing | #159 ThreeCap | `sizerNeeds(...)` first in `StartCalc`; `proposeSize(m_side, m_trigger, m_stop)` on every bar the stop entry is pending; q < 1 → skip and day done |
| Header drift | — | Header §2, §4 and §22 say "GX is not built" / "not in this build" and §4 says "Size stays 1 contract"; GX is on `main` and the file sizes through the shared sizer |

## 3. Engines
As PS-02 §3, minus the entropy veto (PS-01 has none) and M-DAILY. Plus PRICEACTION used for the **entry** (layer-0 confirmed pivot low labelled `EPivotLabel.HL`, Futures preset, `dataStream = 1`). PS-01 shares PS-02's break/acceptance detector: same composite, δ, V, window and acceptance counter, so both specs produce the identical event cohort for a given n and acceptance count.

## 4. Entry rules (long shown; the short side, with LH pivots, is written out in §5a)
1. **Daily setup:** `IsBalanced(1, n, 0.6)` at the prior close; W > 0; **V ≥ +1 for longs (≤ −1 for shorts): the value-migration alignment filter, default** (Cat. PS-01; Keller B4 §8.4 Rule 4 and steps 7–8; existing `ValueMigrationScore`).
2. **Break and acceptance:** between 09:45 and 14:30 ET, `AcceptCloses` consecutive closed 5m bars with close > comp.vah + δ, δ = max(2 ticks, 0.10 × ATR5). This sets `side = +1` and records the acceptance time. The count and δ stay **PROPOSED** (Keller gives qualitative criteria only; checked: not specified in Keller B1 Ch 3.3). The optional `AcceptFlowCheck` (developing POC ≥ comp.poc and ≥ 25% of RTH volume beyond the edge, off by default) is shared with PS-02 §4 step 4, so both hosts keep the same cohort.
3. **Hold zone:** hold = comp.vah − 0.25 × W. If any later 5m bar's **low** < hold before entry, the setup is cancelled (`SKIP pullback-too-deep`), as in Example 26.
4. **Trigger:** after acceptance, the first PRICEACTION layer-0 pivot low that is confirmed on this bar (`NewPivotLow`) with `label == EPivotLabel.HL`. Planned entry = that confirming bar's high + 1 tick. Send a buy-stop `PS01LE`.
5. **Order life (PROPOSED – owner to confirm):** the buy-stop is re-sent on every closed bar until it fills, the setup is cancelled (step 3), or the bar time passes 14:30 ET. If a newer HL is confirmed before fill (still above hold), it replaces the trigger and stop (Example 26 behaviour). The catalogue does not state an expiry; final-synthesis Spec 1 uses "valid for 2 bars" for its 1m trigger.
6. **Not on:** a roll-window day, during `EventBlackout`, or after the day's single attempt is used.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | `StopMode = BalancePoc` (**primary**, per Keller B1 Ch 3.3: "tighter stop through the balance POC"): stop = comp.poc − `StopBufferTicks` (1, **PROPOSED**; checked: not specified in Keller B1). Variant `StopMode = HlPivot` (Cat. PS-01 / Example 26): HL pivot − 1 tick, kept as a registered comparison because it is the catalogue host's stop. **Minimum:** the cost floor from the planned entry (ES 14 ticks, NQ 19, CL 15, 6E 18; widened by M7). **Maximum:** none (rev 1.7: the old "widened risk > 1% equity skips the trade" rule is superseded; the #159 shared sizer measures qR on the widened stop and skips only when q = 0, §6). **Rev 1.7, code on `main`:** the Example 26 port always uses the HL pivot − 1 tick stop, widened to `optionalCostFloor(1)` ticks (#230: a symbol with no cost row logs one startup `Warning` and keeps the stop unchanged). The POC stop is usually wider than the HL stop, so more trades may hit the risk-budget skip; that count is reported. | Keller B1 Ch 3.3; Cat. PS-01; Example 26; Cat. §2.1 |
| **Targets** | `TargetMode = BalanceWidth` (primary): **T1 = comp.vah + 1.0 × W** for ⌊q/2⌋ contracts (`PS01LT1`; Keller 3.3 measured objective). The **runner** gets a limit at the **nearest destination** beyond T1 (`RunnerTarget = NearestDestination`; `TrailOnly` drops the limit): the nearer of the next composite HVN low edge (Keller 3.3 "next composite HVN") and the nearest naked POC (Keller B4 Rule 2), minus 2 ticks (offset **PROPOSED**), order `PS01LT`. If neither exists, the runner has no limit. After T1 the runner is also trailed (EX-05, Prog §7.3) until the destination, the stop or the flatten. q = 1: `SingleLotMode = ExitAtT1` (owner-accepted). Sweep variants kept: `NextHvn` (whole position at the next composite HVN − 2 ticks, EX-01) and `TrailEx05` (no fixed target). | Keller B1 Ch 3.3; Keller B4 §2.4, §8.4 Rule 4 and steps 7–8; Cat. PS-01 sweep |
| **Scale-out** | At T1, ⌊q/2⌋ off (test size 2 → 1 + 1); the runner as above. This replaces rev 1.1's single full exit at 1 W, which Keller B4 §2.4 says "truncates the part of the distribution that pays for the failures". **Registration change, **Owner-approved 2026-11-10 20:31 ET** (Ettienne: *"These changes are fine"*):** the catalogue's PS-01 primary was a full exit at 1 W; the POC stop and the scale-out with a runner are now the primary. | Keller B4 §2.4; Prog §7.2 |
| **Break-even** | When a closed bar's high ≥ entry + 1 R (R = \|entry − widened stop\|), stop → entry + 0 ticks from the next bar. Offset 0 is the catalogue's "break-even"; **PROPOSED – owner to confirm** offset 0 (checked: not specified in Keller B1 Ch 3.3). | Cat. PS-01; Example 26 |
| **Trailing** | Runner only, after T1: EX-05, candidate = latest confirmed 5m HL after entry − 1 tick, one-way (Prog §7.3); Keller 3.3 trend day: "trail, don't fade your own position". `TrailEx05` variant: the same trail on the whole position from the fill. | Keller B1 Ch 3.3; Cat. PS-01 sweep; EX-05 |
| **Time stop / max hold** | Intraday. FlatBy 15:55 ET; early close: close − 5 min. No overnight or weekend holds. | Cat. §2.1 |
| **Invalidation: failed-break exit** | `FailCloses` (1, the catalogue value) closed 5m bar(s) with close < comp.vah − δ → `PS01LX` market next bar, reason `INVALIDATION`. Keller: accepted back inside value means "the setup inverts". Applies from the fill, before and after T1. The opposite-edge reversal is a **future variant**. | Cat. PS-01; EX-10; Keller B1 Ch 3.3 |
| **Adds** | None. No add input: this is a single break/retest or first-test setup, so adds are not natural here (Prog §7.7, rev 1.5). | Prog §7.7 |
| **Re-entry after a stop** | None: one attempt per day per instrument. | Example 26 |
| **News** | Entry blackout: no entry while `EventBlackout` (−2/+10 min, tier-1). **News exit:** `NewsExitMinutes` (int minutes; default 0 = off, **PROPOSED – owner to confirm** the default). When > 0, at the last bar close before release − N (rule `0 < MinutesTo(EEventTier.T1) < N + bar minutes`, Prog §7.6) the strategy flattens with `PS01LX`, reason `NEWS`, stops arming entries until release + 10 min, and the setup's attempt is used. When ≤ 0, an open trade holds through the release with its stop. | Owner 2026-11-10; Cat. §2.1; Prog §7.6 | 
| **Holiday / roll** | As PS-02 §5: early-close cut-off (**PROPOSED**); no entry on roll-window days; composite rebuilt after a splice. A working buy-stop is cancelled (not re-sent) once the news window is reached. | Prog §7.6 |
| **Orders and fills** | Entry buy-stop (fills at the trigger + MC slippage, or at the open if the bar gaps through). Stop `PS01LS`, T1 limit `PS01LT1` and runner destination limit `PS01LT` (trade-through), market exits `PS01LX`. Re-sent every bar. Magnifier 1m; stop-first on unresolved bars. | Prog §4, §7.1 |
| **MM interaction** | As PS-02 §5. The entry is a pending stop, so `sizeForRisk`/`portfolioArm` is called on **every bar** the stop is pending (manual §5.23: the base clears `pm.side` on bars where you did not arm). | Prog §7.5 |
| **Same-bar precedence** | MM force-close → stop → target → news exit → FlatBy/early close → invalidation (close-based) → BE update for next bar. If the invalidation close and the BE trigger happen on one bar, the invalidation exit wins. | Prog §7.4 |

### 5a. Short side, rule by rule
Short values come from the `…Short` inputs (§8.2). Source status: as PS-02 §5a, the short is a **sourced mirror** of the two-sided catalogue/Keller B4 rule with the same numbers; Keller B1 Ch 3.3's retest entry is written long-side, so its short reading is the mirror. Conventions: Prog §7.9. `side = −1` in every log line.
| Item | Short rule |
|---|---|
| Daily setup | Same balance tests; **V ≤ −1**. |
| Break and acceptance | `AcceptCloses` consecutive closed 5m bars with close **< comp.val − δ** (09:45–14:30 ET) → `side = −1`. Optional `AcceptFlowCheck` mirrored (dev POC ≤ comp.poc, ≥ 25% (`VolBeyondPct` 0.25) of RTH volume below comp.val), shared with PS-02 §5a. |
| Hold zone | hold = **comp.val + 0.25 × W**. Any later 5m bar's **high > hold** before entry cancels the setup (`SKIP pullback-too-deep`). |
| Trigger | After acceptance, the first layer-0 pivot **high** confirmed on this bar (`NewPivotHigh`) with **`label == EPivotLabel.LH`**. Planned entry = that confirming bar's **low − 1 tick**: a **sell-stop** `PS01SE` (below the market; fills on the trade down to it, or at the open on a gap down). |
| Order life | As the long; a newer confirmed LH (still below hold) replaces the trigger and stop. |
| Initial stop | `BalancePoc` (primary): **comp.poc + `StopBufferTicks`**. `HlPivot` variant: the trigger **LH pivot + 1 tick** (the member name stays `HlPivot`; for a short it means the trigger pivot). Floored **upward** to entry + cost floor; the shared sizer resizes on the widened stop (rev 1.7; the old "> 1% equity → skip" is superseded). `PS01SS`. |
| Targets | T1 = **comp.val − 1.0 × W**, buy-to-cover limit `PS01ST1`, ⌊q/2⌋. Runner limit `PS01ST` at the nearer, below T1, of the next composite HVN's **high** edge and the nearest naked POC, **+ 2 ticks**. `NextHvn` variant: whole position at the next composite HVN below + 2 ticks (its high edge). |
| Break-even | When a closed bar's **low ≤ entry − 1 R**, stop → **entry − 0 ticks** from the next bar (never raised). |
| Trailing | Runner after T1 (or whole position in `TrailEx05`): latest confirmed 5m **LH** after entry **+ 1 tick**, stop = **min(stop, candidate)**, capped one tick above the last close. |
| Failed-break exit | `FailCloses` closed 5m bar(s) with close **> comp.val + δ** → `PS01SX`, `INVALIDATION`, from the fill. |
| News / holiday / roll / session | Side-blind (Prog §7.9 item 6). A working **sell-stop** is cancelled once the news window is reached. |
| Adds / re-entry | None; one attempt per instrument per day for both sides together. |
| MFE / MAE / risk %, reports | Prog §7.9 items 2 and 8 (MAE at bar highs; long / short / combined tables; K-DR by side). |
| Short-specific notes | Intraday only. A pullback after a downside break is often a sharp short-covering rally; the hold zone (0.25 W back inside) bounds it the same way. |

## 6. Sizing, risk and M-PORT
**Rev 1.7: rewritten to the code on `main` and to the shared rules after #226 / #227.** Sizing is the #159 shared three-cap sizer (Prog §7.8.1), on the chart and in Portfolio Trader alike. The earlier text (`Contracts` = 2 fixed, "future %-risk sizing") is superseded (Prog §7.8.3).
- **Inputs (code names):** `SizingMode` (`ESizingMode { ThreeCap, FixedContracts }`, default `ThreeCap`), `AllocationPct` (0 = class default: 0.5 futures, 0.3 stocks / ETFs), `RiskPct` (default 0.01, range (0, 1]; PS-02 names the same sizer input `RiskFractionPct`), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics mode only), `AdvDataStream` (0 = not set). Passed with `sizerNeeds(SizerInputs.Of(...))` as the first statement of `StartCalc`.
- **Size:** `q = proposeSize(side, entry, stop)` = min(qA, qR, qV). PS-01 passes the already cost-floor-widened stop as the third argument (no separate widened-stop argument). qA uses the futures overnight maintenance margin row for the trade direction; qR = ⌊equity × `RiskPct` / (|entry − stop| × BigPointValue)⌋; qV = ⌊`MaxAdvPct` × ADV20⌋ from the separate daily series named by `AdvDataStream` (Data3 on the Data1 1-minute + Data2 5-minute layout). All caps use floor. `AdvDataStream` 0, a missing series, a series that is not 1-day, or Data1 stops `ThreeCap` at StartCalc with a `SIZE Error`.
- **Zero:** q < 1 skips the entry (the sizer's rate-limited `size 0 (<cap>)` line, plus `PS-01 <date> skip: stop <n> ticks, sizer q 0`) and ends the day. There is no separate 1%-equity skip (the §5 "widened risk > 1% equity skips" text is superseded, Prog §7.8.1 item 5, D-10 decision D13).
- **Mechanics mode:** `SizingMode = FixedContracts` trades `FixedContracts` with no caps (mechanics tests only).
- **Arming / M-PORT:** `proposeSize` calls `portfolioArm` on every bar the stop entry is pending. PS-01 does not override `PortfolioFamily` (base default ""). `_PortfolioRiskManager` has four inputs (`TotalRiskCapPct` 0.1, `TieBreakSeed` 1, `AddPolicy` default `Refuse`, `ClusterCapPct` 0 = profile; #227); its default sizing is `MinOfProposed` = min(armed q, book size, book allocation) since #226 (Ettienne 2026-12-17), so it can lower but never raise the armed q. PS-01 never adds, so `AddPolicy` and `portfolioArmAdd` do not apply.
- **Target rebuild:** the full-spec rebuild keeps this sizer; the §5 split (⌊q/2⌋ at T1) uses the filled q.

## 7. Session, news, holiday and roll handling
As PS-02 §7 and Prog §7.6.

## 8. Native inputs (header §17)

### 8.0 Inputs in the code on `main` (rev 1.7)
The 10 `[Input]`s of `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS` on `main`, in declaration order (plus the inherited base `TraceLevel`):

| # | Input | Type | Default | Notes |
|---|---|---|---|---|
| 1 | `Gate` | enum `EEntryGate { Off, ValueMigration, Balance, DayType, Noise, Trend, Compression, ThreeFamily, FitRegime }` | `Off` | Optional shared entry gate; `Off` changes nothing. Not a spec 02 input |
| 2 | `ExitMode` | enum `EGxPreset` | `Off` | GX R-multiple preset; no effect in this file (no `honorExit()` / `exitPlan` call) |
| 3 | `Side` | enum `ETradeSide { Long, Short, Both }` | `Both` | Direction filter (the spec's `ESide`) |
| 4 | `SizingMode` | enum `ESizingMode { ThreeCap, FixedContracts }` | `ThreeCap` | Shared sizer mode (§6) |
| 5 | `AllocationPct` | double | 0 (= class default) | Fraction of equity, 0 to 1 |
| 6 | `RiskPct` | double | 0.01 | Fraction of equity (0.01 = 1%) |
| 7 | `MaxAdvPct` | double | 0.2 | Fraction of ADV20 |
| 8 | `FixedContracts` | int | 2 | Mechanics mode only |
| 9 | `AdvDataStream` | int | 0 (= not set) | Daily series for ADV20; required in `ThreeCap` |
| 10 | `NoEntryMinutesBeforeFlat` | int | 25 | Minutes before the date-aware flat-by cutoff with no new entries |

None of the §8 rule inputs below (`CompositeSessions`, `AcceptCloses`, `TargetMode`, `StopMode`, `StopBufferTicks`, `RunnerTarget`, `DestOffsetTicks`, `FailCloses`, `AcceptFlowCheck`, `VolBeyondPct`, `HoldW`, `BreakEvenR`, the Long/Short pairs, `NewsExitMinutes`, `ControlArm`, `AcceptancePolicy`, …) exists in the code yet; the rule values are the fixed `Ps01Config` fields (`n` 3, `deltaTicks` 2, `acceptCloses` 2, `holdW` 0.25, `targetW` 1.0, `balanceOverlap` 0.6, 09:45 / 14:30 / 15:55). The tables below are the **target** inputs for the full-spec rebuild. There is no `Contracts` input: the old `Contracts` 2 row is replaced by the sizer inputs.

### 8.1 Target inputs (spec rev 1.6)
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide` | Both | — | enum | Fixed | Direction filter |
| `CompositeSessions` | int | 3 | sessions | {3, 5} (else Error) | Tuned | n of the balance composite |
| `AcceptCloses` | int | 2 | 5m closes | {1, 2, 3} | Tuned | Acceptance before the pullback is watched |
| `TargetMode` | enum `ETargetMode { BalanceWidth, NextHvn, TrailEx05 }` | BalanceWidth | — | enum | Tuned | Target variant (sweep) |
| `TargetW` | double | 1.0 | × W | fixed | Fixed (Keller B4 §8.4) | T1 distance |
| `StopMode` | enum `EStopMode { BalancePoc, HlPivot }` | BalancePoc | — | enum | Fixed per registration | Keller retest stop vs catalogue HL stop |
| `StopBufferTicks` | int | 1 | ticks | 0–4 | Fixed (**PROPOSED**) | Distance through the POC |
| `RunnerTarget` | enum `ERunnerTarget { TrailOnly, NearestDestination }` | NearestDestination | — | enum | Fixed per registration | Runner limit at the nearest destination, or trail only (BalanceWidth mode) |
| `DestOffsetTicks` | int | 2 | ticks | 0–8 | Fixed (**PROPOSED**) | Runner limit before the destination |
| `FailCloses` | int | 1 | 5m closes | 1–3 | Fixed (Cat. PS-01) | Failed-break exit |
| `AcceptFlowCheck` / `VolBeyondPct` | bool / double | false / 0.25 | — / fraction (0.25 = 25%) | as PS-02 | Fixed (ablation) | Shared with PS-02 |
| `HoldW` | double | 0.25 | × W | fixed | Fixed | Depth the pullback may reach below the edge |
| `BreakEvenR` | double | 1.0 | R | fixed (0 = off is a new trial) | Fixed | BE trigger |
| `BalanceOverlapPct`, `DeltaMinTicks`, `EntryStartHHMM` 945, `EntryEndHHMM` 1430, `FlatHHMM` 1555, `NewsExitMinutes` 0, `RiskFractionPct` 0.01, `ControlArm`, `AcceptancePolicy`, `MaxSingleTradeNetProfitPct` 0.1, `OutlierRemovalPct` 0.01 | as PS-02 §8 | | | | | |

Registered sweep = 2 × 3 × 3 = 18 configs (Cat. PS-01). Primary frozen: n = 3, acceptance 2, BalanceWidth (now scale + runner), `StopMode` BalancePoc. The `HlPivot` stop runs as one extra pre-registered comparison on the primary cell only (it is not multiplied into the sweep).

### 8.1 Variants (true variations, all selectable via Inputs; default = primary)

A variant is an alternative rule, not a different value of a swept number (Prog §3 rules 8–9). Every variant below is a native `[Input]`. A true on/off switch is a `bool`. Every multi-value choice is a **typed C# enum** declared below, with named members only: no integer codes, no strings. The default is always the primary rule, and it is set in the constructor, never by member order. Enum `[Input]`s are already used by compiled repo studies (`_CustomSignal.TraceLevel` and others, Prog §3 rule 9). Whether the chart and Portfolio Trader optimizers can sweep an enum input is **not yet verified**; Coder checks it on the MiniPC (Prog §9). Inputs marked *sweep axis* are also part of the registered sweep. Controls (`ControlArm`) and the offline evaluator setting (`AcceptancePolicy`) are not trading variants and are not listed.

| Variant | Input | Type | Values | Default (primary) | What it changes | Source |
|---|---|---|---|---|---|---|
| Stop placement | `StopMode` | enum `EStopMode` | `BalancePoc`, `HlPivot` | `BalancePoc` (owner-approved 20:31 ET) | HlPivot = HL pivot − 1 tick (catalogue / Example 26) instead of comp.poc − `StopBufferTicks` | Keller B1 Ch 3.3; Cat. PS-01 |
| Target structure | `TargetMode` | enum `ETargetMode` | `BalanceWidth`, `NextHvn`, `TrailEx05` | `BalanceWidth` (half at 1 W + runner, owner-approved) | *Sweep axis.* NextHvn = whole position at the next composite HVN − 2 ticks; TrailEx05 = no fixed target, EX-05 trail from the fill | Cat. PS-01 sweep; EX-01; EX-05 |
| Runner limit | `RunnerTarget` | enum `ERunnerTarget` | `TrailOnly`, `NearestDestination` | `NearestDestination` | Same input name as PS-02, but a different default: in BalanceWidth mode the runner keeps or drops the destination limit; the trail always applies | Keller B1 Ch 3.3; Keller B4 §8.4 |
| Acceptance flow check | `AcceptFlowCheck` (threshold `VolBeyondPct`) | bool | true / false | false | As PS-02 §8.1 (shared cohort) | Keller B1 Ch 3.3 |
| Single-contract handling | `SingleLotMode` | enum `ESingleLotMode` | `ExitAtT1`, `RunnerOnly` | `ExitAtT1` | When q = 1: exit at T1, or hold the single contract as a runner | Owner 2026-11-10; Prog §7.2 |

**Enum declarations** (nested `public enum` types in the strategy class; the input property uses the enum type, e.g. `[Input] public EStopMode StopMode { get; set; }`):

```csharp
// Shared enums (Prog §3 rule 9), declared identically in every batch-1 file:
// ESide, ESingleLotMode, EControlArm, EAcceptancePolicy
public enum EStopMode { BalancePoc, HlPivot }          // default BalancePoc
public enum ETargetMode { BalanceWidth, NextHvn, TrailEx05 } // default BalanceWidth
public enum ERunnerTarget { TrailOnly, NearestDestination } // same declaration as PS-02; default NearestDestination here
```

**Future variants (not built in batch 1, no input yet):** (1) **opposite-edge reversal** after a failed break (Keller 3.3), proposed `FailedBreakReverse` (bool, default false); (2) Keller's resting **limit at the held edge** instead of the HL buy-stop, proposed `EntryMode` of type `public enum EEntryMode { HlBuyStop, EdgeLimit }` (default HlBuyStop); (3) Trader Oxygen YV-01 rules, not yet checked.

### 8.2 Long / Short input pairs (**Owner-approved 2026-11-11 09:52 ET**, answer 4: *"Get their own values."*; Prog §7.9 item 12)
Each input below is replaced by a Long/Short pair. Wherever §4, §5, §5a, §8 or §8.1 name the single input, longs read the `…Long` member and shorts the `…Short` member. Short defaults equal the long defaults at first (**PROPOSED**), so the first run is symmetric; sweeps run per side (Prog §7.9 item 12, optimizer note). Inputs not listed stay single (side-blind).
| Single input (replaced) | Pair | Type | Default long / short | Range |
|---|---|---|---|---|
| `AcceptCloses` | `AcceptClosesLong` / `AcceptClosesShort` | int | 2 / 2 | as the single input it replaces |
| `DeltaMinTicks` | `DeltaMinTicksLong` / `DeltaMinTicksShort` | int | 2 / 2 | as the single input it replaces |
| `HoldW` | `HoldWLong` / `HoldWShort` | double | 0.25 / 0.25 | as the single input it replaces |
| `StopBufferTicks` | `StopBufferTicksLong` / `StopBufferTicksShort` | int | 1 / 1 | as the single input it replaces |
| `TargetW` | `TargetWLong` / `TargetWShort` | double | 1.0 / 1.0 | as the single input it replaces |
| `DestOffsetTicks` | `DestOffsetTicksLong` / `DestOffsetTicksShort` | int | 2 / 2 | as the single input it replaces |
| `BreakEvenR` | `BreakEvenRLong` / `BreakEvenRShort` | double | 1.0 / 1.0 | as the single input it replaces |
| `FailCloses` | `FailClosesLong` / `FailClosesShort` | int | 1 / 1 | as the single input it replaces |
| `VolBeyondPct` | `VolBeyondPctLong` / `VolBeyondPctShort` | double | 0.25 / 0.25 | as the single input it replaces |

## 9. Logging
Prog §8, prefix `PS-01`. Setup fields: `W, vah, val, V, delta, acceptTime`; trigger fields `hlPrice, hlConfirmTime, trigger`. Exit lines carry R, MFE and MAE (Prog §8; Keller B4 §8.4 step 9). Skip reasons: as PS-02 plus `pullback-too-deep`, `trigger-expired`, `no-hl`.

**Rev 1.7, code on `main`:** the port journals `PS-01 <date> accepted above VAH|below VAL W= V=`, `journalArm("PS01LE"|"PS01SE", trigger, stop, target)`, `logSkip("setup failed", "the pullback did not hold: …")`, `logSkip("roll day", …)`, `PS-01 <date> skip: leg skew gate`, `PS-01 <date> skip: stop <n> ticks, sizer q 0`, the sizer's `size 0 (<cap>)`, `entry blocked: …` with `noteSkip("entry window (flat-by)")`, and gate lines. There is no `logSignal("PS01", …)` / `PS01-HL` event tag and no R / MFE / MAE exit line. `logSignal("PS01", …)` for every accepted break (taken or not) **and** a second tag `PS01-HL` for every armed trigger, so the event study can compare PS-01 vs PS-02 on identical events.

## 10. Test plan
- Windows, gates, costs, Holm family: as PS-02 §10.
- **Controls (Cat. PS-01):** K-FL (fake composite edges), K-RT, a no-acceptance version (enter at the first close beyond the edge), and PS-02's acceptance-close entry on the same events.
- **Kill (Cat. PS-01):** no lift over the PS-02 at-acceptance entry, or < 56% reach of 1.0 W net of slippage.
- Later registered ablations (not in batch 1): final-synthesis Spec 1's 1m BOS trigger, 25% volume-above-edge rule, delta-z ratification (OF-02, W-T only), A2-15 skew layer, EX-04 AVWAP trail (A2-03 primary arm on this host). One at a time.

## 11. Acceptance criteria
Prog §6 + the Cat. PS-01 kill. `catalogue-default`.

## 12. Implementation checklist
**Rev 1.7 status:** none of these items is done on `main`; the file is the Example 26 port (see "Current code on `main`"). The full-spec rebuild is still to be done (decision 3 of 2026-11-22).

- [ ] Reuse PS-02's daily setup and acceptance logic verbatim (copy, or a shared sandbox helper class with a unique name).
- [ ] Pending buy-stop life cycle (step 5) with re-arm every bar in PT.
- [ ] Stop per `StopMode` (comp.poc − buffer, or HL − 1 tick), floored; BE at +1 R; failed-break exit; FlatBy.
- [ ] Scale-out at T1 plus the runner destination (composite HVN / naked POC, `TrackNakedPoc = true`) and the EX-05 runner trail.
- [ ] `TargetMode` branches: BalanceWidth limit; NextHvn = first composite HVN above entry (F-HVN on the composite) − 2 ticks, skip if < 0.75 R away (EX-01 rule); TrailEx05.
- [ ] Off-MC tests: hold-zone cancel, trigger replacement, BE, invalidation precedence.
- [ ] `NewsExitMinutes` input and rule (Prog §7.6; PS-02 §12), with off-MC tests for the window edge (`MinutesTo` = N + B is not reached, N + B − ε is).
- [ ] Native compile and smoke run as PS-02.
- [ ] Long/Short input pairs per §8.2 (short defaults = long defaults); `T1-SKIPPED` rule and Info line (Prog §7.2a) where the spec has a T1.

## 13. Header mapping
Trigger: after a 2-close acceptance above the balanced composite (V ≥ +1), the first confirmed 5m HL that stays above VAH − 0.25 W → buy-stop 1 tick above the HL's confirming bar. Management: stop 1 tick through the balance POC (floored); BE at +1 R; half off at VAH + 1 W; runner to the next composite HVN or naked POC, trailed under new HLs. Exit: stop, targets, a 5m close back below VAH − δ, or flat 15:55 ET.

## 14. Open questions for Ettienne
1. Buy-stop life: valid until 14:30 ET with newer-HL replacement (Example 26), or a fixed 2-bar expiry (final-synthesis)?
2. Break-even offset 0 ticks (Keller: not stated).
3. ~~POC stop primary and scale-out with runner~~: owner-approved 2026-11-10 20:31 ET. Still open: POC stop buffer 1 tick; destination offset 2 ticks.
4. Prog §10 batch-wide items.
5. ~~**Short side (rev 1.5, §5a):** accept the mirrored short with identical numbers (hold 0.25 W, `StopBufferTicks` 1, BE at 1 R, `FailCloses` 1)? PROPOSED: yes, results split by side.~~ **Owner-approved 2026-11-11 09:52 ET**: separate Long/Short values (§8.2), short defaults = long defaults at first.
6. **Rev 1.7, full-spec rebuild still pending:** the code on `main` is the Example 26 port. Should Coder rebuild PS-01 to this spec (decision 3 of 2026-11-22, `specs/batch1-full-spec-plan.md`), as PS-02 was rebuilt, or keep the port for now? Until then the code differs from the target on: the POC stop (code: HL − 1 tick), the scale-out and runner (code: full exit at 1.0 W), δ (code: fixed 2 ticks), the rule inputs and Long/Short pairs (code: fixed `Ps01Config`), news handling, and the event tags (§ "Current code").
7. **Rev 1.7, code observation for Coder (PS-01 and OF-01):** PS-01 never sets `m_resting.On = true` and never sets `m_restPx` / `m_restBuy`, so `sandboxBook()` never returns `Resend`; the entry stop is re-sent only from the 5-minute path on each new closed Data2 bar. If a MultiCharts order must be re-sent on every Data1 bar to stay working, the buy-stop would be live on only one of the five 1-minute bars. Coder to check on the MiniPC (or confirm MC keeps an un-resent order working).
8. ~~Cost floor on a symbol with no cost row~~ **Resolved (Ettienne, 2026-12-20):** all signals log one startup `Warning` and keep running with stops unchanged; PS-01 uses `optionalCostFloor(1)` since #230.

## 15. Sources
Cat. PS-01, PS-02, EX-01, EX-05, EX-10, §2.1–2.3; Keller Book 1 Ch 3.3 (Kindle Loc ~951–959); Keller Book 4 §2.4 (Loc ~721–838), §8.3, §8.4 Rules 2 and 4, steps 7–9; final-synthesis Spec 1 and §6.6; engines manual §3.26 (Example 26), §4.8, §5.23; Strategy-planning Page.
