# PS-10 · Developing-POC migration join (VAH-as-support pullback) — implementation spec

> **Percent inputs are fractions (0–1), per PR #200.** Every percentage input in this spec is a fraction from 0 to 1 (1 = 100%): \`RiskPct\` 0.01, \`AllocationPct\` 0 = class default (0.5 futures), \`MaxAdvPct\` 0.2 and M-PORT \`TotalRiskCapPct\` 0.1. No 0–100 values and no /100 formulas. \`MigrationAtrLong\` / \`MigrationAtrShort\` (3.0), \`DeltaAtrLong\` / \`DeltaAtrShort\` (0.10) are ATR5 multiples and \`TargetIbLong\` / \`TargetIbShort\` (0.5) is an IB-range multiple, not percentages.

**Rev 1.0 (draft), Sunday 27 Dec 2026 (CT).** First Batch 9 spec for PS-10 (build-order row 27 on the *Strategy-planning phase* Page, "Full catalogue implementation queue", the row after PS-15), written for Coder's technical review and Ettienne's §14 decisions. Checked against \`origin/main\` @ \`68b4a94\` (after PR #265 merged the PS-22 rebuild and PR #266 merged the locked Batch 8 Rev 1.2 specs): \`specs/trading-idea-catalogue.md\` (PS-10 with merged A2-18; §2.1 units, δ), \`specs/strategies/00-programme-overview.md\` rev 1.46, \`specs/strategies/11-ps-08-narrow-ib-extension.md\` (confirmed-HL buy-stop and pending-stop lifecycle, EX-05 trail wiring), \`specs/strategies/19-ps-09-ib-c-period-failure.md\` (IB fields), \`/workspace/educator-notes/sandbox-studies/batch-02.md\` (PS-10 port review), and the live code (\`_VolumeProfileBase.Strategy.CS\`, \`_VolumeProfileFuturesBase.Strategy.CS\`, \`_CustomSignal.Strategy.CS\`, \`_GenericExit.Strategy.CS\`, \`_PriceActionEngine.Function.CS\`, \`_CmeSessionClock.Function.CS\`, \`sandbox/_PS_10_DevelopingPOCMigration.Strategy.CS\`, \`sandbox/_PS_01_BalanceBreakPullback.Strategy.CS\`, \`sandbox/_PS_07_OpenDrive.Strategy.CS\`, \`sandbox/_PS_19_PoorHighRun.Strategy.CS\`, \`sandbox/_PS_24_OvernightBreak.Strategy.CS\`, \`sandbox/_PS_25_AcceptBeyondRail.Strategy.CS\`, \`tests/SandboxCompile/Program.cs\`, \`tests/RepoLintTests/Program.cs\`). Every class, method, property and enum named below was read on that commit. The Batch 3–8 review lessons are built in (RTH bars tested by explicit ET close time, never \`IsRth()\`; closed-bar HTF ATR loops returning \`NaN\` in warm-up, with the halt / missing-bar guard; the intra-bar order \`exitBar()\` → \`!IsExist(2)\` guard → new-bar detection → setup; multi-bar state reset at the day change; \`DailyConfig.dataStream\` stated explicitly; exact boundary equality; explicit \`FinalTargetUnit\`; \`BreakEven = Off\`; \`GxMinutesToNews = minutesToNews()\`; \`barMinutes(1)\`; \`XLong\` / \`XShort\` pairs; explicit GX fields; the own-entry \`entryOpen()\` pattern; \`IsRollWindow(day) || rollOn(1)\`; the event calendar enabled in \`Create()\` with \`newsWindow()\`; once-per-run \`ensureFloor()\`; the pending-stop lifecycle with \`exitDisarm()\`; the \`SandboxCompile\` invariants and live counts; invariant \`HH:mm\` log formatting). Rules the sources did not settle are marked **PROPOSED** and listed in §14 for Ettienne. Docs only: no code, spec source or \`PLStudies.csproj\` is changed by this spec.

## 1. Purpose and edge (with sources)
- **Mechanism.** When the *developing* POC migrates, the bulk of today's business is being done at higher prices. Late shorts at the old value are offside, and the developing VAH turns into the floor that new business defends (Cat. PS-10, "Why it might work").
- **Source.** Keller B1 ("POC migration ratifies the move"); Dale VP trend cluster; extended by the catalogue author (Cat. PS-10).
- **Evidence.** **D** · untested · Lit: Book (Cat. PS-10).
- **Question this host answers:** does a first pullback to the developing VAH that prints a 5-minute HL, taken only after the developing POC has migrated ≈ 3 ATR5 above the IB-end POC, do better than the same pullback without the migration filter? **Kill:** the filter adds < 0.05 R (Cat. PS-10 "Test").
- **Frequency (est.):** 3–6 per month (Cat. PS-10). **Fails when:** P-shaped short-covering days where the POC migrates but the move is exhausted (Dalton's "short covering"; K1) (Cat. PS-10).
- **Merged A2-18 (variant B):** developing POC above sVWAP + 0.3 × ATR30 for 2 × 30-minute bars, entry on the first 5-minute pullback into the (new POC, sVWAP) zone plus a 1-minute BOS, stop sVWAP − 0.2 × ATR30 (Cat. PS-10, merged A2-18). **PROPOSED: not built in this rebuild**; recorded as a later variant (§14 item 9).

## 2. Instruments and timeframes
- **Markets.** ES/NQ, CL, GC; 5m / 15m (Cat. PS-10). ES first; NQ, CL and GC as replication, each with its own RTH clock from the M-INSTR row (Prog §6 item 8). MiniPC dxFeed has no 2024 1-minute \`@CL\` or \`@GC\` history (0 bars, checked 2026-12-06), so CL / GC replication on EttienneMiniPC needs another data source or window.
- **Chart layout.** Data1 = @ES 1-minute (24h Globex template), **Data2 = @ES 5-minute** (same symbol, same template), dxFeed continuous unadjusted, plus a separate **1-day** series for \`ThreeCap\` as **Data3**, so the research chart sets \`AdvDataStream = 3\` (the input default stays 0 = not set, Prog §7.8.1). The port's header declares "Data2 = 5-minute" but builds 5-minute bars from Data1 with \`((int)tod.TotalMinutes) % 5 != 0\` and \`lbBar(i)\` ring reads (\`sandbox/_PS_10_DevelopingPOCMigration.Strategy.CS:199–203\`). The rebuild reads closed 5-minute Data2 bars with \`HtfClosedBar(2, …)\` and keeps the \`if (!IsExist(2)) { logMissingData("Data2"); return; }\` guard after \`exitBar()\` and before any \`HtfClosedBar(2, …)\` call (§4 intra-bar order); the port already has the guard in that place (\`:188–189\`).
- **15m.** The catalogue's "5m / 15m" names the trigger and context frames; the rebuild uses 5-minute HLs only (the catalogue entry rule is "prints a 5m HL"); a 15-minute pivot arm is not built (§14 item 5).
- **Signal stream.** 5-minute closes, pivots and ATR5 come from Data2. GX \`ExitMarket.BarMinutes\` is the **Data1 minutes**, \`barMinutes(1)\`, not 5.
- **Bar time.** MultiCharts stamps a bar with its **end** time. Windows are tested on ET close times (\`sessionClock\`).
- **RTH bars (Batch 6 B1 lesson).** \`IsRth()\` (\`_VolumeProfileFuturesBase.Strategy.CS:256\`) is already true on the 09:30 Data1 bar, while RTH value bars have ET close strictly after 09:30 (\`IsRthValueBarEt\`, \`_CmeSessionClock.Function.CS:373\`). A 5-minute Data2 bar counts as RTH only when its ET close time is in (09:30, 16:00] (early close: the \`_CmeHolidays\` RTH end). The port uses \`IsRth()\` (\`:192\`, \`:194\`).
- **Data.** 1m · W-M; developing profile approximate on 1m bars, parity-checked in W-T (Cat. PS-10 "Data").

## Current code on \`main\` (checked on \`origin/main\` @ \`68b4a94\`)
\`sandbox/_PS_10_DevelopingPOCMigration.Strategy.CS\` (class \`_PS_10_DevelopingPOCMigration\`, base \`_VolumeProfileFuturesBase\`, 288 lines) is a 2026-11-15 sandbox port with later shared fixes (Coder 2026-11-22 flat-by entry cut-off and \`NoEntryMinutesBeforeFlat\`; the #159 sizer; the 2026-12-20 no-cost-row rule in \`widen()\`). It is **not** a full-spec build. Educator review status: **major gaps** ("migration threshold is 0.5 × 1-minute ATR-5, not ≈ 3 × 5-minute ATR", \`batch-02.md\`). No file derives from it or names the class outside its own file and the \`tests/SandboxCompile/Program.cs\` batch lists. No slot result for it was found in \`results/sandbox/slot-results.csv\`.

| Item | Target (this spec) | Code on \`main\` |
|---|---|---|
| Developing profile | Own RTH developing profile \`RthProfile()\` (\`DevelopingSource = Own\`, \`OwnProfileWindow = Rth\`) (§14 item 1) | \`RangeProfileAfter(1, m_open, Bars.Time[0])\` from the first \`IsRth()\` bar (\`:196\`); Own source not set |
| IB-end POC | Developing POC on the first closed Data1 bar with \`Session.ibComplete\` (the 10:30 ET bar) | same idea (\`:198\`) |
| ATR5 | PS-19 closed-bar \`atr5()\` loop over Data2, 14 bars, simple mean, \`NaN\` in warm-up | \`averageTrueRange(Bars, 5)\` on Data1 (\`:200\`) |
| Migration | dev POC − IB POC ≥ \`MigrationAtrLong\` × ATR5 (3.0; sweep {2, 3}) at the HL's confirmation bar (§14 item 2) | ≥ 0.5 × 1-minute ATR (\`:201\`) |
| Start time | 5-minute bars with ET close strictly after 11:00 | \`tod >= RthStart + 90 min\` (\`:199\`) |
| Pullback HL | First confirmed layer-0 PRICEACTION pivot low on Data2 labelled \`EPivotLabel.HL\`, price within δ = max(2 ticks, 0.10 × ATR5) of the developing VAH (§14 item 3) | 5-minute low > the previous 5-minute low, within 1 × ATR of the VAH (\`:202–204\`) |
| Entry | Buy-stop 1 tick above the confirming 5m bar's high, valid 2 five-minute bars | buy-stop 1 tick above the 5m high, resting book (\`:205\`, \`:210\`) |
| Stop | Nearer of dev VAL − 1 tick and HL − 1 tick, widened to the cost floor | \`Math.Max(dev.val, lo − tick)\`, \`widen\` (\`:206–207\`) |
| Target | \`Session.rthHigh + 0.5 × Session.IbRange\` (primary); EX-05 trail variant | same price (\`:208\`); trail not sent |
| Short side | Mechanical mirror, \`Side\` default \`Both\` (§14 item 6) | long only |
| Session flatten | 15:55 ET (GX \`FlatBy\`, \`FlatByHHMM = -1\`) | \`flatByExchangeHhmm(m_flatOverride)\` (\`:235\`) |
| Attempts | One attempt per trading day | \`m_done\` per day |
| Rolls | No entry on a roll-window day (\`IsRollWindow(day) \|\| rollOn(1)\`) | none (no \`rollOn\` / \`rollSkip\` call) |
| News | Tier-1 \`EventBlackout\` with the calendar enabled; \`NewsExitMinutes\` | calendar not enabled |
| PortfolioFamily | \`"PS"\` | no override |
| IOG | \`[IOGMode(IOGMode.Disabled)]\` | present |

### Rebuild in place (§14 item 8)
- Keep the file and class name \`sandbox/_PS_10_DevelopingPOCMigration.Strategy.CS\` / \`_PS_10_DevelopingPOCMigration\` and rebuild it in place. No derived class depends on it.
- Replace \`hostGate(bool buy)\` / \`entryCutoff()\` with the own-entry \`entryOpen()\` pattern; replace \`sandboxBook()\` / \`RestingEntry\` with the direct pending-stop resend (§5); drop \`Gate\` (\`EEntryGate\`, \`entryGateNeeds\`) and \`ExitMode\` (\`EGxPreset\`, \`honorExit()\`); drop \`RangeProfiles.enabled\`, \`requireRing(1, 2000, …)\` and \`lbBar\`, which the Data2 reads replace.

## 3. Engines
- **F-DEV (developing RTH profile).** \`VpExtra RthProfile()\` (\`_VolumeProfileFuturesBase.Strategy.CS:527–530\`) returns the developing Own RTH profile, \`DevelopingExtra(DevProfileDataStream)\` (\`_VolumeProfileBase.Strategy.CS:973\`), when \`OwnProfileWindow == EOwnProfileWindow.Rth\` and \`DevelopingSource == EDevelopingSource.Own\`, else \`null\`. The Own snapshot carries \`poc\`, \`vah\`, \`val\` from \`ProfileMath.ValueAreaExpansion\` (\`buildOwnExtra\`, \`_VolumeProfileBase.Strategy.CS:930\` onward), \`isDeveloping = true\` and \`approximate\` when built from 1-minute bars. \`DevelopingSource\` and \`OwnProfileWindow\` are \`[Input]\`s, so \`Create()\` sets \`DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;\` and \`StartCalc\` re-applies both **before** \`base.StartCalc()\` (\`tests/SandboxCompile/Program.cs:855\`; as \`sandbox/_PS_16_LVNSlowApproach.Strategy.CS:174,183\`). Use only a profile with \`poc > 0\` and \`vah > val\`; otherwise skip \`no-profile\` (once per day).
- **F-SESS.** \`SessionStats Session\` (\`_VolumeProfileFuturesBase.Strategy.CS:387–402\`): \`ibComplete\`, \`IbRange\`, \`rthHigh\`, \`rthLow\`. \`ibComplete\` becomes true on the bar whose ET time is at or after the IB end (\`:478\`; IB end \`m_rthStart + IbMinutes\`, \`:458\`), so it is first true on the 10:30 Data1 bar, the last IB bar. \`sessionClock\`, \`tradingDayKey\`, \`GlobexDate\`, \`IsRollWindow\`. \`IsRth()\` is not used for the RTH test (§2).
- **ATR5 (closed bars).** Simple mean of the last 14 closed 5-minute true ranges from PS-19's closed-bar loop over \`HtfClosedBar(2, k)\` / \`(2, k + 1)\` (\`sandbox/_PS_19_PoorHighRun.Strategy.CS:558–572\`), \`NaN\` in warm-up. **Globex bars:** Data2 is the 24-hour series, so ATR5 includes overnight bars (as PS-19, VW-03, PS-15). **Missing bars and the halt:** a true range whose bar \`k\` and bar \`k + 1\` are not exactly 5 minutes apart uses high − low of bar \`k\` instead of the previous close (spec 26 I14).
- **M-MTF (Data2 closes).** \`HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v)\` (\`_CustomSignal.Strategy.CS:4037\`) with the M-MTF closed-bar rule (\`htfBarZeroClosed\`, \`:4024–4028\`; \`HtfClosedIndex\`, \`:4033\`): bar 0 is closed iff \`Status == EBarState.Close\`, or \`Status == EBarState.None\` and its time is not after the Data1 time; otherwise bar 1 is used. Typed \`EBarState\` compares only. A new 5-minute bar is detected by a change of \`t\`.
- **M-PA (5-minute pivots).** PRICEACTION engine on Data2: \`PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;\` in \`Create()\` and again in \`StartCalc\` after \`sizerNeeds\`, as \`sandbox/_PS_07_OpenDrive.Strategy.CS:576–577,588\`. Layer-0 \`NewPivotLow\` / \`NewPivotHigh\` (\`_PriceActionEngine.Function.CS:195–196\`) and \`LastLow(0)\` / \`LastHigh(0)\` (\`:295–296\`) with \`_Pivot.price\`, \`label\` (\`EPivotLabel { None, HH, LH, HL, LL }\`, \`:26\`), \`extremeTime\`, \`confirmTime\` (\`:139–151\`); read through \`PriceActionEngine\` (\`_CustomSignal.Strategy.CS:491\`) once per new engine commit (\`pa.IsWarm\`, \`pa.LastBarTime\`), as \`sandbox/_PS_07_OpenDrive.Strategy.CS:704–711\`. A pivot is used only from its confirmation bar (Prog §3 rule 6). \`PriceAction\` is not changed.
- **M-EVENT** for the tier-1 blackout and \`NewsExitMinutes\`. \`Create()\` enables the calendar exactly as \`sandbox/_PS_24_OvernightBreak.Strategy.CS:650\` (\`EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;\`). The entry window is a private \`newsWindow()\` helper as \`sandbox/_PS_25_AcceptBeyondRail.Strategy.CS:1069–1074\`. \`minutesToNews()\` (\`sandbox/_PS_19_PoorHighRun.Strategy.CS:783–787\`), \`ensureFloor()\` (\`:767–770\`) and \`barMinutes(int ds)\` (\`:798\`) are strategy-private helpers copied into the file, not base APIs.
- **M-DAILY.** Not used. \`NeedsDaily\` stays \`false\` and \`DailyConfig.dataStream\` is left at its default; Data3 serves only \`ThreeCap\` through \`AdvDataStream = 3\`.
- **M-INSTR** for the cost floor and margin rows. **Generic exit:** embedded \`_GenericExit\`, not changed. **IOG:** keep \`[IOGMode(IOGMode.Disabled)]\`. \`_TodNormaliser\`, \`_DvpEngine\` and composites are not used.

## 4. Entry rules (long shown, upward migration, as the catalogue; the short side is written out in §5a)
All checks run on a closed Data1 bar (\`Bars.Status == EBarState.Close\`); the 5-minute logic runs once per new closed Data2 bar.

**Intra-bar order (on each closed Data1 bar; Batch 7 review B2, matching \`sandbox/_PS_19_PoorHighRun.Strategy.CS:505–517\`).** (1) Set \`GxMinutesToNews = minutesToNews()\`; run \`exitBar()\`. (2) Then the Data2 guard: \`if (!IsExist(2)) { logMissingData("Data2"); return; }\`, before any \`HtfClosedBar(2, …)\` call. (3) Then the pending-stop fill check and resend (§5), then detect whether a new 5-minute Data2 bar has closed, keeping that result in one new-bar flag. (4) Then the setup and the arm, reusing the same new-bar flag.

1. **Day reset.** On the first Data1 bar of a new trading day (\`tradingDayKey\`, which is \`GlobexDate\` and changes at 18:00 ET), clear the IB POC, the attempt flag and any pending stop (\`exitDisarm()\` when \`GxArmed\` while flat).
2. **IB-end POC.** On the first closed Data1 bar of the trading day with \`Session.ibComplete\` true (the 10:30 ET bar), read \`dev = RthProfile()\`. If \`dev\` is usable (§3), store \`ibPoc = dev.poc\`; otherwise there is no setup today (\`no-ib-poc\`, once).
3. **Window.** Only new closed RTH 5-minute bars with ET close time **strictly after** \`MigrationStartHHMM\` (1100) are evaluated (Cat. PS-10 "after 11:00"), so the first is the 11:05 bar (§14 item 4). Entries also stop at the entry cut-off (\`entryOpen()\` false).
4. **Pullback HL (locked to the confirmation bar).** On a new PRICEACTION commit with \`NewPivotLow\` and \`p = LastLow(0)\`, \`p.label == EPivotLabel.HL\` and \`p.confirmTime\` ET strictly after 11:00: read \`dev = RthProfile()\` and \`atr = atr5()\` on that Data1 bar (not \`NaN\` and > 0; otherwise \`warmup\`).
   - **Migration (§14 item 2).** \`dev.poc − ibPoc >= MigrationAtrLong × atr\` (3.0; Cat. "≥ 0.5 × ATR5 × 6 (≈ 3 ATR of 5m bars)"; sweep {2, 3}). The test is made at the HL's confirmation bar, not latched: a POC that migrated and fell back does not qualify (\`no-migration\`, Verbose).
   - **At the level (§14 item 3).** \`L = dev.vah\` (\`EntryLevel = Vah\`, primary) or \`dev.poc\` (\`EntryLevel = Poc\`, sweep cell); qualify when \`Math.Abs(p.price − L) <= δ\`, δ = max(\`DeltaMinTicksLong\` × tick, \`DeltaAtrLong\` × atr) = max(2 ticks, 0.10 × ATR5) (Cat. §2.1 units). Otherwise \`not-at-level\` (Verbose); a later HL may still qualify.
   - **First pullback.** The first HL that meets both tests is the day's signal (Cat. "the first pullback"). HLs that fail a test do not consume the attempt.
5. **Arm.** Planned entry = high of the confirming 5-minute bar (\`HtfClosedBar(2, 0, …)\` on the confirmation bar) + 1 tick (Cat. §2.2 confirmed-HL convention, as PS-08 \`HigherLow\`). Compute the stop and target (§5), check every gate of step 6, the sizer (q ≥ 1), \`no-target\` and \`stop-beyond-entry\`, then call \`exitPlan\` and the first \`Send\` of buy-stop \`PS10LE\` (\`m_leStp\`) in the same \`CalcBar\`. The pending-stop lifecycle is in §5.
6. **Gates.** No arm on a roll-window day (\`IsRollWindow(day) || rollOn(1)\`), during \`EventBlackout\`, inside the \`NewsExitMinutes\` window (\`newsWindow()\`), after the entry cut-off (\`entryOpen()\` false), while a position is open, when the day's attempt is used, or when \`Side\` blocks the side (\`side-off\`). Gates are checked at the arm and on every resend bar (§5).
7. **Attempts.** One attempt per trading day, both sides together (port). Consumed when the stop is first armed (\`exitPlan\` + first \`Send\`), or by a \`size-0\` / \`no-target\` / \`stop-beyond-entry\` / gate skip at the arm; a cancelled or expired stop does not give it back.
8. **Side.** \`Side\` (nested \`ESide { Both, LongOnly, ShortOnly }\`, default \`Both\`).

## 5. Trade management and exits (dedicated)
| Item | Rule | Source |
|---|---|---|
| **Initial stop** | Long stop = max(\`dev.val − StopBufferTicksLong × tick\`, \`p.price − StopBufferTicksLong × tick\`) (1 tick each), i.e. the **nearer** to the entry, using \`dev.val\` at the arm bar; widened to \`m_floorTicks\` ticks from the planned entry when shorter. \`PS10LS\`. If the stop is not at least 1 tick below the planned entry, skip \`stop-beyond-entry\`. | Cat. PS-10 "below the developing VAL or HL − 1 tick, whichever is nearer but ≥ floor" |
| **Cost floor / no-cost row** | \`optionalCostFloor(1)\` (\`_CustomSignal.Strategy.CS:7654\`), resolved **once per run** by \`ensureFloor()\`; the widening uses the stored \`m_floorTicks\`, never \`optionalCostFloor(1)\` on every \`widen()\` as the port does (\`:213–220\`). A symbol with no row in \`InstrumentConfig.costs\` logs **one startup Warning** and keeps running with the stop unchanged; a symbol with a cost row keeps its floor. | Ettienne 2026-12-20 |
| **Target (\`ExitMode = Target\`, primary)** | Limit \`PS10LT\` at \`Session.rthHigh + TargetIbLong × Session.IbRange\` (0.5), read at the arm bar and frozen. \`GxConfig.TargetMode = ETargetMode.SingleTarget\`, \`GxConfig.FinalTargetUnit = ETriggerUnit.Points\`, \`GxConfig.FinalTargetValue = Math.Abs(target − plannedEntry)\`. | Cat. PS-10 "session high + 0.5 × IB range" |
| **Trail (\`ExitMode = Trail\`, variant)** | EX-05 under confirmed 5-minute HLs through \`GxTrailLow\`, PS-25 wiring as spec 11 §5 (I5): \`GxConfig.TargetMode = ETargetMode.None\`, \`GxConfig.TrailMode = ETrailMode.BarExtreme\`, \`GxConfig.TrailStart = ETrailStart.Immediately\`; set \`GxTrailLow = double.NegativeInfinity\` / \`GxTrailHigh = double.PositiveInfinity\` at \`exitPlan\`; while in position reset both to \`±∞\` if \`GxTrailLow\` is \`NaN\`; write the raw \`pivot.price\` only for a confirmed HL whose extreme is after the fill; no extra tick (GX \`BarExtreme\` subtracts one, \`_GenericExit.Strategy.CS:1330\`). | Cat. PS-10 "or trail EX-05" |
| **No target behind entry** | \`ExitMode = Target\`: if the target is not at least 1 tick above the planned entry, skip \`no-target\`. A fill that gaps past the target is handled by GX (target skipped, trail on; with \`TrailMode = None\` the stop and the flat-by manage it), as spec 11 §5. | port \`:209\`; spec 11 |
| **Break-even** | None. \`GxConfig.BreakEven = EBreakEven.Off\`. | Cat. PS-10 |
| **Time stop** | None beyond the session flatten. \`GxConfig.TimeStopBars = 0\`, \`GxConfig.TimeStopMinutes = 0\`, \`GxConfig.MaxHoldDays = 0\`. | Cat. PS-10 |
| **Session flatten** | 15:55 ET (GX \`FlatBy\`, \`GxConfig.FlatByHHMM = -1\`, early-close aware). | Prog §7.6 |
| **Pending stop-entry lifecycle** | As spec 11 §5 (I4). On each pending bar, first the fill check: while flat, \`armed && !GxArmed\` means the stop filled and was stopped out on the same bar (\`sandbox/_PS_01_BalanceBreakPullback.Strategy.CS:837\`); the attempt is used and nothing is re-armed. Then \`proposeSize\` for the pending bar; \`exitPlan\` again whenever \`q != m_restQty || !GxArmed\` (\`PS-01:1075\`). Re-send on each closed Data1 bar through \`(entryOpen() ? m_leStp : null)?.Send(trigger, m_q)\`. **Cancel** on a 5-minute close below the HL (\`c < p.price\`, \`hl-broken\`), on expiry after \`EntryValidBarsLong\` (2) new closed 5-minute bars (\`expired\`), or on a blocking gate at a resend bar: stop re-sending and call \`exitDisarm()\` when \`GxArmed\` (\`PS-01:788,1048\`; \`_CustomSignal.Strategy.CS:8119\`). | spec 11 §5; §14 item 7 |
| **Adds** | None. | Prog §7.7 |
| **GX configuration** | \`mkt.BarKind = EGxBarKind.Minute\`, \`mkt.BarMinutes = barMinutes(1)\`. \`GxConfig.InitialStop = EInitialStop.EntryProvided\`, \`GxConfig.TrailMode = ETrailMode.None\` (\`Target\`), \`GxConfig.SessionExit = ESessionExit.FlatBy\`, \`GxConfig.FlatByHHMM = -1\`, \`GxConfig.TimeStopBars = 0\`, \`GxConfig.TimeStopMinutes = 0\`, \`GxConfig.MaxHoldDays = 0\`, \`GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1\` (a no-op under \`SingleTarget\`, set for consistency), \`GxConfig.NewsExitMinutes = NewsExitMinutes\`, all set explicitly. \`GxOrderPrefix = "PS10"\`. Before every \`exitBar()\`, \`GxMinutesToNews = minutesToNews()\`. \`exitPlan\` with planned entry = the stop trigger. | Prog §7.1 |
| **Orders** | Entry: buy-stop \`PS10LE\` (\`m_leStp\`) / sell-stop \`PS10SE\` (\`m_seStp\`), \`Contracts.UserSpecified\`, quantity in \`Send\`; entry variable names stay within \`m_le\`, \`m_se\`, \`m_leStp\`, \`m_seStp\`, \`m_leLmt\`, \`m_seLmt\` (\`tests/SandboxCompile/Program.cs:1346\`). Exits belong to GX (\`createGxOrders\`, \`_CustomSignal.Strategy.CS:7557–7572\`): \`PS10LS\` / \`PS10SS\`, \`PS10LT1\` / \`PS10ST1\` (unused), \`PS10LT\` / \`PS10ST\`, \`PS10LX\` / \`PS10SX\`, \`PS10LF\` / \`PS10SF\`. The host creates no exit orders. | Prog §7.1 |
| **Same-bar precedence** | Prog §7.4. | Prog §7.4 |

### 5a. Short side, rule by rule (PROPOSED mechanical mirror; source long-only, §14 item 6)
| Item | Short rule |
|---|---|
| Migration | \`ibPoc − dev.poc >= MigrationAtrShort × atr\` at the LH's confirmation bar. |
| Pullback | First confirmed layer-0 pivot high labelled \`EPivotLabel.LH\`, confirmed after 11:00, with \`Math.Abs(p.price − L) <= δ\`, \`L = dev.val\` (\`EntryLevel = Vah\` mirrors to the VAL) or \`dev.poc\`; δ from \`DeltaMinTicksShort\` / \`DeltaAtrShort\`. |
| Entry | Sell-stop \`PS10SE\` (\`m_seStp\`) 1 tick below the confirming 5-minute bar's low, valid \`EntryValidBarsShort\` bars; cancel on a 5-minute close above the LH (\`c > p.price\`). |
| Stop | min(\`dev.vah + StopBufferTicksShort × tick\`, \`p.price + StopBufferTicksShort × tick\`), cost-floored. \`PS10SS\`. |
| Target | \`Session.rthLow − TargetIbShort × Session.IbRange\`; skip \`no-target\` if not at least 1 tick below the planned entry. \`Trail\`: above confirmed LHs through \`GxTrailHigh\`. |

## 6. Sizing, risk and M-PORT
- **Default: the #159 shared three-cap sizer** (Prog §7.8.1): \`SizingMode\` (\`ThreeCap\`), \`AllocationPct\` (0 = class default, 0.5 futures), \`RiskPct\` (0.01), \`MaxAdvPct\` (0.2), \`FixedContracts\` (2, mechanics only), \`AdvDataStream\` (0 = not set; the research chart sets \`AdvDataStream = 3\`, §2). \`sizerNeeds(SizerInputs.Of(...))\` is the first statement in \`StartCalc\`. Futures research runs use $100,000 capital and \`AllocationPct\` 0.50 (Prog §7.8.5).
- **Size** q = \`proposeSize(side, entry, structuralStop, widenedStop)\` (\`_CustomSignal.Strategy.CS:6516\`) at the arm and on every pending bar.
- **Skipped entries** are logged at Info with the reason, risk$ and the binding cap or rule.
- **M-PORT.** \`protected override string PortfolioFamily { get { return "PS"; } }\`. PS-10 never adds.

## 7. Session, news, holiday and roll handling
- **Windows.** RTH 5-minute closes; arms only on HLs confirmed after 11:00 ET and before the flat-by cut-off. The 09:30–09:45 block (Prog §7.6a) is always met.
- **Entry cut-off.** \`bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }\` (\`_CustomSignal.Strategy.CS:7939\`), every entry sent through \`(entryOpen() ? m_x : null)?.Send(\`. Only RTH 5-minute pivots arm, so no Globex entry is possible.
- **Flatten.** 15:55 ET; early closes from \`_CmeHolidays\` (an early close moves the cut-off and the flat-by; the IB is unchanged).
- **News.** Tier-1 \`EventBlackout\` −2/+10 min blocks new arms and resends; \`NewsExitMinutes\` (default 0 = off) through \`newsWindow()\`.
- **Holidays.** A no-RTH day has no developing RTH profile and no IB; no setup.
- **Rolls.** \`RollDetection = ERollDetection.Table\`, \`RollTableFromProfile = true\` (\`Off\` on a non-futures symbol); no arm on a roll-window day. The developing RTH profile and the IB POC live within one RTH session, so no level spans a splice; all state is cleared at the day reset.

## 8. Native inputs (header §17)
Individual native \`[Input]\` properties only. Multi-value choices are typed nested enums; defaults set in the constructor. Header §17 documents each input with Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned.

### 8.1 Target inputs
| Input | Type | Default | Units | Range | Fixed/Tuned | Purpose / effect |
|---|---|---|---|---|---|---|
| \`Side\` | enum \`ESide { Both, LongOnly, ShortOnly }\` | Both | — | Both, LongOnly, ShortOnly | Fixed | Direction filter |
| \`EntryLevel\` | enum \`EEntryLevel { Vah, Poc }\` | Vah | — | Vah, Poc | Sweep axis (Cat. PS-10) | Developing level the HL must touch (short: VAL / POC) |
| \`ExitMode\` | enum \`EExitMode { Target, Trail }\` | Target | — | Target, Trail | Variant (Cat. PS-10) | IB-extension target or EX-05 trail |
| \`MigrationStartHHMM\` | int | 1100 | ET HHMM | 1031–1530; invalid HHMM throws \`ArgumentException\` in \`StartCalc\` | Fixed (Cat. PS-10) | HLs must be confirmed strictly after this time |
| \`MigrationAtrLong\` / \`MigrationAtrShort\` | double | 3.0 | × ATR5 | > 0; sweep {2, 3} | Sweep axis (Cat. PS-10) | Minimum dev-POC migration from the IB-end POC |
| \`DeltaAtrLong\` / \`DeltaAtrShort\` | double | 0.10 | × ATR5 | ≥ 0 | Fixed (Cat. §2.1) | Proximity δ, ATR part |
| \`DeltaMinTicksLong\` / \`DeltaMinTicksShort\` | int | 2 | ticks | ≥ 0 | Fixed (Cat. §2.1) | Proximity δ, minimum |
| \`EntryValidBarsLong\` / \`EntryValidBarsShort\` | int | 2 | 5-minute bars | 1–12 | Fixed | Life of the pending stop |
| \`StopBufferTicksLong\` / \`StopBufferTicksShort\` | int | 1 | ticks | ≥ 0 | Fixed (Cat. PS-10) | Stop beyond VAL / HL |
| \`TargetIbLong\` / \`TargetIbShort\` | double | 0.5 | × IB range | > 0 | Fixed (Cat. PS-10) | Target beyond the session extreme |
| \`NewsExitMinutes\` | int | 0 | minutes | 0–120 | Fixed | Pre-release exit and entry window |
| \`NoEntryMinutesBeforeFlat\` | int | 25 | minutes | ≥ 0 | Fixed | Entry cut-off before flat-by |
| \`SizingMode\`, \`AllocationPct\`, \`RiskPct\`, \`MaxAdvPct\`, \`FixedContracts\`, \`AdvDataStream\` | as Prog §7.8.1 | ThreeCap, 0, 0.01, 0.2, 2, 0 | fractions / contracts / Data index | as Prog §7.8.1 | Fixed | #159 shared sizer |

\`\`\`csharp
public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
public enum EEntryLevel { Vah, Poc }                            // default Vah
public enum EExitMode { Target, Trail }                         // default Target
\`\`\`

Registered sweep = \`MigrationAtr\` ∈ {2, 3} × \`EntryLevel\` ∈ {Vah, Poc} → 4 cells (Cat. PS-10), per side (Prog §7.9 item 12). \`ExitMode = Trail\` is a variant, not a sweep cell.

### 8.2 Long / Short input pairs
Every numeric input that shapes a filter, stop or target is a Long/Short pair named \`XLong\` / \`XShort\`, with equal defaults (Prog §7.9 item 12). \`Side\`, \`EntryLevel\`, \`ExitMode\`, \`MigrationStartHHMM\` and the session / sizer inputs are shared.

## 9. Logging
Prog §8, prefix \`PS-10\`. Per-line \`File.AppendAllText\` through the base trace.
- \`PS-10 CFG …\` at the first \`CalcBar\`, including \`floorTicks\`, \`roll(Table)\`, \`MigrationAtr\`, \`EntryLevel\`, \`ExitMode\`, \`Side\`.
- \`PS-10 IB day() ibPoc() ibHigh() ibLow()\` once per session at the 10:30 bar.
- \`PS-10 PIVOT side() time() price() label() devPoc() devVah() devVal() migration() atr5() delta()\` at Verbose; \`PS-10 SIGNAL side() time() trigger() stop() target() migration()\` and \`journalArm\` / \`logSignal("PS-10", …)\` for every arm, traded or skipped.
- Skips through \`logSkip(reason, detail)\` (Info, rate-limited per reason per trading day): \`warmup\`, \`no-profile\`, \`no-ib-poc\`, \`no-migration\`, \`not-at-level\`, \`no-target\`, \`stop-beyond-entry\`, \`hl-broken\`, \`expired\`, \`roll-window\`, \`news\`, \`event-blackout\`, \`side-off\`, \`size-0\`, \`attempt-used\`, \`entry-cutoff\`. \`no-migration\` and \`not-at-level\` are Verbose per pivot and Info once per day.
- \`PS-10 EXIT reason() px() R() mfe() mae()\`.
- **Time formatting.** \`time()\` prints ET \`HH:mm\` with invariant formatting.
- Journal-level lines written from \`CalcBar\` are guarded once per day or on change (\`tests/SandboxCompile/Program.cs:405\`).

## 10. Test plan
- **Windows.** W-M (Prog §5.2); holdout from 2025-01-01 unseen.
- **Test (Cat. PS-10).** K-FL: shift the developing VAH ±0.5 × ATR5 (offline control). **Comparison:** the same pullback without the POC-migration filter (\`MigrationAtr\` = 0 arm, run offline). Kill: the filter adds < 0.05 R. Report the P-shaped short-covering days separately (Cat. "Fails when").
- **Off-MC tests** (new \`tests/Ps10Tests\`, PS-25 / PS-07 layout): pure \`internal static class _Ps10Rules\` outside \`#if !PS10_OFFMC\`; \`gen.sh\` copies the sandbox file into \`Generated/\`. Cases: IB POC read on the 10:30 bar; pivot confirmed at 11:00 rejected, at 11:05 accepted; migration exactly 3.0 × ATR5 accepted; migration not latched; δ = max(2 ticks, 0.10 × ATR5) at the boundary; \`EntryLevel = Poc\`; first qualifying HL only; trigger = confirming high + 1 tick; nearer-of stop; floor widening; \`no-target\`; expiry after 2 bars; \`hl-broken\` cancel; same-bar fill-and-stop; one attempt per day; day reset; ATR \`NaN\` in warm-up; ATR5 halt and missing-bar guards; short mirror. Source checks in \`tests/SandboxCompile/Program.cs\`: \`PortfolioFamily\`, no-cost-row Warning once, order names.
- **Native.** MultiCharts .NET64 compile and smoke run on EttienneMiniPC, @ES 1-minute (24h) + 5-minute (Data2) + daily (Data3, \`AdvDataStream = 3\`), Offline, data through 2024 only.

## 11. Acceptance criteria
Prog §6 plus the Cat. PS-10 kill (the migration filter adds < 0.05 R over the same pullback without it). \`catalogue-default\`. Per-side reporting (Prog §6 item 12).

## 12. Implementation checklist
- [ ] Rebuild \`sandbox/_PS_10_DevelopingPOCMigration.Strategy.CS\` in place (§14 item 8); keep \`[IOGMode(IOGMode.Disabled)]\`; drop \`Gate\`, \`entryGateNeeds\`, \`ExitMode\` (\`EGxPreset\`), \`honorExit()\`, \`RestingEntry\` / \`sandboxBook()\`, \`RangeProfiles.enabled\`, \`requireRing\` / \`lbBar\`. Never add the file to \`PLStudies.csproj\`.
- [ ] \`DevelopingSource = Own\`, \`OwnProfileWindow = Rth\` in \`Create()\` and re-applied in \`StartCalc\` before \`base.StartCalc()\`; \`RthProfile()\` for the developing POC / VAH / VAL; PRICEACTION on Data2 in \`Create()\` and \`StartCalc\`; Data2 read through \`HtfClosedBar(2, …)\`; \`IsExist(2)\` guard after \`exitBar()\`; daily ADV on Data3; ATR5 closed-bar loop, \`NaN\` in warm-up; RTH test by ET close time, not \`IsRth()\`; once-per-run \`ensureFloor()\`; event calendar in \`Create()\`; \`newsWindow()\`.
- [ ] IB POC at the 10:30 bar; 11:00 window; migration at the confirmation bar; δ; first HL; buy-stop trigger; nearer-of stop; target; pending lifecycle with \`exitDisarm()\`; short mirror (§4, §5, §5a).
- [ ] \`ExitMode\` Target / Trail with explicit \`FinalTargetUnit = ETriggerUnit.Points\`; PS-25 trail wiring; \`BreakEven = EBreakEven.Off\`; \`GxMinutesToNews = minutesToNews()\` before \`exitBar()\`; \`GxConfig.FlatByHHMM = -1\`; time stops 0.
- [ ] \`Side\` (nested \`ESide\`); Long/Short pairs; \`PortfolioFamily\` = \`"PS"\`; roll gate \`IsRollWindow(day) || rollOn(1)\`.
- [ ] Keep the sizer-batch requirements: \`sizerNeeds(...)\` first in \`StartCalc\`; six sizer \`[Input]\`s; \`proposeSize\` on the entry path; \`Contracts.UserSpecified\`; \`RollDetection = ERollDetection.Table\`; \`optionalCostFloor(1)\`.
- [ ] Replace \`hostGate(bool buy)\` / \`entryCutoff()\` with exactly \`bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }\`; send every entry through \`(entryOpen() ? m_leStp : null)?.Send(\` / \`(entryOpen() ? m_seStp : null)?.Send(\`. PS-10 moves from \`cutHosts\` to \`cutOwn\` (\`:381\`).
- [ ] \`SandboxCompile\` counts in the PS-10 PR (live on \`main\` @ \`68b4a94\`, counting run, 5978 checks passed): \`:203\` gate hosts found 80 (\`>= 80\`), \`:233\` gate hosts wired 87 (\`>= 87\`), \`:256\` resting-book \`books\` 35 (\`>= 35\`), \`:381\` \`cutHosts\` / \`cutOwn\` 74 / 40 (\`>= 70\` / \`>= 35\`), \`:445\` \`books\` 83 (\`>= 83\`), \`:982\` / \`:983\` \`flatBy\` / \`gx\` == 137, \`:986\` \`mf\` 12 (\`>= 12\`), \`:1058\` \`holds == 35 && byHeader == 11\`, \`:1317\` \`gateHosts\` 87 (\`>= 87\`), \`cutHosts\` 74 (\`>= 74\`), \`d2Hosts\` 102 (\`>= 100\`), \`:1352\` \`sideWired\` / \`sideHosts\` 11 / 13. Recompute at PR time. Dropping \`Gate\` / \`hostGate\` / \`entryCutoff()\` removes PS-10 from \`:203\`, \`:233\`, \`:1317\` \`gateHosts\` and \`cutHosts\`, and moves it from \`cutHosts\` to \`cutOwn\` at \`:381\`. Dropping \`sandboxBook()\` removes it from \`:445\` **and** \`:256\` (the port sets \`m_resting.On = true\`, \`:210\`). Unchanged: \`flatBy\` / \`gx\` (the port already selects \`ESessionExit.FlatBy\` and calls \`exitBar()\`), \`d2Hosts\` (guard stays), \`:1352\` (nested \`ESide\` is not counted). The \`:158\` range-profile check stops applying when \`RangeProfileAfter\` is dropped; the \`:154\` Own-RTH check and \`:855\` now apply. **Threshold arithmetic:** \`:203\`, \`:233\`, \`:256\`, \`:445\` and \`:1317\` \`gateHosts\` / \`cutHosts\` are exactly at threshold on \`68b4a94\`; the PR that takes a count below its threshold lowers it, naming the strategy. The Batch 5–8 rebuilds that merge first change these counts too.
- [ ] Add a dedicated PS-10 block to \`tests/SandboxCompile/Program.cs\` (PortfolioFamily, no-cost-row Warning once, order names, Data2 read through \`HtfClosedBar(2,\`, PRICEACTION on Data2, \`RthProfile()\`, no host exit orders, event calendar enabled, RTH test not \`IsRth()\`, ATR5 through \`HtfClosedBar(2,\` and no \`averageTrueRange(\`, \`IsExist(2)\` guard after \`exitBar()\`, \`ensureFloor\` once, \`exitDisarm()\` on cancel).
- [ ] Existing invariants: \`NoEntryMinutesBeforeFlat\` input, constructor default 25 and header §17 lines; \`:855\` Own source re-applied; \`:960\` \`exitBar()\` before any \`arm(\` / entry; \`:405\` Journal guard; sizer probe \`:690–707\` with \`AdvDataStream = 2\`.
- [ ] Header §17 per input; off-MC tests; native compile and smoke run.

## 13. Header mapping
Filter: developing (Own RTH) POC has migrated ≥ 3 × ATR5 above the IB-end POC, tested at the HL; after 11:00 ET. Entry: the first confirmed 5m HL within δ = max(2 ticks, 0.10 × ATR5) of the developing VAH; buy-stop 1 tick above the confirming bar, valid 2 bars. Stop: the nearer of dev VAL − 1 tick and HL − 1 tick, ≥ floor. Target: session high + 0.5 × IB range (variant: EX-05 trail). Flat by 15:55 ET. Short mirror.

## 14. Open questions / proposed defaults

**9 open questions.** All items are PROPOSED for Ettienne's confirmation; the Batch 9 scope is also open for confirmation.
1. **Developing profile — PROPOSED: the Own RTH developing profile \`RthProfile()\`** (\`DevelopingSource = Own\`, \`OwnProfileWindow = Rth\`), the same profile family as the RTH composites. Alternative: the port's \`RangeProfileAfter(1, m_open, now)\` range profile. (§3.)
2. **Migration test — PROPOSED: dev POC − IB-end POC ≥ 3.0 × ATR5 (sweep {2, 3}), tested at the HL's confirmation bar, not latched**; ATR5 = simple mean of 14 closed 5-minute true ranges (24-hour Data2). Alternative: latch the first time migration is reached. (§4 step 4.)
3. **Pullback level and proximity — PROPOSED: a confirmed 5-minute pivot low labelled HL whose price is within δ = max(2 ticks, 0.10 × ATR5) of the developing VAH** (catalogue §2.1 δ), VAH read at the confirmation bar. Alternative: the port's 1 × ATR band. (§4 step 4.)
4. **Start time — PROPOSED: only HLs confirmed on 5-minute bars closing strictly after 11:00 ET** (first: 11:05), entries end at the flat-by cut-off. (§4 step 3.)
5. **Trigger frame — PROPOSED: 5-minute pivots only**; the catalogue's 15m is not built as a separate arm. (§2.)
6. **Short side — PROPOSED: mechanical mirror (downward migration, LH within δ of the developing VAL), \`Side\` default \`Both\`** (source long-only; Prog §10 item 8). Alternative: long only. (§5a.)
7. **Entry order — PROPOSED: buy-stop 1 tick above the confirming 5-minute bar, valid 2 five-minute bars, cancelled on a 5-minute close below the HL**, one attempt per trading day consumed at the arm. Alternative: market next bar at the confirmation close. (§4 step 5, §5.)
8. **File — PROPOSED: rebuild in place.** Rebuild \`sandbox/_PS_10_DevelopingPOCMigration.Strategy.CS\`, keeping the file and class name. (Current code.)
9. **A2-18 — PROPOSED: not built in this rebuild**; record the sVWAP-lag variant B as a later variant and an offline comparison arm. (§1.)

## 15. Sources
Cat. PS-10, merged A2-18, §2.1–2.3; \`specs/strategies/00-programme-overview.md\` rev 1.46 §3–§8, §7.6a, §7.9; \`specs/strategies/11-ps-08-narrow-ib-extension.md\` §4–§5; \`specs/strategies/19-ps-09-ib-c-period-failure.md\` §3; \`specs/strategies/26-ps-15-lvn-traverse-after-acceptance.md\` (ATR5 guards, intra-bar order); \`/workspace/educator-notes/sandbox-studies/batch-02.md\` (PS-10); the *Strategy-planning phase* Page queue row 27; code on \`origin/main\` @ \`68b4a94\`: \`_VolumeProfileBase.Strategy.CS\`, \`_VolumeProfileFuturesBase.Strategy.CS\`, \`_CustomSignal.Strategy.CS\`, \`_GenericExit.Strategy.CS\`, \`_PriceActionEngine.Function.CS\`, \`_CmeSessionClock.Function.CS\`, \`sandbox/_PS_10_DevelopingPOCMigration.Strategy.CS\`, \`sandbox/_PS_01_BalanceBreakPullback.Strategy.CS\`, \`sandbox/_PS_07_OpenDrive.Strategy.CS\`, \`sandbox/_PS_16_LVNSlowApproach.Strategy.CS\`, \`sandbox/_PS_19_PoorHighRun.Strategy.CS\`, \`sandbox/_PS_24_OvernightBreak.Strategy.CS\`, \`sandbox/_PS_25_AcceptBeyondRail.Strategy.CS\`, \`tests/SandboxCompile/Program.cs\`, \`tests/RepoLintTests/Program.cs\`.

## 16. Traceability
| Rule | Where specified |
|---|---|
| Developing (Own) POC migrated ≥ 3 ATR5 above the IB-end POC | §3; §4 steps 2, 4; §14 items 1–2 |
| After 11:00 | §4 step 3; §14 item 4 |
| First pullback to within δ of dev VAH printing a 5m HL | §4 step 4; §14 items 3, 5 |
| Stop below dev VAL or HL − 1 tick, nearer, ≥ floor | §5 |
| Target session high + 0.5 × IB range, or EX-05 trail | §5; §8.1 \`ExitMode\` |
| Sweep migration {2, 3} × level {VAH, POC} | §8.1 |
| K-FL VAH shift, no-filter comparison, kill | §10; §11 |
| GX configuration, \`SandboxCompile\` counts | §5; §12 |
