# IND-01 · Volume profile indicator (`_IND_01_VolumeProfile`) — implementation spec

> **Percent, opacity and fraction inputs are 0–1 fractions** (`1` = 100%), per the standing rule from PR #200. `ValueAreaPct = 0.70`, `MaxWidthPct = 0.35`, `FillOpacity = 0.55`.

**Rev 1.2a (draft), Saturday 26 Dec 2026 (ET).** Applies Ettienne's correction of 2026-12-26 (t1052u): `_IND_01_VolumeProfile.Indicator.CS` lives **only in the repo root**, like `_VolumeProfileBaseLog.Indicator.CS`, and is added to `PLStudies.csproj` with `<Compile Include>`; the reference copy under a separate `indicators` folder that Rev 1.1 had added is dropped. Everything else is unchanged from Rev 1.2.

**Rev 1.2 (draft), Saturday 26 Dec 2026 (ET).** Resolves Coder's technical review of Rev 1.1: B3 (`TickLadder` deferred from v1, enum kept with a startup `Warning` and `BarUniform` fallback, futures guard kept, §2), B4 (`VisibleRange` by time `[LeftTime, RightTime]`, no `PointX2BarIndex`, dense bins, debounce and bar cap, §4.5), `f-tod` bucket sums and call order (§5.1), RTH from `profile.exchangeRth` for non-equity-index futures (§4, §4.1), `FuturesGlobexRth` scope and after-hours slice placement (§4.7), native check settings (§9.2), the `Accumulator.Add` `l <= 0` skip (§2) and bar-close developing updates (§7).

**Rev 1.1 (draft), Saturday 26 Dec 2026 (ET).** Applies Ettienne's confirmed choices from 2026-12-26 (t1047u): a typed `ECustomWindowsPreset` input with futures and stock presets for `CustomWindows` (§4.7); `BarUniform` confirmed as the default profile spread (§2); file placement in the repo root (the reference-copy part of this choice was later withdrawn, see Rev 1.2a). Rev 1.0 text is otherwise unchanged.

**Rev 1.0 (draft), Saturday 26 Dec 2026 (ET).** Docs only. Base: `origin/main` @ `8cd21c9`. Shared drawing and host rules: [00-custom-draw-foundation.md](00-custom-draw-foundation.md) (IND-00). Requested by Ettienne on 2026-12-26 (t1043u): a volume profile indicator based on **our** volume profiles, not the standard MultiCharts volume profile, with an option to render profiles from normalized time-of-day (`f-tod`) volume. Window decisions: t1045u (session-driven windows) and t1046u (a `CustomWindows` setting with several non-uniform ET start/end slices for overnight, market open, the general trading day and the close).

Target file: `_IND_01_VolumeProfile.Indicator.CS` (class `_IND_01_VolumeProfile : IndicatorObject, IChartCustomDrawer`, `[SameAsSymbol(true)]`, `[UpdateOnEveryTick(false)]`), plus the IND-00 helper and host. File placement (IND-00 §3): `_IND_01_VolumeProfile.Indicator.CS` lives only in the **repo root**, like `_VolumeProfileBaseLog.Indicator.CS`, and is added to `PLStudies.csproj` as `<Compile Include>`.

## 1. Purpose

Show on the chart the same volume profiles the strategies compute, so Ettienne can see POC, value area, HVNs, LVNs and naked POCs where the strategies see them, compare session shapes across the trading day, and compare raw volume with time-of-day-normalized volume.

## 2. Profile source: our own profiles

- The indicator builds profiles with `_ProfileMath.Accumulator` (the VPB-1 "Own" bar engine). It does **not** read or draw MultiCharts' built-in `IndicatorObject.VolumeProfile`.
- `Accumulator.Add(barIndex, time, o, h, l, c, volume, mode)` distribution modes. Note (Rev 1.2 nit): `Accumulator.Add` returns without adding a bar when `h < l || l <= 0` (`_ProfileMath.Function.CS:328`), so bars with a non-positive low (a negative-price futures edge case) are skipped by the profile engine; the indicator counts such bars and shows their count in the badge tooltip / log once at `Info`.

| `EVpDistribution` input | `Accumulator` mode | Meaning |
|---|---|---|
| `BarUniform` (default, confirmed by Ettienne 2026-12-26, t1047u) | 2 | Bar volume spread evenly over the rows from low to high (the weekly-profile convention, `WeeklyProfileConfig.distribution = 2`). |
| `Close` | 1 (any value other than 2 or 3) | Whole bar volume at the close row. |
| `Typical` | 3 | Whole bar volume at the typical price `(h + l + c) / 3`. |

- `ProfileSource` (`EVpSource`):
  - `OwnBars` (default): bar volume as above.
  - `TickLadder` (**deferred from v1**, Rev 1.2, B3): per-bar ladders from `_BarLadderStore` (`LadderBar.total` per row, `_BarLadderStore.Dense`), added with `Accumulator.AddRow`. The footprint feed for `_BarLadderStore` is hosted by `private` members of `_CustomSignal`, and IOG is not available to indicators, so v1 does not run it. The enum value stays: in v1, `ProfileSource = TickLadder` logs one startup `Warning` ("TickLadder is not available in v1; using BarUniform") and the indicator runs with `BarUniform`; the badge shows `LADDER→BARUNIFORM`. This is a footprint source, so the futures rule still applies (IND-00 §8 rule 4): on a futures chart with Build Volume On = Tick Count, log `Error` and throw at `StartCalc()` (checked with `_OrderFlow.FlowEngine.VolumeBasisError` and `_IndicatorHostHelper.VolumeBasisOf`); on stocks, forex and other non-futures, Tick Count is allowed with no exception and no warning. **v2:** once an F-OF host is extracted, bars without a ladder fall back to `OwnBars` distribution with badge `LADDER*`, and `f-tod` scales each ladder row by its bar's `f-tod` weight before `AddRow`.
- Value area: `_ProfileMath.ValueAreaExpansion(vols, ValueAreaPct, out lo, out hi, out poc)` on the dense grid from `Accumulator.Dense` (or `_ProfileMath.ToDense`). `ValueAreaPct` default `0.70`, the same as `_VolumeProfileBase.DEFAULT_VALUE_AREA_PERCENT`.
- HVN / LVN: `_ProfileMath.Prominence(vols, NodeProminence, hvn, lvn)`; `NodeProminence` default `0.12` (the DVP `nodeProm` default).
- Tick size: `InstrumentProfile.tick`.

## 3. Calculation vs drawing window

- **Calculation window** `[start, end]`: the bars whose volume enters the profile, set by `ProfileWindow` (§4).
- **Drawing width**: the histogram grows rightward from the window's first bar, up to `MaxWidthPct` of the window's own pixel width (default `0.35`). The longest row of that profile gets the full width; other rows scale linearly.
- Right-anchored windows (`CompositeN`, `VisibleRange`) grow leftward from the right edge of the view, inside `RightMarginPx` plus a width of `RightAnchorWidthPct` (default `0.20`) of the view width.
- `CustomWindows` scales each slice by its own width (§4.7).

## 4. Profile windows (`EProfileWindow`)

All boundaries are in ET on the `InstrumentProfile` clock and the CME / NYSE calendars (IND-00 §7.1), not the chart template's session breaks. Bars are close-stamped: a bar belongs to a window `(start, end]` when its ET time is after `start` and at or before `end`, the same rule as `_CmeSessionClock.IsRthValueBarEt`.

| Value | Window | Default |
|---|---|---|
| `RthSession` | the instrument's own RTH from `profile.exchangeRth` (09:30–16:00 ET for equity-index futures and stocks / ETFs; the `RthRows` exchange RTH for CL / GC / ZN / 6E and other roots), converted to ET, early-close aware | **default** |
| `GlobexDay` | 18:00 ET previous evening → 17:00 ET trade day | |
| `Weekly` | Sunday 18:00 ET → Friday 17:00 ET | |
| `CompositeN` | rolling `N`-session composite of completed sessions | |
| `VisibleRange` | the bars currently visible in the viewport | |
| `EveryNBars` | fixed buckets of `N` bars | |
| `CustomWindows` | several non-uniform ET slices from the `CustomWindowsPreset` preset, or from `CustomWindowsSpec` when the preset is `Custom` | |

### 4.1 `RthSession`

- Futures: bars with ET time in `(rthStartEt, rthValueEndEt]` on the Globex trade date, where `rthStartEt` and the normal `rthValueEndEt` come from `profile.exchangeRth` converted from exchange time to ET (IND-00 §7.1). For ES / NQ / MES / MNQ this is `(09:30, 16:00]`; for CL / MCL, GC / MGC, ZN and 6E it is their own `RthRows` window (for example CL 09:00–14:30 ET). On an early-close day the end is the earlier of that end and the early close from the product's calendar (`RthValueEndEt`; 13:15 ET for CME equity-index early closes). Works on a 24-hour Globex chart because the window is taken from the clock, not from session breaks. `profile.exchangeRth` is available only after `InstrumentStreams.FirstBar` on the first `CalcBar` (IND-00 §7.1).
- Days with no RTH (`IsNoRthDay`) produce no RTH profile.
- Stocks / ETFs: the profile RTH split (`exchangeRth.start` to `exchangeRth.valueEnd`), NYSE early closes from `_NyseHolidays.Rules.EarlyCloseEt`.

### 4.2 `GlobexDay`

- Futures: from the Globex open (18:00 ET) of the previous evening to 17:00 ET of the trade date; trade-date key from `_CmeSessionClock.GlobexDateEt`. On a holiday halt day the window ends at the halt (`HolidayHaltEt`). Closed days produce no profile.
- Non-futures without an overnight session: the window is the instrument's full trading session for the day; the badge shows `SESSION`.

### 4.3 `Weekly`

- Sunday 18:00 ET → Friday 17:00 ET for futures; Monday open → Friday close for non-futures.
- Roll policy follows `_WeeklyProfiles`: a week containing a roll is split, the pre-roll part is marked `crossesRoll`, and the post-roll part starts a new partial week. The indicator marks such weeks with the roll marker (§6.7) rather than hiding them.

### 4.4 `CompositeN`

- The last `CompositeSessions` (default 3) **completed** sessions of the `CompositeSource` kind (`RthSession` default, or `GlobexDay`), matching the strategies' `Composite(1, n)` (PS-02 balance uses `Composite(1, n)`; OF-01 targets use `Composite(1, TargetProfileSessions)`).
- A composite never spans a roll: if a roll falls inside the `N` sessions, the composite starts after the roll and the badge shows `ROLL-CUT`.
- Drawn right-anchored (§3), updated when a session completes.
- `CompositeIncludeDeveloping` (default false) adds the current developing session.

### 4.5 `VisibleRange`

- Built from the published per-bar records whose time lies in the visible time range `[LeftTime, RightTime]`, taken from `Point2ChartPoint` at `DrawRect.Left` and `DrawRect.Right` and clamped to `[firstRecord.Time, lastRecord.Time]` (IND-00 §6.1). Rev 1.2 (B4): no `PointX2BarIndex` / bar-index range is used.
- Recomputed in `Draw` when the viewport changes; cached by `(LeftTime, RightTime, publishedCount)` (IND-00 §4.3).
- UI-thread performance (IND-00 §4.3): accumulation uses a dense price-bin array, not a `SortedDictionary`; viewport changes are debounced; at most `VisibleRangeMaxBars` bars (default 20,000) are accumulated per paint, with even striding beyond that and badge `SAMPLED`. Records are read from the chunked append-only store (IND-00 §4.2).
- Drawn right-anchored.

### 4.6 `EveryNBars`

- Buckets of `EveryNBarsCount` bars (default 30), counted from the first bar of the chart, or from each session start when `EveryNBarsResetAtSession` is true (default true; session = Globex trade day for futures, trading day otherwise).

### 4.7 `CustomWindows` (Ettienne, t1046u)

Purpose: look at volume profiles around the market open, the general trading day, the close, and possibly the overnight session — several profiles per day that are **not** uniform in size but sized by time of day.

**Preset input `CustomWindowsPreset`** (typed enum `ECustomWindowsPreset`, confirmed by Ettienne 2026-12-26, t1047u):

| Value | Slice list (ET) | Use |
|---|---|---|
| `Auto` (default) | `FuturesGlobexRth` on futures; `EquitiesExtendedRth` on stocks / ETFs | Picks the preset from the `InstrumentProfile` asset class (`EAssetClass.Future` → `FuturesGlobexRth`; `EAssetClass.Stock` → `EquitiesExtendedRth`). Other non-futures classes (for example spot FX) use `FuturesGlobexRth`, and slices outside the instrument's session are skipped by rule 7. The startup `Info` line names the preset actually used. |
| `FuturesGlobexRth` | `"18:00-09:30,09:30-10:30,10:30-15:00,15:00-16:00"` | overnight / open / midday / close. This is the **equity-index ET preset** (Rev 1.2): its slices follow the equity-index RTH 09:30–16:00 ET. The 16:00–17:00 ET futures settlement / maintenance period is intentionally not covered by any slice. On non-equity-index futures (CL, GC, ZN, 6E), whose exchange RTH differs, the slices are still these ET clock times; use `Custom` with slices around that root's RTH if needed. |
| `EquitiesExtendedRth` | `"04:00-09:30,09:30-10:30,10:30-15:00,15:00-16:00,16:00-20:00"` | pre-market / open / midday / close / after-hours. Works on extended-hours charts such as SPY (Default SPY session template 04:15–20:00) and on RTH-only charts, where the empty pre-market and after-hours slices contain no bars and are simply skipped (rule 7). |
| `EquitiesRthOnly` | `"09:30-10:30,10:30-15:00,15:00-16:00"` | open / midday / close |
| `Custom` | `CustomWindowsSpec`, parsed verbatim | any user list |

**Input `CustomWindowsSpec`** (string), default `"18:00-09:30,09:30-10:30,10:30-15:00,15:00-16:00"`. Read only when `CustomWindowsPreset = Custom`; otherwise ignored. The preset lists use the same grammar and rules below.

Futures preset `FuturesGlobexRth`:

| Slice | Times (ET) | Meaning |
|---|---|---|
| 1 | 18:00–09:30 | overnight (wraps midnight) |
| 2 | 09:30–10:30 | market open |
| 3 | 10:30–15:00 | general trading day |
| 4 | 15:00–16:00 | close |

Stock preset `EquitiesExtendedRth`:

| Slice | Times (ET) | Meaning |
|---|---|---|
| 1 | 04:00–09:30 | pre-market |
| 2 | 09:30–10:30 | market open |
| 3 | 10:30–15:00 | general trading day |
| 4 | 15:00–16:00 | close |
| 5 | 16:00–20:00 | after-hours |

`EquitiesRthOnly` is slices 2–4 of the stock preset.

**Grammar:** `spec := window ("," window)*`, `window := HH:mm "-" HH:mm ["@" label]`. Times are 24-hour ET. An optional `@label` (letters, digits, spaces; up to 16 characters) names the slice in its badge; without it the badge shows the times. Whitespace around tokens is ignored. 1 to 8 windows.

**Rules:**
1. **Half-open in clock terms, close-stamped bars:** a bar belongs to slice `(start, end]` by its ET close time. Adjacent slices that share a boundary (…–10:30, 10:30–…) therefore never share a bar.
2. **Wrap-around:** `start > end` means the slice crosses midnight (for example `18:00-09:30`). It belongs to the trade date on which it ends. `start == end` is invalid.
3. **Trade-date anchor:** a slice is placed on the trade date whose RTH it precedes or contains. For futures, slices that start at or after 18:00 ET belong to the next trade date. For stocks / ETFs, the after-hours slice `16:00-20:00` (and any slice that starts at or after the RTH end and before midnight) is placed on the **same** trade date as the RTH it follows; pre-market slices (`04:00-09:30`) belong to the trade date of the RTH they precede.
4. **Early-close clamping:** on an early-close day, a slice end later than the day's early close (futures: `RthValueEndEt`; stocks: NYSE early close) is clamped to that close; a slice that starts at or after the early close is skipped for that day. A holiday halt clamps the same way. No-RTH days skip slices that lie inside RTH; overnight slices are kept.
5. **Overlaps:** overlapping slices are allowed (each is built independently) and logged once at `Info`.
6. **Invalid spec:** empty, bad token, bad time, `start == end`, more than 8 windows → log `Error` naming the token and throw `ArgumentException` in `StartCalc()`.
7. **Slices outside the chart session:** a slice that contains no bars, because it lies outside the instrument's or the chart's session (for example pre-market and after-hours on an RTH-only stock chart), is not drawn.

**Per-window width scaling:** each slice's histogram width is `MaxWidthPct` of **that slice's own** pixel width, with a floor of `MinProfileWidthPx` (default 24 px) so a narrow open or close slice stays readable next to a wide midday or overnight slice. If the slice is narrower than `MinProfileWidthPx`, the histogram may extend past the slice end by up to `MinProfileWidthPx`, but never into the next slice's first `MinProfileWidthPx` pixels when `CustomKeepSlicesSeparate` is true (default true); otherwise it is capped at the slice width.

**Per-window colours:** `CustomWindowColor1` … `CustomWindowColor4` (defaults SteelBlue, DarkOrange, SeaGreen, MediumVioletRed); slices 5–8 reuse colours 1–4. `CustomColorByWindow` (default true) turns this on; when false all slices use `ProfileColor`.

## 5. Volume weighting (`EVolumeWeightMode`)

| Value | Weight of a bar |
|---|---|
| `Raw` (default) | `barVolume` |
| `FTodNormalized` | `barVolume / median_tod(bucket)` |

### 5.1 `f-tod` definition

- `median_tod(bucket)` is the M-TOD median of the same time-of-day bucket over the prior **completed** sessions, from `_TodNormaliser` with `metrics = ETodMetric.Volume`, `sessions = FTodSessions` (default 20), `minSessions = FTodMinSessions` (default 10), `bucketMinutes = FTodBucketMinutes` (default 1).
- **Bucket sums (Rev 1.2):** `_TodNormaliser` stores, per session and bucket, the **sum** of the bar values in that bucket (`m_cur[k][bucket] += v`, `_TodNormaliser.Function.CS:149`). When a bucket holds more than one bar (because `FTodBucketMinutes` is larger than the bar period, or on sub-minute bars), the pool median is a median of bucket sums, not of single-bar volumes, and dividing one bar by it would understate the multiplier and break the `5.0` cap. Rule: `FTodBucketMinutes` must be ≤ the Data1 bar period in minutes. If the bar period is shorter than `FTodBucketMinutes` (including sub-minute bars), the bucket median is divided by `barsPerBucket = FTodBucketMinutes / barPeriodMinutes` before it is used as the per-bar median. `barPeriodMinutes` is the Data1 resolution in minutes (seconds / 60 for second bars).
- **Call order (Rev 1.2):** on each closed bar the indicator first calls `_TodNormaliser.Add(...)` for that bar (which closes the previous session into the history when the session changes), then reads `VolumePool(minuteOfSession)`. `VolumePool` returns completed sessions only, so the current bar never enters its own median, and the first bar of a new session already sees the session that just completed.
- Bucket key: minutes since the session open, as the futures base computes it (`todMinuteOfSession`: ET minute of day minus the Globex open 18:00, plus 1440 when negative). For non-futures the session open is the profile session start.
- The median is read from `_TodNormaliser.VolumePool(minuteOfSession)` (the bucket's values from the last completed sessions, oldest first) and the median is computed from that pool. `Median(ETodMetric.Volume)` is not used, because it reports the median for the last closed bar's bucket and is marked invalid when that bucket's spread is zero.
- **Causal:** the weight of a bar uses the pool as it stood when that bar closed (prior completed sessions only). The indicator stores each bar's weight when the bar closes, so later sessions never change an earlier profile.

### 5.2 Guardrails (mandatory)

1. **Warmup:** while a bucket has fewer than `FTodMinSessions` (10) valid sessions, that bar uses raw weight; the profile badge shows `F-TOD*` when any bar in the profile fell back.
2. **Half-days and holidays:** sessions flagged half-day are excluded from the norms, as in `_TodNormaliser` (`TodSample.halfDay`). Futures flag = `IsNoRthDay(sessionDate) || HolidayHaltEt(sessionDate) != null || RthEarlyCloseEt(sessionDate) != null` (the futures base `todHalfDay`). Stocks use NYSE holidays and `_NyseHolidays.Rules.EarlyCloseEt`.
3. **Cap:** the multiplier `m = barVolume / median_tod` is capped at `FTodMaxMultiplier` (default `5.0`); the weight is `min(m, FTodMaxMultiplier) × median_tod`. A zero or missing median falls back to raw weight for that bar.
4. **Zero-volume bars** add nothing.
5. **Badge:** every profile shows its active mode: `RAW`, `F-TOD`, or `F-TOD*` (fallback used).

### 5.3 Rescaling

`FTodRescaleToRawTotal` (default true): after weighting, multiply all `f-tod` row values of a profile by `rawTotal / ftodTotal`, so the profile's total equals its raw total and bar lengths stay comparable between modes. Shape, POC and value area are unaffected by the rescale.

### 5.4 Comparison outline

`ShowComparisonOutline` (default false): draws the **other** mode's histogram as an outline (no fill) over the active one, using the same width scale (after rescaling when enabled), with its own POC tick. This lets Ettienne compare Raw and `f-tod` POC, value area and HVNs on the same session. Outline colour `ComparisonOutlineColor` (default DimGray).

### 5.5 Is `f-tod` useful?

Yes, as an opt-in view. Dividing by the time-of-day median removes the predictable open and close volume spikes, so midday balance, HVNs / LVNs and value migration show more clearly, especially on 24-hour Globex profiles. Raw volume stays the default because traded contracts are what the strategies and standard profiles use, and `f-tod` can move POC / VAH / VAL and is noisier in thin overnight buckets, around rolls and news, and during warmup.

## 6. Visual layers

| Layer | Input | Default | Drawing |
|---|---|---|---|
| Histogram rows | `ShowHistogram` | true | Filled rectangles, `BeforeSeries`. Inside-VA rows `ValueAreaColor`, outside-VA rows `ProfileColor`, opacity `FillOpacity` (0.55). |
| POC line | `ShowPoc` | true | Horizontal line across the histogram width, `PocColor` (default Red), width `PocWidthPx` (2). |
| Naked POC extension | `ShowNakedPoc` | true | From the profile end, extend the POC right until a later bar's range touches it within `NakedPocTickTolerance` ticks (default 1, as `_VolumeProfileBase`), or to the right edge if untouched. Colour `NakedPocColor` (Goldenrod). |
| VAH / VAL lines | `ShowValueAreaLines` | true | `ValueAreaLineColor` (default DarkSlateGray). |
| VA box shading | `ShowValueAreaBox` | false | Shaded rectangle between VAL and VAH over the window, opacity `ValueAreaBoxOpacity` (0.10). |
| HVN / LVN markers | `ShowNodes` | true | Small triangles at HVN peaks (`HvnColor`, LightGreen) and LVN troughs (`LvnColor`, Red) at the histogram edge. |
| Developing profile | `ShowDeveloping` | true | The current unfinished window drawn with `DevelopingOpacity` (0.35) and a dashed outline. |
| Roll marker | `ShowRollMarkers` | true | Vertical dashed line at a roll bar inside or between profiles, label `ROLL`. |
| Mode badge | `ShowBadge` | true | `RAW` / `F-TOD` / `F-TOD*`, window label, and `LADDER→BARUNIFORM` (v1 `TickLadder` fallback; `LADDER*` in v2) / `ROLL-CUT` / `SESSION` / `SAMPLED` tags. |
| Comparison outline | `ShowComparisonOutline` | false | §5.4. |

`MaxProfilesRendered` (default 20): only the newest N completed profiles (plus the developing one) are kept for drawing; `VisibleRange` and `CompositeN` draw one profile.

`ProfileSide` (`EVpSide`: `Left` default, `Right`): `Left` grows from the window start; `Right` grows leftward from the window end.

## 7. Calculation flow

1. `StartCalc()`: validate inputs; start the instrument streams (`InstrumentStreams.Start`, IND-00 §7.1 step 1) and create the host; on the first `CalcBar`, finish the profile (`FirstBar`) before session windows are assigned; configure `_TodNormaliser` if `WeightMode = FTodNormalized` or `ShowComparisonOutline`; if `ProfileSource = TickLadder`, apply the futures guard and the v1 `Warning` + `BarUniform` fallback (§2). The class uses `[UpdateOnEveryTick(false)]`: developing profiles update at bar close (IOG does not apply to indicators).
2. `CalcBar()` on each closed bar:
   - add the bar to the ring and the per-bar record list (time, ET time, trade date, OHLCV, ladder rows if used, roll flag);
   - feed `_TodNormaliser` and store the bar's `f-tod` weight from the current pool;
   - assign the bar to its window(s) for the selected `ProfileWindow`;
   - when a window closes, build its profile (`Accumulator`, dense grid, POC, VA, nodes) for the active mode, and for the other mode when `ShowComparisonOutline`;
   - update the developing profile;
   - update naked-POC touch state;
   - publish the render snapshot.
3. `Draw`: IND-00 paint rules; cull by viewport; merge sub-pixel rows; draw layers in order: VA box, histogram, comparison outline, POC / VA lines, naked POC, nodes, markers; labels and badges in `BeforeFGShapes`.

Memory: per-bar records are compact (about 64 bytes plus ladder rows when used). `MaxHistoryRecords` (default 60,000 bars) caps them.

## 8. Inputs (header §17 blocks)

Each input is documented in the header with Purpose, Default, Units, Range, Effect, Interactions, and Fixed or research-tuned.

| Input | Type | Default | Units | Range |
|---|---|---|---|---|
| `ProfileWindow` | `EProfileWindow` | `RthSession` | enum | listed values |
| `ProfileSource` | `EVpSource` | `OwnBars` | enum | `OwnBars`, `TickLadder` |
| `Distribution` | `EVpDistribution` | `BarUniform` (confirmed) | enum | `BarUniform`, `Close`, `Typical` |
| `WeightMode` | `EVolumeWeightMode` | `Raw` | enum | `Raw`, `FTodNormalized` |
| `ValueAreaPct` | double | 0.70 | fraction | 0.50–0.95 |
| `NodeProminence` | double | 0.12 | fraction of max row | 0.01–0.50 |
| `MaxWidthPct` | double | 0.35 | fraction of window width | (0, 1] |
| `RightAnchorWidthPct` | double | 0.20 | fraction of view width | (0, 1] |
| `ProfileSide` | `EVpSide` | `Left` | enum | `Left`, `Right` |
| `CompositeSessions` | int | 3 | sessions | 1–50 |
| `CompositeSource` | `EProfileWindow` | `RthSession` | enum | `RthSession`, `GlobexDay` |
| `CompositeIncludeDeveloping` | bool | false | — | — |
| `VisibleRangeMaxBars` | int | 20000 | bars | 1000–60000 |
| `EveryNBarsCount` | int | 30 | bars | 2–5000 |
| `EveryNBarsResetAtSession` | bool | true | — | — |
| `CustomWindowsPreset` | `ECustomWindowsPreset` | `Auto` | enum | `Auto`, `FuturesGlobexRth`, `EquitiesExtendedRth`, `EquitiesRthOnly`, `Custom` |
| `CustomWindowsSpec` | string | `18:00-09:30,09:30-10:30,10:30-15:00,15:00-16:00` | ET times | §4.7 grammar; read only when `CustomWindowsPreset = Custom` |
| `CustomKeepSlicesSeparate` | bool | true | — | — |
| `CustomColorByWindow` | bool | true | — | — |
| `MinProfileWidthPx` | int | 24 | px | 4–200 |
| `FTodSessions` | int | 20 | sessions | 2–100 |
| `FTodMinSessions` | int | 10 | sessions | 2–`FTodSessions` |
| `FTodBucketMinutes` | int | 1 | minutes | 1–60 |
| `FTodMaxMultiplier` | double | 5.0 | multiplier | 1–50 |
| `FTodRescaleToRawTotal` | bool | true | — | — |
| `ShowComparisonOutline` | bool | false | — | — |
| `ShowHistogram` | bool | true | — | — |
| `ShowPoc` | bool | true | — | — |
| `ShowNakedPoc` | bool | true | — | — |
| `NakedPocTickTolerance` | int | 1 | ticks | ≥ 0 |
| `ShowValueAreaLines` | bool | true | — | — |
| `ShowValueAreaBox` | bool | false | — | — |
| `ShowNodes` | bool | true | — | — |
| `ShowDeveloping` | bool | true | — | — |
| `ShowRollMarkers` | bool | true | — | — |
| `MaxProfilesRendered` | int | 20 | profiles | 1–500 |
| `FillOpacity` | double | 0.55 | fraction | 0–1 |
| `ValueAreaBoxOpacity` | double | 0.10 | fraction | 0–1 |
| `DevelopingOpacity` | double | 0.35 | fraction | 0–1 |
| `PocWidthPx` | int | 2 | px | 1–6 |
| `ProfileColor`, `ValueAreaColor`, `PocColor`, `NakedPocColor`, `ValueAreaLineColor`, `HvnColor`, `LvnColor`, `ComparisonOutlineColor`, `CustomWindowColor1..4` | Color | §4.7, §6 | — | — |
| `RightMarginPx`, `LabelFontSize`, `ShowBadge`, `LogFileName`, `MaxHistoryRecords` | — | IND-00 §9; `MaxHistoryRecords` 60000 | — | — |

All inputs are research-tunable display settings; none is a trading parameter.

## 9. Test plan

### 9.1 Unit tests (`tests/IndicatorDrawTests/`)

| Id | Check |
|---|---|
| VP-T1 | `Accumulator` profiles from fixed bars equal a hand-computed histogram for each distribution mode. |
| VP-T2 | POC / VAH / VAL from `ValueAreaExpansion` at 0.70 match `_ProfileMath` directly. |
| VP-T3 | `RthSession` membership on a 24-hour series: first bar after 09:30 included, 16:00 bar included, 16:01 excluded; early-close day ends at `RthValueEndEt`; no-RTH day gives no profile; CL, GC, ZN and 6E use their `profile.exchangeRth` windows converted to ET, not 09:30–16:00. |
| VP-T4 | `GlobexDay` key across 18:00 ET; holiday halt ends the window. |
| VP-T5 | `Weekly` roll split marks `crossesRoll`. |
| VP-T6 | `CompositeN` uses completed sessions only and cuts at a roll. |
| VP-T14 | `VisibleRange` selects records by `[LeftTime, RightTime]` clamped to the record range; dense-bin result equals the `Accumulator` result for the same bars; bar cap sets `SAMPLED`. |
| VP-T7 | `CustomWindowsSpec` parser: default parses to 4 slices; wrap-around flag; labels; invalid tokens throw; 9 windows rejected. |
| VP-T7c | Trade-date placement: futures overnight slice belongs to the next trade date; equities `16:00-20:00` after-hours slice belongs to the same trade date as the RTH it follows. |
| VP-T7b | Presets: `Auto` → `FuturesGlobexRth` (4 slices) on a future and `EquitiesExtendedRth` (5 slices) on a stock / ETF; each named preset gives its exact list; `Custom` parses `CustomWindowsSpec` verbatim; preset lists pass the same validation; empty pre/post slices on an RTH-only stock series are skipped. |
| VP-T8 | Custom slice membership: boundary bar 10:30 belongs to the slice ending 10:30 only; early-close clamping and skipping. |
| VP-T9 | Per-slice width: narrow slice gets `MinProfileWidthPx`; wide slice gets `MaxWidthPct` of its width. |
| VP-T10 | `f-tod`: causal median, fallback under 10 sessions with `F-TOD*`, half-day exclusion, cap at 5.0, rescale keeps totals equal; bucket sums: `FTodBucketMinutes` > bar period divides the median by `barsPerBucket`; `Add` before `VolumePool` at a session change. |
| VP-T11 | Naked POC ends on the first later touch within tolerance. |
| VP-T12 | v1 `TickLadder`: one startup `Warning` and `BarUniform` fallback; futures Tick Count + `TickLadder` → guard `Error` and throw; non-futures Tick Count → no error. `Accumulator.Add` skip of `l <= 0` bars is counted. |
| VP-T13 | Source scan: no use of `VolumeProfile` built-in collection; IND-00 F-T11 scans. |

### 9.2 Native visual checklist (EttienneMiniPC, 2024 data)

1. `@ES` 5-minute, 2024-11-05 → 2024-12-31, Build Volume On = Trade Volume: `RthSession` profiles per day; compare POC / VAH / VAL with a strategy on the futures base whose profiles use the Own bar engine with the same spread: `DevelopingSource = EDevelopingSource.Own`, `DevProfileSourceMode = EDevProfileSourceMode.BarUniform`, the same tick size, and `ValueAreaPercent = 0.70`, for the same sessions. (The strategy defaults are `DevelopingSource = MultiCharts` and `DevProfileSourceMode = Auto`, which are not comparable with `BarUniform`.)
2. Same chart, `GlobexDay`, `Weekly`, `CompositeN` (3), `EveryNBars` (30), `VisibleRange` (scroll and zoom).
3. `CustomWindows` with `CustomWindowsPreset = Auto`: four slices per day on `@ES`, overnight wrapping midnight, narrow open and close slices readable.
3a. `PLTR` or SPY with `Auto` (stock preset, five slices) on an extended-hours chart and on an RTH-only chart; `EquitiesRthOnly` and `Custom`.
4. `WeightMode = FTodNormalized`: badges `F-TOD` / `F-TOD*`; `ShowComparisonOutline` shows Raw outline.
5. `PLTR` 1-minute: RTH profiles; `TickLadder` on Tick Count: one v1 `Warning`, `BarUniform` fallback, no error.
6. `@ES` with `TickLadder` and Build Volume On = Tick Count: `Error` and startup exception. With Trade Volume: one v1 `Warning` and `BarUniform` fallback.
7. IND-00 §10.2 items.

## 10. Decisions and open points

### 10.1 Confirmed decisions (Ettienne, 2026-12-26, t1047u)

1. **Default distribution `BarUniform`** (weekly-profile convention). Resolved.
2. **Stock preset for `CustomWindows`:** added as `ECustomWindowsPreset` with `Auto` (default), `FuturesGlobexRth`, `EquitiesExtendedRth`, `EquitiesRthOnly` and `Custom` (§4.7). Resolved.

### 10.2 Open points for Ettienne

1. Default futures custom slices `18:00-09:30, 09:30-10:30, 10:30-15:00, 15:00-16:00` (the `FuturesGlobexRth` preset).
