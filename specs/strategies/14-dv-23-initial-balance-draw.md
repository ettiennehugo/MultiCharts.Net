# DV-23 · Initial-balance draw trade — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): `RiskPct` 0.01, `AllocationPct` 0 = class default (0.5 futures), `MaxAdvPct` 0.2, M-PORT `TotalRiskCapPct` 0.1. No 0–100 values and no /100 formulas. `StopIbLong` / `StopIbShort` (0.25 / 0.4) are IB-range multiples, not percentages.

**Rev 1.3 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.3 locks §14 item 8 with Ettienne's answer of 2026-12-27: if the decision bar (the 10:35 bar for `DecisionHHMM` 1030, or the 11:05 bar for 1100) skips with `at-mid` or `no-target`, the session **ends** for DV-23; later 5-minute closes are not checked. §4 step 7 now states this as locked, with no pending wording. All eight §14 items are locked; **0 open questions remain.** Docs only.

**Rev 1.2, Sunday 27 Dec 2026 (CT).** Rev 1.2 folds in Coder's read-only technical review of Draft PR #253 (`2a906a2`), checked against the live code on `cursor/batch4-specs` @ `16bfc05`: blocker B1, important gap I5, and nits N1, N6, N7 and N8. **B1:** dropping DV-23's `Gate` input, `hostGate(bool)` and `entryCutoff()` lowers the `SandboxCompile` gate and skip-log counts, so the DV-23 PR lowers `:203` "gate hosts found" from `>= 82` to `>= 81`, `:232` "gate hosts wired" from `>= 89` to `>= 88`, and `:1315` to `gateHosts >= 88` and `cutHosts >= 75`, each with an explanatory comment; the `:380` `cutHosts` / `cutOwn` move (77 / 37 → 75 / 39 across the PS-19 and DV-23 PRs) still passes (§12). **I5:** new **§14 item 8 (open, from Coder's technical review):** whether an `at-mid` or `no-target` skip on the decision bar ends the session (current §4 step 7, recommended) or later 5-minute closes are checked for the first close that satisfies the condition (catalogue phrasing). **N1:** DV-23 is listed in `SizerBatch4` (`tests/SandboxCompile/Program.cs:517`), not `SizerBatch2`. **N6:** `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopMinutes = 0` and `GxConfig.MaxHoldDays = 0` are set explicitly, replacing the port's `flatByExchangeHhmm`, time stop and max hold days (`sandbox/_DV_23_InitialBalanceDraw.Strategy.CS:226–228`). **N7:** `ibComplete` is set on the 10:30 bar itself (`_VolumeProfileFuturesBase.Strategy.CS:478`, `t >= ibEnd`); the rule to decide strictly after 10:30 is unaffected. **N8:** dropping the unused Data2 requirement of A2-12 and DV-23 moves `d2Hosts` from 104 to 102, which still passes `>= 100`. The seven items Ettienne locked on 2026-12-27 stay locked. **1 open question remains (§14 item 8).** Docs only.

**Rev 1.1 (locked), Sunday 27 Dec 2026 (CT).** Rev 1.1 locks all seven §14 items with Ettienne's approval of 2026-12-27 ("Looks good"), which also confirmed the Batch 4 scope (A2-12, PS-19, DV-23, build-order rows 12–14): the decision is the first 5-minute close strictly after the decision time; a touch of an IB extreme counts as traded; a close exactly at the IB midpoint is no trade; one decision per session; for the 11:00 cell the untouched test still runs from 10:30; Data1 only; rebuild `sandbox/_DV_23_InitialBalanceDraw.Strategy.CS` in place. The body is aligned with these choices, and §14 now lists the locked decisions; 0 open questions remain. Awaiting Coder's technical review on Draft PR #253. Docs only.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 4 spec for DV-23 (build-order row 14 on the *Strategy-planning phase* Page, "Full catalogue implementation queue"), written for Coder's technical review and Ettienne's §14 decisions. Checked against `origin/main` @ `21621c5` (after PR #252 merged the Batch 3 specs): `specs/trading-idea-catalogue.md` (DV-23, §2.1–2.3), `specs/strategies/00-programme-overview.md` rev 1.29, `specs/strategies/11-ps-08-narrow-ib-extension.md` rev 1.4 (format; IB host), and the live code (`_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_DV_23_InitialBalanceDraw.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`). Every class, method, property and enum named below was read on that commit. The Batch 3 review lessons (Coder's B1–B6, I1–I12, nits 1–10, and the conditional-pass re-check R1 / R2) are built in. Rules the sources did not settle were marked **PROPOSED** and listed in §14; Rev 1.1 locks them with Ettienne's approval of 2026-12-27. Docs only: no code, spec source or `PLStudies.csproj` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** When neither IB extreme has been traded after the IB completes, price inside the IB is drawn toward the IB extreme on its side of the IB midpoint (guest claim: a 96.4% chance that the day hits either the IB low or the IB high). A high touch rate does not imply edge: the target is near and the stop is wide, so the payoff decides (Cat. DV-23).
- **Source.** Dan McKen, Funded Trader Academy (guest, not Dale), https://www.youtube.com/watch?v=VoyOpvmre9E; the same guest in https://www.youtube.com/watch?v=P3qeLp497hk (Cat. DV-23 Sources).
- **Evidence.** **E** (claims 96.4% IB-touch) · books partly agree (Keller IB extension/failure; PS-08/09). Priority 3 (Cat. DV-23).
- **Question this host answers:** is the IB-extreme touch rate after 10:30 close to the claimed 96.4%, and does trading toward the near extreme beat K-RW and K-RT after costs?
- **Frequency (est.):** only days with neither IB extreme traded after 10:30, author estimate 4–8 per month (Cat. DV-23). **Fails when:** trend days break the IB early.

## 2. Instruments and timeframes
- **Markets.** ES/NQ; IB 09:30–10:30, 5m (Cat. DV-23). ES first; NQ as correlated replication (Prog §6 item 8).
- **Chart layout (as the sandbox port).** Data1 = @ES 1-minute (24h Globex template), dxFeed continuous unadjusted, plus a separate **1-day** series named by `AdvDataStream` for `ThreeCap` (§6). The port requires Data2 (`IsExist(2)`) but reads only Data1; it treats a Data1 bar as a 5-minute close when `((int)tod.TotalMinutes) % 5 == 0`. **Locked (§14 item 6):** keep Data1 1-minute and detect 5-minute closes by the ET minute modulo 5 on the bar end time, with no Data2 required; or add Data2 = 5-minute and read closed Data2 bars with `HtfClosedBar(2, …)`. The rebuild drops the port's `IsExist(2)` / `logMissingData("Data2")` check (`:187`). Dropping the Data2 requirement from A2-12 and DV-23 moves the `SandboxCompile` `d2Hosts` count from 104 to 102, which still passes `d2Hosts >= 100` (`tests/SandboxCompile/Program.cs:1315`) (N8, Coder Batch 4 review).
- **Bar time.** MultiCharts stamps a minute bar with its end time; the IB is the RTH bars closing in (09:30, 10:30] (`_VolumeProfileFuturesBase.Strategy.CS:385`).
- **GX `ExitMarket.BarMinutes`.** Data1 minutes, `barMinutes(1)` (`barMinutes(int ds)` is a private helper copied into each strategy, like `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1099`, not a base-class member).
- **Data.** 1m · W-M (Cat. DV-23).

## Current code on `main` (checked on `origin/main` @ `21621c5`)
`sandbox/_DV_23_InitialBalanceDraw.Strategy.CS` (class `_DV_23_InitialBalanceDraw`, base `_VolumeProfileFuturesBase`, 279 lines) is the 2026-11-15 sandbox port with later shared fixes (#159 sizer, the flat-by entry cut-off, the 2026-12-20 no-cost-row rule). It is **not** a full-spec build. No file derives from it or names the class outside its own file (`tests/SandboxCompile/Program.cs` lists it only in `SizerBatch4`, `:517`).

| Item | Target (this spec) | Code on `main` |
|---|---|---|
| IB | `Session.ibHigh` / `ibLow` once `Session.ibComplete` | same |
| Untouched test | Since 10:30, no Data1 bar with high ≥ IBH or low ≤ IBL (locked inclusive touch, §14 item 2) | `Bars.High[0] > Session.ibHigh || Bars.Low[0] < Session.ibLow` sets `m_broke` (strict) |
| Decision time | First 5-minute close after the decision time: 10:30 primary, 11:00 sweep (locked, §14 item 1) | `tod >= RthStart + 60 min` and minute % 5 == 0, so the 10:30 bar itself qualifies |
| Side | close > IB mid → long; close < IB mid → short; close = mid → no trade | `buy = Close > mid`, otherwise short (a close at the mid sells) |
| Entry | Market next bar | `DV23LE` / `DV23SE` through `hostGate(bool)` |
| Stop | IB mid ∓ `StopIb` × IB range (0.25; sweep {0.25, 0.4}), cost-floored | `mid − 0.25 × w` / `mid + 0.25 × w`, `widen` |
| Target | IBH − 1 tick (long) / IBL + 1 tick (short) | same |
| Attempts | One decision per session (locked, §14 item 4) | `m_done` set only by a size-0 skip or `sandboxBook()` returning `Done`; `m_resting.On` is never set, so after an exit the port can enter again the same day |
| Resting book | Drop `sandboxBook()` / `RestingEntry` (market entries only) | `sandboxBook()` called first in `CalcBar`; counted in `:444` `books` |
| Exits | Embedded `_GenericExit` | GX (`arm`, `exitBar()`, `FinalTargetUnit = Points`) |
| Inputs | Typed nested enums; no `Gate` / `ExitMode` preset inputs | `Gate`, `ExitMode` |
| Rolls | No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`) | none |
| PortfolioFamily | `"PS"` (Cat. DV-23 "family PS") | no override |
| IOG | `[IOGMode(IOGMode.Disabled)]` | present |

### Rebuild in place (locked, §14 item 7)
- Keep the file and class name `sandbox/_DV_23_InitialBalanceDraw.Strategy.CS` / `_DV_23_InitialBalanceDraw` and rebuild it in place. No derived class depends on it.
- Drop `sandboxBook()` and `RestingEntry`, replace `hostGate(bool)` / `entryCutoff()` with the own-entry `entryOpen()` pattern, and keep the GX exits.

## 3. Engines
- **F-SESS.** `SessionStats Session` with `ibHigh`, `ibLow`, `ibComplete`, `IbRange` (`_VolumeProfileFuturesBase.Strategy.CS:393–398`); `IbMinutes` 60 (`:408`); `ibComplete` is set once the bar's ET time is at or after the IB end (`:478`, `if (sameCalendarDay && t >= ibEnd && s.ibHigh > 0) s.ibComplete = true;`), so it is already true on the 10:30 bar itself, the last IB bar; the rule is unaffected, because the decision is the first 5-minute close strictly after 10:30 (§4 step 3, §14 item 1) (N7, Coder Batch 4 review). `IsRth()`, `ToEastern`, `GlobexDate`, `tradingDayKey`, `sessionClock` (ET time of day, `:377`).
- **M-EVENT** for the tier-1 blackout and `NewsExitMinutes`; **M-INSTR** for the cost floor and margin rows.
- **Generic exit:** embedded `_GenericExit`. `_GenericExit` is not changed.
- **IOG:** keep `[IOGMode(IOGMode.Disabled)]`.

## 4. Entry rules (long shown; the short side is written out in §5a)
All checks run on a closed Data1 bar.
1. **IB.** Wait until `Session.ibComplete` and `Session.IbRange > 0`. IBH = `Session.ibHigh`, IBL = `Session.ibLow`, mid = (IBH + IBL) / 2, w = IBH − IBL.
2. **Untouched since 10:30.** From the first Data1 bar closing after 10:30 ET, set `touched` when a bar's high ≥ IBH or low ≤ IBL (locked inclusive, §14 item 2). Once touched, no DV-23 trade that session (skip `ib-touched`). Track this in a member variable.
3. **Decision bar.** The first 5-minute close **after** `DecisionHHMM` (default 1030, so the 10:35 bar; sweep 1100, so the 11:05 bar) (locked, §14 item 1). The 10:30 bar is the last IB bar, so "after 10:30" excludes it. One decision per session.
4. **Side.** Decision close > mid → long. Decision close < mid → short. Decision close = mid → no trade (skip `at-mid`) (locked, §14 item 3).
5. **Target room.** Long target = IBH − `TargetOffsetTicksLong` × tick (1). If the target is not at least 1 tick above the decision close, skip `no-target`.
6. **Gates.** No entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`, `day` = `tradingDayKey(Bars.Time[0])`, as `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:893`; `IsRollWindow` returns `false` when no roll window is built, `_CustomSignal.Strategy.CS:3502`), during `EventBlackout`, inside the `NewsExitMinutes` window, or inside the `NoEntryMinutesBeforeFlat` window; while a position is open; or when `Side` blocks the side (`side-off`).
7. **Entry.** Market next bar `DV23LE` (`m_le`). `exitPlan` is called in the same `CalcBar` as the entry `Send`. The decision is consumed when the order is sent, or when the sizer returns q = 0, or on a `no-target` / `at-mid` skip at the decision bar. **Locked (§14 item 8, Ettienne 2026-12-27):** an `at-mid` or `no-target` skip on the decision bar ends the session for DV-23; later 5-minute closes are not checked.
8. **Rule 2 (catalogue).** "After an IB break, disable counter-direction trades" is a filter for other ideas (Cat. DV-23). DV-23 already stops when either extreme is touched (§4 step 2), so rule 2 adds nothing inside DV-23 and is not coded here.
9. **Side input.** `Side` (nested `ESide { Both, LongOnly, ShortOnly }`, default `Both`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = mid − `StopIbLong` × w (0.25), widened to `optionalCostFloor(1)` ticks from the entry when shorter. `DV23LS`. | Cat. DV-23 |
| **Cost floor / no-cost row** | `optionalCostFloor(1)`, resolved once per run. A symbol with no row in `InstrumentConfig.costs` logs **one startup `Warning`** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target** | Limit `DV23LT` at IBH − 1 tick. Price level, so `GxConfig.FinalTargetUnit = ETriggerUnit.Points` with `GxConfig.FinalTargetValue = Math.Abs(target − planned entry)` (as the port and `PS-25:863,875`). | Cat. DV-23; Coder Batch 3 review B2 |
| **No target behind entry** | §4 step 5. A fill that gaps past the final target is not caught by the planned-entry check: GX skips the target and turns the trail on (`_GenericExit.Strategy.CS:862–866`); with `TrailMode = None` the position is then managed by the stop and the 15:55 flat-by. Log such a close with GX's reason. | Coder Batch 3 review nit 7 |
| **Break-even / trail** | None. `GxConfig.BreakEven = EBreakEven.Off` (the default `AfterT1`, `_GenericExit.Strategy.CS:58`, with no T1 falls back to `AtTrigger` at +1 R, `:610–611`). `GxConfig.TrailMode = ETrailMode.None`. | Coder Batch 3 review B3 |
| **Time exit** | Flat by **15:55 ET** (`GxConfig.SessionExit = ESessionExit.FlatBy`), early close RTH close − 5 min. | Cat. §2.1 |
| **Attempts** | One decision per session (locked, §14 item 4). No re-entry after an exit. | Cat. DV-23 "first 5m close" |
| **Pending entries** | None: the entry is a market order, so there is no pending stop-entry lifecycle. | — |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | The exit settings are `protected ExitConfig GxConfig` (`_CustomSignal.Strategy.CS:7526`). `mkt.BarKind = EGxBarKind.Minute`, `mkt.BarMinutes = barMinutes(1)`. `GxConfig.InitialStop = EInitialStop.EntryProvided`, `GxConfig.TargetMode = ETargetMode.SingleTarget`, `GxConfig.FinalTargetUnit = ETriggerUnit.Points` (the default is `RMultiple`, `_GenericExit.Strategy.CS:53`), `GxConfig.FinalTargetValue = Math.Abs(target − entry)`, `GxConfig.BreakEven = EBreakEven.Off`, `GxConfig.TrailMode = ETrailMode.None`, `GxConfig.SessionExit = ESessionExit.FlatBy`, `GxConfig.FlatByHHMM = -1` (the default flat-by, 15:55 ET), `GxConfig.TimeStopBars = 0`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0`, `GxConfig.NewsExitMinutes = NewsExitMinutes` (N6: set explicitly; the port sets `GxConfig.MaxHoldDays = holdDays`, `GxConfig.FlatByHHMM = flatByExchangeHhmm(m_flatOverride)` and `GxConfig.TimeStopMinutes = m_timeStop`, `sandbox/_DV_23_InitialBalanceDraw.Strategy.CS:226–228`). Order prefix `GxOrderPrefix = "DV23"`. Before every `exitBar()`, set `GxMinutesToNews = minutesToNews()`, with a private helper matching `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:706,1062` and `sandbox/_PS_02_BalanceBreakClose.Strategy.CS:859,1173`: `minutesToNews()` returns `double.NaN` when `NewsExitMinutes <= 0` or no event calendar is available, otherwise `EventCalendar.MinutesTo(EEventTier.T1)`. `NaN` means no news exit (`_CustomSignal.Strategy.CS:7531–7532`), right only while `NewsExitMinutes` is 0; an unconditional `double.NaN` would make `NewsExitMinutes` (0–120) a no-op. `exitBar()` runs on every closed Data1 bar before any entry decision. | Prog §7.1; Coder Batch 3 review B2, B3; re-check R2 |
| **Orders** | Entry: `DV23LE` (`m_le`) / `DV23SE` (`m_se`), market next bar. Exits belong to GX (`createGxOrders`, `_CustomSignal.Strategy.CS:7561–7568`): `DV23LS` / `DV23SS` stop, `DV23LT` / `DV23ST` target, `DV23LX` / `DV23SX` market exits. The host creates no exit orders. Every entry order is `Contracts.UserSpecified` and its `Send` carries the quantity (`tests/SandboxCompile/Program.cs:609–621`). Bar Magnifier off by default. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule
| Item | Short rule |
|---|---|
| Setup | IB complete, neither IB extreme touched since 10:30, decision close < mid. |
| Entry | Market next bar `DV23SE` (`m_se`). |
| Stop | mid + `StopIbShort` × w, widened upward by the cost floor. `DV23SS`. |
| Target | `DV23ST` at IBL + `TargetOffsetTicksShort` × tick (1); skip `no-target` if not at least 1 tick below the decision close. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): `SizingMode` (`ThreeCap`), `AllocationPct` (0 = class default, 0.5 futures), `RiskPct` (0.01), `MaxAdvPct` (0.2), `FixedContracts` (2, mechanics only), `AdvDataStream` (0 = not set). `sizerNeeds(SizerInputs.Of(...))` first in `StartCalc`. Futures research runs use $100,000 capital and `AllocationPct` 0.50 (Prog §7.8.5).
- **Size** q = `proposeSize(side, entry, structuralStop, widenedStop)`. No separate `portfolioArm`.
- **Skipped entries** logged at Info with reason, risk$ and binding cap; never forced to 1.
- **M-PORT.** `protected override string PortfolioFamily { get { return "PS"; } }` (Cat. DV-23 family PS). DV-23 never adds.

## 7. Session, news, holiday and roll handling
- **Window.** Decision after 10:30 ET (or 11:00 in the sweep). No new entries after the 15:30 ET cut-off (`NoEntryMinutesBeforeFlat` 25). The rebuild uses the own-entry pattern `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and sends every entry through `(entryOpen() ? m_x : null)?.Send(` (§12).
- **Flatten.** 15:55 ET, early close RTH close − 5 min.
- **News.** Tier-1 `EventBlackout` −2/+10 min blocks the entry; `NewsExitMinutes` (default 0 = off) as §5.
- **Holidays.** Early closes from `_CmeHolidays`.
- **Rolls.** `RollDetection = ERollDetection.Table`, `RollTableFromProfile = true`; no entry on a roll-window day (`IsRollWindow(day) || rollOn(1)`). The IB is built from today's bars, so no prior-session level crosses a splice.

## 8. Native inputs (header §17)
Individual native `[Input]` properties only. Multi-value choices are typed nested enums; defaults set in the constructor.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| `Side` | enum `ESide { Both, LongOnly, ShortOnly }` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| `DecisionHHMM` | int | 1030 | ET HHMM | valid HHMM, 1030 ≤ value ≤ 1400 | Sweep axis {1030, 1100} | Decision time; entry on the first 5-minute close after it |
| `StopIbLong` / `StopIbShort` | double | 0.25 | × IB range | > 0 | Sweep axis {0.25, 0.4} | Stop beyond the IB midpoint |
| `TargetOffsetTicksLong` / `TargetOffsetTicksShort` | int | 1 | ticks | ≥ 0 | Fixed (Cat. DV-23) | Target inside the IB extreme |
| `TouchInclusive` | bool | true (locked) | — | true, false | Fixed | true: high ≥ IBH or low ≤ IBL counts as touched; false: the port's strict > / < |
| `NewsExitMinutes` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit |
| `NoEntryMinutesBeforeFlat` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| `SizingMode`, `AllocationPct`, `RiskPct`, `MaxAdvPct`, `FixedContracts`, `AdvDataStream` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

```csharp
public enum ESide { Both, LongOnly, ShortOnly }     // default Both
```

Registered sweep = stop ∈ {0.25, 0.4} × IB range × decision time ∈ {10:30, 11:00} → 4 cells (Cat. DV-23).

### 8.2 Long / Short input pairs
Every numeric input that shapes a stop or target is a Long/Short pair named `XLong` / `XShort`, with equal defaults (Prog §7.9 item 12; naming as `PS-25:552–559` and `PS-02:667–706`): `StopIbLong` / `StopIbShort`, `TargetOffsetTicksLong` / `TargetOffsetTicksShort`. `Side`, `DecisionHHMM`, `TouchInclusive` and the session inputs are shared by both sides.

## 9. Logging
Prog §8, prefix `DV-23`. Per-line append through the base trace.
- `DV-23 CFG …` at the first `CalcBar`, including `floorTicks`, `roll(Table)`, `DecisionHHMM`, `Side`.
- `DV-23 IB day() ibHigh() ibLow() mid() width()` once per session when the IB completes.
- `DV-23 DECIDE day() touched() close() mid() side()` at the decision bar; also record, for the touch-rate study (§10), whether either IB extreme was touched later in the session (`DV-23 TOUCH day() side() hit()` at the flat-by).
- Skips through `logSkip(reason, detail)` (Info, rate-limited per reason per trading day): `ib-touched`, `at-mid`, `no-target`, `roll-window`, `news`, `event-blackout`, `cutoff`, `side-off`, `size-0`, `attempt-used`.
- `DV-23 EXIT reason() px() R() mfe() mae()`.

## 10. Test plan
- **Touch rate first (Cat. DV-23).** Measure in W-M how often either IB extreme is traded after 10:30 on days where neither was traded by the decision time, and compare with the 96.4% claim; then K-RW for the actual payoff.
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. DV-23).** Strategy vs K-RT; standard Gate-3 kill. Shares the PS-08 slot as a variant in the catalogue; here it is its own host.
- **Off-MC tests** (new `tests/Dv23Tests`, PS-25 layout): the sandbox file holds a pure `internal static class _Dv23Rules` outside `#if !DV23_OFFMC` and the strategy class inside it (`PS-25:525`); `tests/Dv23Tests/gen.sh` copies the sandbox file into `Generated/`, so no csproj `Compile Include` points at `sandbox/` (`tests/RepoLintTests/Program.cs:305`). Cases: IB completion; inclusive and strict touch; decision bar after 10:30 and after 11:00; side from the mid, including close = mid; stop both sweep values; target offsets; `no-target`; one decision per session; short mirror. The `PortfolioFamily` = PS and no-cost-row Warning-once checks are source checks in `tests/SandboxCompile/Program.cs`.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute + daily, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. DV-23 Gate-3 kill. `catalogue-default`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild `sandbox/_DV_23_InitialBalanceDraw.Strategy.CS` in place (§14 item 7); keep `[IOGMode(IOGMode.Disabled)]`; drop `sandboxBook()`, `RestingEntry`, `Gate` and `ExitMode`.
- [ ] IB, untouched test, decision bar, side, target room, gates (§4).
- [ ] Market entry `DV23LE` / `DV23SE`; stop mid ∓ `StopIb` × w, `optionalCostFloor(1)`; target through GX with `GxConfig.FinalTargetUnit = ETriggerUnit.Points`, `GxConfig.FinalTargetValue = Math.Abs(target − entry)`; `BreakEven = EBreakEven.Off`; `GxMinutesToNews = minutesToNews()` before `exitBar()` and `GxConfig.NewsExitMinutes = NewsExitMinutes`; `mkt.BarMinutes = barMinutes(1)`; flat by 15:55 ET; `GxConfig.FlatByHHMM = -1`, `GxConfig.TimeStopMinutes = 0`, `GxConfig.MaxHoldDays = 0` set explicitly (N6).
- [ ] `Side` (nested `ESide`); Long/Short pairs named `XLong` / `XShort`; `PortfolioFamily` = `"PS"`; roll gate `IsRollWindow(day) || rollOn(1)`.
- [ ] Keep the shared sizer requirements (`tests/SandboxCompile/Program.cs`; DV-23 is listed in `SizerBatch4`, `:517`, N1): `sizerNeeds(...)` first statement in `StartCalc` (`:594`); all six sizer `[Input]`s with the `_PortSize` defaults (`:596–603`); `proposeSize` on the entry path (`:606`); no `[Obsolete]` or `ESandbox` members (`:607`); every entry order `Contracts.UserSpecified` with the quantity in `Send` (`:613–621`); the DVP `Verbose` line before `base.StartCalc()` (`:389`); `RollDetection = ERollDetection.Table` (`:1232`); `optionalCostFloor(1)` (`:1254`). `McStubs` needs no additions.
- [ ] Replace `hostGate(bool buy)` / `entryCutoff()` with exactly `bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }` and send every entry through `(entryOpen() ? m_le : null)?.Send(` / `(entryOpen() ? m_se : null)?.Send(`. DV-23 then moves from `cutHosts` to `cutOwn` (`:340–380`); both checks are `>=`, so neither fails. After Batch 3, A2-12 and the PS-19 PR, `:380` moves `cutHosts` / `cutOwn` from 76 / 38 to 75 / 39, which still passes `cutHosts >= 70 && cutOwn >= 35` (77 / 37 on `main` today).
- [ ] `SandboxCompile` gate and skip-log counts in the DV-23 PR (after the A2-12 and PS-19 PRs) (B1, Coder Batch 4 review). Dropping DV-23's `Gate` input, `hostGate(bool buy)` and `entryCutoff()` removes DV-23 from these counts, after the PS-19 PR has already removed PS-19: `:203` "gate hosts found" falls from 82 to 81, so lower that check from `>= 82` to `>= 81`; `:232` "gate hosts wired" falls from 89 to 88, so lower `>= 89` to `>= 88`; `:1315` skip-log hosts: `gateHosts` falls from 89 to 88 and the entry-window `cutHosts` from 76 to 75, so lower `gateHosts >= 89` to `gateHosts >= 88` and `cutHosts >= 76` to `cutHosts >= 75`. Add a comment at each lowered threshold naming PS-19 and DV-23 (full-spec rebuilds, own-entry `entryOpen()` pattern, no `Gate` input). The `:380` check is unchanged and passes (above). Dropping the Data2 requirement moves `d2Hosts` 104 → 102 together with A2-12, still `>= 100` (`:1315`, N8).
- [ ] `SandboxCompile` counts in the DV-23 PR (after the A2-12 and PS-19 PRs). DV-23 already selects `ESessionExit.FlatBy` and calls `exitBar()`, so `:981` `flatBy` and `:982` `gx` are **unchanged** (137 after Batch 3 and A2-12). DV-23's `sandboxBook()` (`sandbox/_DV_23_InitialBalanceDraw.Strategy.CS:186,261`) is counted by `:444` (it has `m_resting.Step(` and `gxPastFlatCutoff(-1)`), so dropping it lowers `books >= 84` → `books >= 83` after Batch 3 (85 → 84 if built before the PS-07 rebuild). The `:255` `books >= 35` check does not count DV-23, because it also requires `m_resting.On = true`, which DV-23 never sets. `:1350` unchanged (nested `ESide`).
- [ ] Add a dedicated DV-23 block to `tests/SandboxCompile/Program.cs` (PortfolioFamily, no-cost-row Warning once, order names, `FinalTargetUnit = Points`).
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
After the IB (09:30–10:30 ET), if neither IB extreme has been traded since 10:30, the first 5-minute close after the decision time (10:30 primary, 11:00 sweep) above the IB midpoint buys (below it sells), market next bar. Stop: IB mid ∓ `StopIb` × IB range, cost-floored. Target: IBH − 1 tick (short: IBL + 1 tick). Flat by 15:55 ET. One decision per session.

## 14. Locked decisions (Ettienne, 2026-12-27)
**0 open questions remain.** All eight items are locked by Ettienne on 2026-12-27. Ettienne approved all seven recommended defaults on 2026-12-27 ("Looks good"), and confirmed the Batch 4 scope.
1. **Decision bar — locked: strictly after the decision time.** The first 5-minute close strictly after the decision time (10:35 for 10:30; 11:05 for 11:00), because the 10:30 bar is the last IB bar; not the port, which allows the 10:30 bar itself. (§4 step 3.)
2. **"Traded" IB extreme — locked: a touch counts.** High ≥ IBH or low ≤ IBL counts as traded (`TouchInclusive` default true), matching "hit"; not the port's strict > / <. (§4 step 2.)
3. **Close at the midpoint — locked: no trade.** A decision close equal to the IB midpoint is no trade (skip `at-mid`). The port sells in that case. (§4 step 4.)
4. **Attempts — locked: one decision per session.** One decision per session, no re-entry after an exit. (§5.)
5. **Decision-time sweep at 11:00 — locked: untouched test from 10:30.** The untouched test still runs from 10:30, and the decision is the first 5-minute close after 11:00. (§4 steps 2–3.)
6. **Data2 — locked: Data1 only.** Data1 1-minute only, 5-minute closes detected by the ET minute modulo 5. (§2.)
7. **File — locked: rebuild in place.** Rebuild `sandbox/_DV_23_InitialBalanceDraw.Strategy.CS` in place, keeping the file and class name. (Current code.)
8. **`at-mid` / `no-target` decision consumption — locked: end the session (Ettienne, 2026-12-27), from Coder's technical review (I5).** If the decision bar (the 10:35 bar for `DecisionHHMM` 1030) skips with `at-mid` (close equal to the IB midpoint) or `no-target` (target not at least 1 tick beyond the decision close), does that **end the session** (one decision at 10:35, current §4 step 7), or does DV-23 **keep checking later 5-minute closes** for the first close that satisfies the condition? **Recommended: end the session**, which keeps every decision on the same 10:35 (or 11:05) bar and matches the locked "one decision per session" (§14 item 4). The catalogue says "market at the first 5m close after 10:30 that satisfies the condition", which could be read as retrying later closes. **Confirmed by Ettienne on 2026-12-27: end the session.** The body (§4 step 7) states this.

## 15. Sources
Cat. DV-23, §2.1–2.3; `specs/strategies/00-programme-overview.md` rev 1.29 §3–§8; `specs/strategies/11-ps-08-narrow-ib-extension.md` rev 1.4; `specs/m-port-spec.md`; code on `origin/main` @ `21621c5`: `_VolumeProfileFuturesBase.Strategy.CS`, `_CustomSignal.Strategy.CS`, `_GenericExit.Strategy.CS`, `sandbox/_DV_23_InitialBalanceDraw.Strategy.CS`, `sandbox/_PS_02_BalanceBreakClose.Strategy.CS`, `sandbox/_PS_25_AcceptBeyondRail.Strategy.CS`, `tests/SandboxCompile/Program.cs`, `tests/RepoLintTests/Program.cs`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Neither IB extreme traded since 10:30 | §4 step 2; §14 item 2 |
| Price > IB mid → long, target IBH − 1 tick | §4 steps 4–5; §5 |
| Price < IB mid → short, target IBL + 1 tick | §5a |
| Market at the first 5m close after 10:30 | §4 steps 3, 7; §14 item 1 |
| Stop IB mid ± 0.25 × IB range | §5; §5a |
| Sweep stop × decision time | §8.1 |
| Rule 2 filter for other ideas | §4 step 8 |
| Touch rate, K-RW, K-RT, kill | §10; §11 |
| GX `FinalTargetUnit`, order names, `SandboxCompile` counts | §5; §12 |
