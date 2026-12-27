# PS-08 · IB extension with acceptance (narrow-IB tier) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1, `IbTierPct` 0.33 (the catalogue's "33rd percentile"). No 0–100 values and no /100 formulas. `StopInsideIbLong` / `StopInsideIbShort` and `TargetIbLong` / `TargetIbShort` are multiples of the IB range, not percentages.

**Rev 1.4 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.4 applies Coder's conditional-pass re-check of Rev 1.2 (`5ad2a53`) on Draft PR #252, which found every earlier finding (B1–B6, I1–I12, nits 1–10) resolved. R1: the pending `HL` stop keeps the `armed && !GxArmed` fill check first and calls `exitPlan` again on a pending resend whenever `q != m_restQty || !GxArmed` (`PS-01:1075`), so GX's planned exit quantity and the Portfolio Trader plan never diverge if `proposeSize` changes `q`; `hostGate` is still not called again on resends (§4 step 4, §5). R2: `GxMinutesToNews = minutesToNews()` before every `exitBar()`, through a private helper as in `PS-25:706,1062` / `PS-02:859,1173`, with `GxConfig.NewsExitMinutes = NewsExitMinutes`, so `NewsExitMinutes` (0–120) and the news entry gate stay live (§5). Wording polish from the same re-check: in `HL` mode, a back-inside 5-minute close after acceptance but before the HL stop is armed cancels that acceptance and allows a new acceptance (§4 step 4, §5). Ettienne's Rev 1.3 decision (MT-03 stays on `Close`) stays locked; 0 open questions remain. Coder needs no further re-check; Draft PR #252 is ready for Ettienne's go-ahead to mark it ready and merge. Docs only.

**Rev 1.3 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.3 locks the Rev 1.2 follow-up with Ettienne's approval of 2026-12-27 (answer to "Batch 3 follow-ups from Coder's review"): §14 item 7 keeps `_MT_03_CompositeValueGate` unchanged on `EntryMode = EPs08Entry.Close`, set in MT-03's constructor (one line, no new `[Input]`), rather than inheriting PS-08's new `HigherLow` default. Item 7 is marked **Locked by Ettienne (2026-12-27)**. The body is aligned with this choice; 0 open questions remain. Pending only Coder's quick re-check on Draft PR #252. Docs only.

**Rev 1.2, Sunday 27 Dec 2026 (CT).** Rev 1.2 folds in Coder's read-only technical review of Draft PR #252 (B1–B6, I1–I12 and nits 1–10, checked against the live code on this branch). For PS-08: `FinalTargetUnit = ETriggerUnit.Points` with `FinalTargetValue = |target − entry|` (B2); Long/Short pairs are named `XLong` / `XShort` (B4), and `ClosesNeeded` and `EntryValidBars` become pairs (I10); §12 lists the `SandboxCompile` updates (`flatBy` / `gx` → 136; the `Side` / `sideAllows(Side,` / entry-variable requirements of `:1350`) and keeps the own-entry `entryOpen()` pattern, which avoids colliding with MT-03's `hostGate(int side, out string why)` (B6); a new §14 item asks whether MT-03 stays on `Close` (I1; locked in Rev 1.3); `hostGate` timing and attempt consumption are defined (I2); the MT-03 header update is specified (I3); the `HL` pending stop-entry lifecycle is defined (I4); the EX-05 trail uses the PS-25 wiring (I5); `GxMinutesToNews` is set before `exitBar()` (I6); the `Close` market entry is named and entry variables stay in the checked set (I8); the off-MC layout follows PS-25 (I11); the roll gate is `IsRollWindow(day) || rollOn(1)` and IB widths are still recorded on roll-window days (I12); `barMinutes(1)` is a private helper (nit 1); enum inputs get explicit ranges (nit 4); `Cfg` may be dropped (nit 5); the back-inside cancel is `<=` / `>=` (nit 6); a fill gapping past the final target is noted (nit 7). Ettienne's six Rev 1.1 decisions stay locked; item 7 was new (locked in Rev 1.3). Docs only.

**Rev 1.1 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.1 locks all six §14 items with Ettienne's approval of 2026-12-27 ("Yes, the above looks good"): the higher-low entry as primary (`Close` = market on the 2nd close as the variant); the fixed 1.0 × IB target as primary, with the trail as the other cell; δ = 1 tick; entries end at the 15:30 ET cut-off; keep `[Input] public ETradeSide Side` for `_MT_03_CompositeValueGate`; rebuild `sandbox/_PS_08_NarrowIbBreak.Strategy.CS` in place, keeping the MT-03 hook. The body is aligned with these choices, and §14 now lists the locked decisions; 0 open questions remain. Pending Coder's technical review. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 3 spec for PS-08 (build-order row 11 on the *Strategy-planning phase* Page), written for Coder's technical review. Checked against `origin/main` @ `69fc5b1` (after PR #251 merged): `specs/trading-idea-catalogue.md` (PS-08 §3.1, merged A2-08 variant, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.24, `specs/strategies/07-ps-25-dvp-rail-continuation.md` rev 1.3 (format), `docs/engines-manual.md` §3.15 (example 15) and §3.17 (example 21, MT-03), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_EntryGates.Function.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_08_NarrowIbBreak.Strategy.CS`, `sandbox/_MT_03_CompositeValueGate.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `tests/SandboxCompile/Program.cs`). Every class, method, property and enum named below was read on that commit. Rules the sources did not settle were marked **PROPOSED** and listed in §14; rev 1.1 locks them with Ettienne's approval of 2026-12-27. Docs only.

## 1. Purpose and edge (with sources)
- **Mechanism.** A narrow IB means other-timeframe participants haven't committed. Accepted range extension means they have, and responsive IB-edge faders are offside (Cat. PS-08).
- **Source.** R1 S2/P3; Dalton IB (Cat. PS-08).
- **Evidence.** **B (0/+)** descriptive. The first IB break fails 34% of the time; Zarattini's noise-band ORB is decayed (C). Setup untested. Lit: Indep (descriptive).
- **Question this host answers:** does the narrow-IB tier add ≥ 0.05 R over the unconditional IB break (all IB widths) (Cat. PS-08 Kill)?
- **Frequency (est.):** 4–8 per month. **Fails when:** the C-period failure (failed C-period on 30% of days, R1).

## 2. Instruments and timeframes
- **Markets.** ES/NQ; 5m / 30m (Cat. PS-08). ES first.
- **Chart layout (sandbox port).** Data1 = @ES 1-minute, Data2 = @ES 5-minute, plus a separate **1-day** series named by `AdvDataStream`. `IbMinutes` = 60 (default, protected, not an input).
- **Signal stream.** Closed 5-minute Data2 bars, one evaluation per new closed 5-minute bar (the port's `takeNative()`).
- **GX `ExitMarket.BarMinutes`** = Data1 minutes (`barMinutes(1)`), not 5 (spec 07 rev 1.3, PR #250). `barMinutes(int ds)` is a private helper copied into each strategy, like `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1099`, not a base-class member.

## Current code on `main` (checked on `origin/main` @ `69fc5b1`)
`sandbox/_PS_08_NarrowIbBreak.Strategy.CS` (class `_PS_08_NarrowIbBreak`, base `_VolumeProfileFuturesBase`, 308 lines) is the 2026-11-15 port of engines-manual example 15 plus shared fixes. **`sandbox/_MT_03_CompositeValueGate.Strategy.CS` derives from it** (`public class _MT_03_CompositeValueGate : _PS_08_NarrowIbBreak`, `SizerInheritors2`, `tests/SandboxCompile/Program.cs:544`). MT-03 overrides `CalcBar`, `Create`, `StartCalc` and `protected override bool hostGate(int side, out string why)`, and its constructor sets `Side = ETradeSide.Both`.

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| IB tier | IB range ≤ 33rd percentile of the last 20 IBs (sweep {33rd, 50th}) | `maxPercentile = 0.33`, `lookback = 20`; `percentileRank` = fraction of stored widths ≤ today's; today's width stored after the test |
| Signal | 2 closed 5m bars beyond IB ± δ after 10:30 | 2 consecutive closed 5m closes beyond IB ± 1 tick |
| Entry | first 5m HL above IBH (primary, locked §14 item 1); market on the 2nd close (variant) | market on the 2nd close `PS08LE` / `PS08SE` |
| Stop | back inside the IB by 0.25 × IB range, floored | `edge − side × 0.25 × ib`, `optionalCostFloor(1)` |
| Target | fixed 1.0 × IB range beyond the IB (primary, locked §14 item 2); trail (other cell) | limit at `edge + side × 1.0 × ib` |
| Window end | 15:30 ET cut-off (locked, §14 item 4) | `Cfg.to` 15:00 |
| Attempts | one attempt per session | `m_done = true` on signal |
| Side | long and short; keep `ETradeSide Side` (locked, §14 item 5) | `[Input] public ETradeSide Side`, default `Both` |
| Hook | keep MT-03 compiling | `protected virtual bool hostGate(int side, out string why)` |
| Exits | embedded `_GenericExit` | local `sendExits()` |
| PortfolioFamily | `"PS"` (MT-03 inherits) | no override |

### Rebuild in place and MT-03 (locked, §14 item 6)
- Keep the file and class name and rebuild in place.
- **Keep `protected virtual bool hostGate(int side, out string why)`** with its current signature and `protected` visibility, and keep `[Input] public ETradeSide Side` (type `ETradeSide { Long = 0, Short = 1, Both = 2 }`, `_EntryGates.Function.CS:23`), because MT-03 overrides the hook and assigns `Side`. Do not rename `Side` to a nested `ESide` without updating MT-03 in the same PR.
- MT-03 does not read `Cfg` (`sandbox/_MT_03_CompositeValueGate.Strategy.CS` has no `Cfg` reference), so the rebuild may drop the port's `Cfg` class and replace it with native inputs (nit 5).
- Keep the constructor signature `_PS_08_NarrowIbBreak(object _ctx)` and the base `_VolumeProfileFuturesBase`.
- **MT-03 default inheritance (I1, §14 item 7).** MT-03 calls `base.CalcBar()` (`sandbox/_MT_03_CompositeValueGate.Strategy.CS:164`), so it runs PS-08's `EntryMode`. Switching PS-08's default to `HigherLow` also switches MT-03 to `HL` unless MT-03's constructor sets `EntryMode = EPs08Entry.Close` (one line, no new `[Input]`). **Locked by Ettienne (2026-12-27):** keep MT-03 on `Close`, its current behaviour, by setting `EntryMode = EPs08Entry.Close` in MT-03's constructor.
- MT-03 needs native re-validation after the rebuild.

## 3. Engines
- **F-SESS:** `SessionStats Session`: `ibHigh`, `ibLow`, `ibComplete`, `IbRange` (`_VolumeProfileFuturesBase.Strategy.CS:393–398`); `IbMinutes` (60).
- **M-MTF:** closed Data2 bars; the port requires `BarsOfData(2).Status == EBarState.Close` once per Data2 bar.
- **PRICEACTION** for the primary HL entry: `PriceActionConfig.enabled = true`, `PriceActionConfig.dataStream = 2`; `NewPivotLow` / `LastLow(0)`, `NewPivotHigh` / `LastHigh(0)`, `EPivotLabel.HL` / `LH`.
- **M-EVENT**, **M-INSTR**, embedded `_GenericExit`. Keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown; the short side is written out in §5a)
1. **IB.** Once `Session.ibComplete` is true (after 10:30 ET), read `ibHigh`, `ibLow`, `ib = Session.IbRange`.
2. **Narrow tier.** `narrow` = at least `IbLookback` (20) stored widths and `percentileRank(ib) ≤ IbTierPct` (0.33), where `percentileRank` is the fraction of the stored widths ≤ ib (port). Store today's width after the test, keep the last 20. `IbTierPct` 0.50 is the sweep cell.
3. **Signal.** After 10:30, `ClosesNeededLong` = 2 consecutive closed 5-minute closes > `ibHigh + δ`, δ = `DeltaTicksLong` ticks (1, port; locked, §14 item 3).
4. **Entry (primary `HigherLow`, Cat. PS-08).** After the 2-close acceptance, the first confirmed 5-minute pivot low labelled `EPivotLabel.HL` above `ibHigh`; buy-stop `PS08LESTP` (`m_leStp`) 1 tick above the high of the confirming bar (Cat. §2.2), valid `EntryValidBarsLong` = 2 five-minute bars (counted in new closed 5-minute bars), re-sent on every closed Data1 bar while pending with `proposeSize` on every pending bar. `exitPlan` is called in the same `CalcBar` as the first `Send`, and on a pending resend it is called again whenever `q != m_restQty || !GxArmed`, after the `armed && !GxArmed` fill check (§5, R1). Cancel if a 5-minute close falls back to or below `ibHigh` (close `<= ibHigh`; short `>= ibLow`). A back-inside 5-minute close after the 2-close acceptance but before the HL stop is armed cancels that acceptance and allows a new acceptance later in the session, because the attempt is not consumed until the HL stop is armed or skipped at arm (§5). The pending-stop lifecycle is in §5.
5. **Entry variant `Close`.** Market next bar `PS08LE` (`m_le`) at the close of the second qualifying 5-minute bar (the port's entry). `PS08LE` is the market order only; the `HL` buy-stop is `PS08LESTP`.
6. **Gates.** `hostGate(+1, out why)` (true in PS-08; MT-03's composite-value gate), called **once**, at the 2-close acceptance (`Close`) or when the HL stop is first armed (`HigherLow`), not on every stop resend; a block consumes the session's attempt and logs `logSkip("gate", why)` (I2). `exitBar()` runs before the first `hostGate(` call in `CalcBar` (`tests/SandboxCompile/Program.cs:956–959`). Roll-window day (`IsRollWindow(day) || rollOn(1)`), `EventBlackout`, `NewsExitMinutes` window, `NoEntryMinutesBeforeFlat` window, entry window end (§7), open position, attempt used.
7. **Side.** `Side` (`ETradeSide`), blocked side skipped `side-off`.

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = `ibHigh − StopInsideIbLong × ib` (0.25), widened to `optionalCostFloor(1)` ticks from the entry. `PS08LS`. | Cat. PS-08 |
| **Cost floor / no-cost row** | `optionalCostFloor(1)` once per run; no cost row → one startup `Warning`, stop unchanged. | Ettienne 2026-12-20 |
| **Target** | `ExitMode = IbTarget` (primary, locked §14 item 2): limit `PS08LT` at `ibHigh + TargetIbLong × ib` (1.0). `ExitMode = Trail`: EX-05 under confirmed 5-minute HLs through `GxTrailLow`, with the **PS-25 wiring** (I5): set `GxTrailLow = double.NegativeInfinity` and `GxTrailHigh = double.PositiveInfinity` at `exitPlan` (`PS-25:822`), not on the fill; while in position, if `GxTrailLow` is `NaN`, reset both to `±∞` (`PS-25:953`); write the raw `pivot.price` only for a confirmed HL whose extreme is after the fill (`PS-25:976–988`); no extra tick, because GX `BarExtreme` already subtracts one (`_GenericExit.Strategy.CS:1330`). `NaN` would trail the bar low (`_CustomSignal.Strategy.CS:8209`). Whole position. | Cat. PS-08 |
| **No target behind entry** | If the `IbTarget` price is not at least 1 tick above the planned entry (possible for a late HL entry), skip `no-target`. A fill that gaps past the final target is not caught by this planned-entry check: GX skips the target and turns the trail on (`_GenericExit.Strategy.CS:862–866`); with `TrailMode = None` the position is then managed by the stop and the 15:55 flat-by. Log such a close with GX's reason. | spec 07 B6; Coder review nit 7 |
| **Session flatten** | 15:55 ET, early close RTH close − 5 min. | Cat. §2.1 |
| **Attempts** | One attempt per session (port). The attempt is consumed at the acceptance (`Close`: the market `Send` or a size-0 / `no-target` / `gate` skip there) or when the HL stop is first armed (`exitPlan` + first `Send`, or a size-0 / `no-target` / `gate` skip at the arm); a cancelled or expired HL stop does not give it back. | Port; Coder review I2, I4 |
| **Pending stop-entry lifecycle (`HL`; I4)** | On each pending bar, first run the fill check (later in this row). `exitPlan` is called with the first stop `Send`, and on a pending resend it is called again whenever `q != m_restQty \|\| !GxArmed`, matching `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:1075` (`if (m_needPlan \|\| q != m_restQty \|\| !GxArmed)`, which stores the planned `q` in `m_restQty`, `:1093`); calling `exitPlan` on every resend, as `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:833–851` does, is equally acceptable, so GX's planned exit quantity and the Portfolio Trader plan never diverge if `proposeSize` changes `q` (R1). Resends do not call `hostGate` again (§4 step 6). While pending, re-send on each closed Data1 bar through `(entryOpen() ? m_leStp : null)?.Send(trigger, m_q)`. Cancel (back-inside 5-minute close `<= ibHigh`, short `>= ibLow`), expiry (`EntryValidBarsLong` five-minute bars) or a blocking gate on a resend bar: stop re-sending and call `exitDisarm()` when `GxArmed` (`sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:788,1048`), logged `back-inside` / `expired`. While flat, `armed && !GxArmed` means the stop filled and was stopped out on the same bar (`PS-01:837`): the attempt is used. No re-acceptance after a back-inside cancel or expiry of an armed HL stop, because the attempt is already used. In `HL` mode, a back-inside 5-minute close after the 2-close acceptance but before the HL stop is armed cancels that acceptance and allows a new acceptance later in the session, because the attempt is not consumed until the HL stop is armed or skipped at arm. | Coder review I4; PS-01 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | The exit settings are `protected ExitConfig GxConfig` (`_CustomSignal.Strategy.CS:7526`); `mkt` is the `ExitMarket` passed to `exitPlan`. `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `IbTarget`: `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points` (B2; the default is `RMultiple`, `_GenericExit.Strategy.CS:53`), `GxConfig.FinalTargetValue = Math.Abs(target − entry)`, matching `PS-25:863,875`. `Trail`: `GxConfig.TargetMode = ETargetMode.None`, `GxConfig.TrailMode = ETrailMode.BarExtreme`, `GxConfig.TrailStart = ETrailStart.Immediately`. `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.SessionExit = ESessionExit.FlatBy`. `GxOrderPrefix = "PS08"`. Before every `exitBar()`, set `GxMinutesToNews = minutesToNews()` (R2), with a private helper matching `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:706,1062` and `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:859,1173`: `minutesToNews()` returns `double.NaN` when `NewsExitMinutes <= 0` or no event calendar is available, otherwise `EventCalendar.MinutesTo(EEventTier.T1)`. `NaN` means no news exit (`_CustomSignal.Strategy.CS:7531–7532`), which is right only while `NewsExitMinutes` is 0 (the default); setting `GxMinutesToNews = double.NaN` unconditionally would turn off the news exit and make `NewsExitMinutes` (0–120) and the news entry gate a no-op. Also set `GxConfig.NewsExitMinutes = NewsExitMinutes` (as `PS-25:891` / `PS-02:1106`). | Prog §7.1 |
| **Orders** | `Close`: market next bar `PS08LE` / `PS08SE` (`m_le` / `m_se`). `HL`: buy-stop `PS08LESTP` (`m_leStp`) / sell-stop `PS08SESTP` (`m_seStp`). Entry variable names stay within `m_le`, `m_se`, `m_leStp`, `m_seStp`, `m_leLmt`, `m_seLmt`, which `tests/SandboxCompile/Program.cs:1344` looks for. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7561–7568`): `PS08LS` / `PS08SS`, `PS08LT` / `PS08ST`, `PS08LX` / `PS08SX`; the host creates no exit orders. Every entry order is `Contracts.UserSpecified` with the quantity in `Send` (`:609–621`). | Prog §7.1; Coder review I8, B6 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule
| Item | Short rule |
|---|---|
| Signal | `ClosesNeededShort` = 2 consecutive closed 5-minute closes < `ibLow − δ`, δ = `DeltaTicksShort` ticks. |
| Entry | `HigherLow` mirror: first confirmed 5-minute pivot high labelled `EPivotLabel.LH` below `ibLow`; sell-stop `PS08SESTP` (`m_seStp`) 1 tick below the confirming bar's low, valid `EntryValidBarsShort` five-minute bars; cancel on a 5-minute close `>= ibLow`. `Close`: market next bar `PS08SE` (`m_se`). |
| Stop | `ibLow + StopInsideIbShort × ib`, widened upward by the cost floor. `PS08SS`. |
| Target | `PS08ST` at `ibLow − TargetIbShort × ib`; skip `no-target` if not at least 1 tick below the entry. `Trail`: above confirmed LHs through `GxTrailHigh`. |

## 6. Sizing, risk and M-PORT
- #159 `ThreeCap` (Prog §7.8.1); `sizerNeeds` first in `StartCalc`; futures runs $100,000 capital, `AllocationPct` 0.50.
- `proposeSize(side, entry, structuralStop, widenedStop)`; no separate `portfolioArm`.
- `protected override string PortfolioFamily { get { return "PS"; } }`; MT-03 inherits `"PS"` and gets no override of its own.

## 7. Session, news, holiday and roll handling
- Entries only after the IB completes (10:30 ET) and before the entry window end: the 15:30 ET cut-off through `NoEntryMinutesBeforeFlat` (default 25; locked, §14 item 4); the port's 15:00 end is not used. The cut-off keeps the port's own-entry pattern: `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and every entry `Send` through `(entryOpen() ? m_x : null)?.Send(` (§12, B6).
- Flat by 15:55 ET. News blackout −2/+10; `NewsExitMinutes` default 0 = off (when > 0, GX exits before a tier-1 release through `GxMinutesToNews = minutesToNews()`, §5). Early closes from `_CmeHolidays`.
- Rolls: `RollDetection = ERollDetection.Table`; no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `PS-02:893`), replacing `rollOn(1)`. The IB width is still recorded in `m_ibHist` on roll-window days (I12); the IB history keeps widths across rolls (price ranges, not levels).

## 8. Native inputs (header §17)
### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ETradeSide { Long, Short, Both }` | Both | — | Long, Short, Both | Fixed | Direction filter; kept for MT-03 |
| `EntryMode` | enum `EPs08Entry { HigherLow, Close }` | HigherLow | — | HigherLow, Close | Sweep axis | Entry trigger |
| `ExitMode` | enum `EPs08Exit { IbTarget, Trail }` | IbTarget (locked) | — | IbTarget, Trail | Sweep axis | Exit cell |
| `IbTierPct` | double | 0.33 | percentile fraction | 0–1 | Sweep axis {0.33, 0.50} | Narrow-IB tier |
| `IbLookback` | int | 20 | sessions | ≥ 1 | Fixed | IB width history |
| `ClosesNeededLong` / `ClosesNeededShort` | int | 2 | closes | ≥ 1 | Fixed | Acceptance closes |
| `DeltaTicksLong` / `DeltaTicksShort` | int | 1 | ticks | ≥ 0 | Fixed | δ beyond IB edge |
| `StopInsideIbLong` / `StopInsideIbShort` | double | 0.25 | × IB range | ≥ 0 | Fixed | Stop back inside IB |
| `TargetIbLong` / `TargetIbShort` | double | 1.0 | × IB range | > 0 | Fixed | Target beyond IB edge |
| `EntryValidBarsLong` / `EntryValidBarsShort` | int | 2 | 5m bars | ≥ 1 | Fixed | Life of the HL stop entry |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum EPs08Entry { HigherLow, Close }     // default HigherLow
public enum EPs08Exit { IbTarget, Trail }       // default IbTarget (locked, Ettienne 2026-12-27)
```

Registered sweep = IB tier ∈ {33rd, 50th} × entry ∈ {HL, close} → 4 cells (Cat. PS-08). The merged A2-08 AVWAP variant is not part of this build unless registered later.

### 8.2 Long / Short input pairs
`ClosesNeededLong` / `ClosesNeededShort`, `DeltaTicksLong` / `DeltaTicksShort`, `StopInsideIbLong` / `StopInsideIbShort`, `TargetIbLong` / `TargetIbShort` and `EntryValidBarsLong` / `EntryValidBarsShort` are Long/Short pairs named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12; naming as `PS-25:552–559` and `PS-02:667–706`). `ClosesNeeded` and `EntryValidBars` are paired as PS-02 pairs `AcceptClosesLong` / `AcceptClosesShort` (`PS-02:667–668`). `Side`, `EntryMode`, `ExitMode`, `IbTierPct` and `IbLookback` are shared by both sides.

## 9. Logging
Prefix `PS-08`.
- `PS-08 CFG …` including `floorTicks`, `IbTierPct`, `EntryMode`, `ExitMode`.
- `PS-08 IB day() low() high() width() rank() narrow()` once per session after the IB completes.
- `PS-08 ACCEPT side() closes()` and `PS-08 ARM side() entry() stop() target() qty()`; `journalArm` / `logSignal("PS-08", …)`.
- `logSkip(reason, detail)` keys: `not-narrow`, `ib-warmup`, `gate` (MT-03), `no-target`, `roll-window`, `news`, `event-blackout`, `cutoff`, `side-off`, `size-0`, `attempt-used`, `expired`, `back-inside`.
- `PS-08 EXIT reason() px() R() mfe() mae()`.

## 10. Test plan
- **Windows.** W-M; holdout from 2025-01-01 unseen. `results/sandbox/slot-results.csv` has a PS-08 `_Test8` validation row (2023–2024, 132 trades) for the port; it is not a result of this spec.
- **Test (Cat. PS-08).** Compare against the unconditional IB break (all IB widths). **Kill:** the narrow-IB tier adds < 0.05 R over unconditional.
- **Off-MC tests** (`tests/Ps08Tests`, PS-25 layout): the sandbox file holds a pure `internal static class _Ps08Rules` outside `#if !PS08_OFFMC` and the strategy class inside it (`PS-25:525`); `tests/Ps08Tests/gen.sh` copies the sandbox file into `Generated/`, so no csproj `Compile Include` points at `sandbox/` (`tests/RepoLintTests/Program.cs:305`). Cases: percentile rank, warm-up < 20 widths, 2 consecutive closes, HL entry, back-inside cancel, expiry, target beyond IB, `no-target`, short mirror, pending stop lifecycle. The MT-03 hook signature, `PortfolioFamily` = PS and no-cost-row Warning-once checks are compile / source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** EttienneMiniPC, @ES 1-minute + 5-minute + daily, plus MT-03 attached on the same layout, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-08 kill. `catalogue-default`. Per-side reporting.

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_PS_08_NarrowIbBreak.Strategy.CS` in place; keep `protected virtual bool hostGate(int side, out string why)`, `[Input] public ETradeSide Side`, the constructor signature `(object _ctx)` and the base `_VolumeProfileFuturesBase`; keep `[IOGMode(IOGMode.Disabled)]`. `Cfg` may be dropped (MT-03 does not use it).
- [ ] Narrow tier, acceptance, HL entry (primary, `PS08LESTP` / `PS08SESTP`) and Close variant (`PS08LE` / `PS08SE`); `hostGate` once at acceptance / HL arm, a block consumes the attempt and logs `logSkip("gate", why)`, `exitBar()` before the first `hostGate(` in `CalcBar` (`SandboxCompile:956–959`); HL pending-stop lifecycle per §5 (I4), with the `armed && !GxArmed` fill check first and `exitPlan` again on a resend whenever `q != m_restQty || !GxArmed` (R1); a back-inside close after acceptance but before the HL stop is armed allows a new acceptance.
- [ ] Stop 0.25 × IB inside, `optionalCostFloor(1)`; `IbTarget` through GX with `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − entry)`; `Trail` with the PS-25 EX-05 wiring; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()` and `GxConfig.NewsExitMinutes = NewsExitMinutes` (R2); `mkt.BarMinutes = barMinutes(1)`; flat by 15:55 ET.
- [ ] Long/Short pairs named `XLong` / `XShort`; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`, IB width still recorded on roll-window days.
- [ ] `SizerBatch2` and `SizerInheritors2` requirements kept (`tests/SandboxCompile/Program.cs`): `sizerNeeds(...)` first statement in `StartCalc` (`:594`); all six sizer `[Input]`s with the `_PortSize` defaults (`:596–603`); `proposeSize` on the entry path (`:606`); no `[Obsolete]` or `ESandbox` members (`:607`); every entry order `Contracts.UserSpecified` with the quantity in `Send` (`:613–621`); the stub-chart `AdvDataStream == 0` throw for PS-08 and MT-03 (`:691`); the DVP `Verbose` line before `base.StartCalc()` (`:389`); `RollDetection = ERollDetection.Table` (`:1232`); `optionalCostFloor(1)` (`:1254`). `McStubs` needs no additions.
- [ ] Keep the own-entry cut-off pattern exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and send every entry through `(entryOpen() ? m_x : null)?.Send(`, so the study stays in `cutOwn` and `cutOwn >= 35` (`:372–380`; 38 today) needs no change. Do not adopt PS-25's `hostGate(bool buy)` pattern: PS-08's `hostGate(int side, out string why)` is MT-03's hook.
- [ ] `SandboxCompile` counts to update in the PS-08 PR (after the PS-24 and PS-07 PRs): `:981` `flatBy == 135` → `136` and `:982` `gx == 135` → `136` (with the `:982` message). `:444` `books >= 84` is unchanged.
- [ ] `:1350` `sideWired >= 12` and `sideHosts >= 14` (both exactly at the threshold today, both counting PS-08): keep `[Input] public ETradeSide Side {`, a literal `sideAllows(Side,` call, and entry order variables named `m_le`, `m_se`, `m_leStp` or `m_seStp` (`:1341–1346`).
- [ ] MT-03 (`sandbox/_MT_03_CompositeValueGate.Strategy.CS`): add `EntryMode = EPs08Entry.Close` to its constructor (locked, §14 item 7; no new `[Input]`); update its header lines 15, 23–24, 58, 66, 69 and 135 (they still say GX is not built and the example's own exits remain) to describe the embedded GX exits inherited from PS-08; keep `// Size: inherited from _PS_08_NarrowIbBreak: the #159 shared sizer` and zero `OrderCreator.` / sizer calls (`:574–577`).
- [ ] Dedicated PS-08 block in `SandboxCompile` (MT-03 hook signature, `PortfolioFamily`, no-cost-row Warning once, order names, `FinalTargetUnit`).
- [ ] Header §17; off-MC tests; native compile and smoke run of PS-08 and MT-03.

## 13. Header mapping
Filter: IB range ≤ 33rd percentile of the last 20 IBs. Signal: 2 consecutive closed 5-minute closes beyond IB ± δ after 10:30 ET. Entry: first 5-minute HL above IBH, buy-stop 1 tick above the confirming bar (variant: market on the 2nd close). Stop: back inside the IB by 0.25 × IB range, floored. Target: IBH + 1.0 × IB range. Flat by 15:55 ET.

## 14. Decisions (Ettienne, 2026-12-27)
Ettienne approved all six recommended defaults on 2026-12-27 ("Yes, the above looks good"). Rev 1.2 (Coder's technical review) added item 7; Ettienne locked it on 2026-12-27. **0 open questions remain.**
1. **Primary entry — locked: higher low.** The first 5-minute HL above IBH is primary; market on the 2nd close (`Close`) is the variant. (§4 steps 4–5, §5a.)
2. **Exit — locked: fixed 1.0 × IB target.** `ExitMode = IbTarget` primary; `Trail` is the other cell. (§5, §8.1.)
3. **δ — locked: 1 tick.** δ = 1 tick (port). (§4 step 3.)
4. **Entry window end — locked: 15:30 ET.** New entries end at the 15:30 ET cut-off (`NoEntryMinutesBeforeFlat` 25), not the port's 15:00. (§7.)
5. **Side input type — locked: keep `ETradeSide Side`.** So `_MT_03_CompositeValueGate` compiles unchanged. (Current code, §4 step 7.)
6. **File — locked: rebuild in place.** Rebuild `sandbox/_PS_08_NarrowIbBreak.Strategy.CS` in place, keeping the `hostGate(int side, out string why)` hook MT-03 overrides. (Current code, §12.)
7. **MT-03 entry default — locked by Ettienne (2026-12-27): keep MT-03 unchanged on `EntryMode = EPs08Entry.Close`.** Added in Rev 1.2 from Coder's technical review (I1). Item 1 makes `HigherLow` PS-08's default. MT-03 derives from PS-08 and runs its `CalcBar`, so it would inherit `HL` unless its constructor sets `EntryMode = EPs08Entry.Close` (one line, no new `[Input]`). **Locked:** keep MT-03 unchanged on `Close` by setting `EntryMode = EPs08Entry.Close` in MT-03's constructor (no new `[Input]`). (Current code, §12.)

## 15. Sources
Cat. PS-08 (§3.1, merged A2-08), §2.1–2.3; `docs/engines-manual.md` §3.15, §3.17; `specs/strategies/00-programme-overview.md` rev 1.24; `specs/m-port-spec.md`; code on `origin/main` @ `69fc5b1`: `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_EntryGates.Function.CS`, `_GenericExit.Strategy.CS`, `sandbox/_PS_08_NarrowIbBreak.Strategy.CS`, `sandbox/_MT_03_CompositeValueGate.Strategy.CS`, `sandbox/_PS_01_BalanceBreakPullback.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`, `results/sandbox/slot-results.csv`; rev 1.2 re-checked these on `cursor/batch3-specs` @ `ced0f33` for Coder's technical review.

## 16. Traceability
| Rule | Where specified |
|---|---|
| IB ≤ 33rd percentile of last 20 IBs | §4 step 2 |
| 2 closed 5m bars beyond IB ± δ after 10:30 | §4 step 3 |
| First 5m HL above IBH; market on 2nd close variant | §4 steps 4–5; §14 item 1 |
| Stop back inside by 0.25 × IB, floored | §5 |
| Target 1.0 × IB beyond; trail | §5; §14 item 2 |
| Sweep 4 cells | §8.1 |
| Unconditional IB break comparison; kill | §10; §11 |
| MT-03 derived host | Current code; §12; §14 item 7 |
| Pending HL stop lifecycle; `hostGate` timing | §4 steps 4, 6; §5 |
| GX `FinalTargetUnit`, order names, `SandboxCompile` counts | §5; §12 |
