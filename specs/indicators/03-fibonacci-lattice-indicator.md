# IND-03 · Fibonacci lattice indicator (`_IND_03_FibonacciLattice`) — implementation spec

> **Percent, opacity and fraction inputs are 0–1 fractions** (`1` = 100%), per the standing rule from PR #200. `ClusterOpacity = 0.15`.

**Rev 1.2a (draft), Saturday 26 Dec 2026 (ET).** Applies Ettienne's correction of 2026-12-26 (t1052u): `_IND_03_FibonacciLattice.Indicator.CS` lives **only in the repo root**, like `_VolumeProfileBaseLog.Indicator.CS`, and is added to `PLStudies.csproj` with `<Compile Include>`; the reference copy under a separate `indicators` folder that Rev 1.1 had added is dropped. Everything else is unchanged from Rev 1.2.

**Rev 1.2 (draft), Saturday 26 Dec 2026 (ET).** Resolves Coder's technical review of Rev 1.1: B5 (DVP-lattice levels drawn as per-bar membership segments, `SegmentPerBar`, so they never repaint and never appear on bars where `DvpLattice` did not emit them, §3, §5), host parity for the lattice pivot engines (IND-00 §7.6), G0-F `FibHostFacts` construction and the `NoNonFibGroup` case (§4), the HTF closed-bar rule (§4), and the exact `DvpConfluence` signatures (§7).

**Rev 1.1 (draft), Saturday 26 Dec 2026 (ET).** Applies Ettienne's confirmed choices from 2026-12-26 (t1047u): `DvpLattice` confirmed as the default `EFibLatticeMode` (§2); file placement in the repo root (the reference-copy part of this choice was later withdrawn, see Rev 1.2a). Rev 1.0 text is otherwise unchanged.

**Rev 1.0 (draft), Saturday 26 Dec 2026 (ET).** Docs only. Base: `origin/main` @ `8cd21c9`. Shared drawing and host rules: [00-custom-draw-foundation.md](00-custom-draw-foundation.md) (IND-00). Engine specs: [../m-dvp-spec.md](../m-dvp-spec.md) rev 6 (DV-5 lattice) and [../g0-fib-mtf-spec.md](../g0-fib-mtf-spec.md) rev 1.6 (G0-F). Requested by Ettienne on 2026-12-26 (t1043u): a Fibonacci lattice indicator. Ettienne chose (same day) to visualize **both** the M-DVP 24-ratio lattice and the G0-F multi-timeframe Fibs, with a mode switch.

Target file: `_IND_03_FibonacciLattice.Indicator.CS` (class `_IND_03_FibonacciLattice : IndicatorObject, IChartCustomDrawer`, `[SameAsSymbol(true)]`, `[UpdateOnEveryTick(false)]`). File placement (IND-00 §3): `_IND_03_FibonacciLattice.Indicator.CS` lives only in the **repo root**, like `_VolumeProfileBaseLog.Indicator.CS`, and is added to `PLStudies.csproj` as `<Compile Include>`.

## 1. Purpose

Draw the Fibonacci levels our engines compute, from the bar where each level set became known, with swing anchors, ratio labels and confluence clusters, so Ettienne can see where lattice and multi-timeframe levels agree.

## 2. Engine mode (`EFibLatticeMode`)

| Value | Engine |
|---|---|
| `DvpLattice` (default, confirmed by Ettienne 2026-12-26, t1047u) | M-DVP DV-5 lattice |
| `G0FibMtf` | G0-F multi-timeframe Fibs (`_FibLevels.Function.CS`) |
| `Both` | both, with distinct styles, plus combined confluence highlight |

## 3. `DvpLattice` mode (M-DVP DV-5)

- Engine: `_DvpEngine` with `DvpConfig.useFib = true`, on `DvpDataStream` (default 1). The host owns one `_PriceActionEngine` per range and fills `DvpStream.Pivots` with `DvpPaBridge.Fill` at query time, after the pivot engines stepped the closed bar (IND-00 §7.4). Then `_DvpEngine.LatticeOf(ds, ring, endAgo)` returns the `DvpLattice`. **Host parity (Rev 1.2, B2):** the pivot-engine configs follow IND-00 §7.6: on futures charts `ApplyPresetDefaults(EPriceActionPreset.Futures)` is applied before `Validate()`, and `pa.OnRoll` is called before `pa.Step` on roll-reset bars from the host's `_RollDetector` (`Table` on futures), so lattice levels on `@ES` match the strategy DVP journal lattice tags. `endAgo` comes from `DvpHtf.EndAgo` (`1` on Data1 closed bars). `DvpConfig` overrides as IND-02 §2, except `useFib = true` in this mode; `journal = null`.
- Ranges: `DvpFibRanges` default 3 (range 1–4). Pivot strengths `DvpLattice.Strength(c, j) = fibPivot << j` with `fibPivot = 20`: 20 / 40 / 80 (and 160 for a fourth range).
- Anchors: `EDvpFibAnchor.MostRecentPivot` (the only supported value). Lookback `fibLookMult × strength` = `8 × strength` bars. A pivot is usable only from its `confirmBar`.
- Ratios: all **24 pre-registered ratios** from `DvpLattice.FibLevel(i)`, `NFib = 24`, kept verbatim: 0, .22, .5, .62, .71, .786, .886, 1, 1.414, 1.618, 2.618, 3.618, 4.236, −.146, −.272, −.414, −.764, −1, −2, −2.5, −2.62, −3, −3.5, −4. Level price `b − f × (b − a)`.
- Merge: levels of one range within `fibMerge × ATR` (0.40) are merged; the kept level is the one whose ratio is closest to an integer, ties to the lower ratio.
- Clip: only levels within `fibNear × ATR` (14) of the close are kept.
- Output arrays: `Price`, `F`, `Range`, `Count`; anchors `AnchorA`, `AnchorB`, `AnchorABar`, `AnchorBBar`, `RangeOk`.
- Lattice levels are flat prices (DV-5.5).
- **Per-bar membership (Rev 1.2, B5):** `DvpLattice.Build` (`_DvpEngine.Function.CS:2300`) rebuilds the lattice on every query: it re-merges levels within `fibMerge × ATR` and re-clips to `fibNear × ATR(t−1)` of the close `C(t−1)` on every bar, and `DvpStream.LatticeFor` returns `null` when the snapshot is invalid (`:1517`). A level emitted on one bar can therefore disappear on a later bar without any anchor change. The indicator does **not** draw a DVP-lattice level as one ray from creation to replacement. It records, on each closed bar, the levels that `LatticeFor` emitted on that bar (§5, `SegmentPerBar`).

## 4. `G0FibMtf` mode (G0-F)

- Engine: `FibCore` with `FibCoreSettings` from `FibConfig.CoreSettings(tick, tie, slotLabels)`; defaults `FibConfig`: `stream1 = 2`, `stream2 = 3`, `stream3 = 4`, `pivot = 20`, `ranges = 3`, `lookMult = 8`, `minLegAtr = 1.5`, `ratioSet = StandardExt`, `tolAtr = 0.30`, `minScore = 2`, `nearAtr = 6.0`, witnesses VP / VWAP / prior day on, DVP witness off.
- Chart layout: Data1 = 1-minute or finer (G0-F requirement, `FibConfig.Data1Message`); Data2 = 15-minute, Data3 = 30-minute, Data4 = Daily. Each slot can be switched off with 0 (`FibStream2`, `FibStream3`).
- Instrument rules: `FibInstrumentRules.Supported` (futures, stocks, spot FX); otherwise log `Error` with `RefusalReason` and throw. Tie rule `FibInstrumentRules.TieRule` (futures `LeftInclusive`, stocks and FX `Strict`). Roll reset on futures only (`RollReset`).
- Feeding: closed higher-timeframe bars through `FibHtfFeed.Plan` / `Fed`; intraday closed-bar number from `FibHtfFeed.ClosedBarNumber` (Status Close, or Status None with HTF time ≤ Data1 time); daily bars released by `FibHtfFeed.DailyReleased`.
- **HTF closed-bar rule (Rev 1.2):** `CalcBar` runs on Data1, so an HTF bar of Data2 / Data3 / Data4 is used only when it is closed: `Status == EBarState.Close`, or `Status == EBarState.None` and the HTF bar time ≤ the Data1 time (the standing `HtfClosedIndex` rule, implemented by `FibHtfFeed.ClosedBarNumber`). The same rule applies to the DVP stream when `DvpDataStream > 1` (`DvpHtf.EndAgo`).
- **`FibHostFacts` (Rev 1.2):** the indicator builds `FibHostFacts` itself on the first `CalcBar()`, after `InstrumentStreams.FirstBar` has completed the profile, in the same way as `_CustomSignal` (`:1007`): `data1Regular`, `data1Unit`, `data1Size`, `data1Label` from `Bars.Info.Resolution`; `streams` = `FibStreamFacts` of every existing Data2..MaxDataStream; `htfStreams` = the enabled `FibStream1..3` values that exist on the chart (the indicator has no strategy `HtfStreams` setting, and `Validate` requires each Fib stream to be listed in `htfStreams`); `nonFibGroups` = the bits of `EFibWitness.VolumeProfile`, `Vwap`, `PriorDay` and `Dvp` whose `FibWitness*` input is on **and** whose witness the indicator computes itself (prior completed RTH profile, session VWAP, prior-day high / low / close from Data1; DVP rails when `FibWitnessDvp`). Then `FibConfig.Check(f, error, warning)`.
- **No non-Fib witness:** `FibConfig` has no `RequireNonFibWitness` switch. `Validate` reports `NoNonFibGroup` ("no non-Fib witness group available on this base") only when `FibConfMode = FibPlusFamily` and `nonFibGroups` has no non-Fib bit (`_FibLevels.Function.CS:738`). If that happens on an indicator chart (all witness inputs off, or none computable), the indicator does not stop: it logs one `Warning` naming the missing witnesses, validates with `FibConfMode = Any` instead (clusters then qualify on Fib timeframe groups), and the badge shows `NO WITNESS`. With the default `Any`, a chart without witnesses validates normally. Daily RTH streams use `FibRthBucket` where the G0-F spec builds RTH-anchored bars.
- Ratios: `StandardExt` = 0.236, 0.382, 0.5, 0.618, 0.786 retracements and 1.272, 1.618 extensions. Other sets selectable: `Standard`, `Core`, `Wide`, `Custom` (`FibRatios.Mask`). Level formula `FibRatios.Level`: retracement `B − f × (B − A)`, extension `A + f × (B − A)`; rounded to tick with `FibRatios.Round`.
- Minimum leg 1.5 ATR of the slot (`minLegAtr`). Empty reasons `EFibEmpty`: `Warmup`, `Lookback`, `MinLeg`.
- Levels: `FibCore.CollectLevels(slot, into)` gives `FibLevel { slot, range, strength, rangeId, ratio, kind, price, up, createdTime, aTime, bTime, bConfirmTime }`. `createdTime` is the time of the bar on which the set was created.
- Confluence: `FibClusterer` clusters candidates within `tol = tolAtr × ATR5` (`FibConfluence.Tolerance`, `ATR5` from `FibAtr5`, the strategy 5-minute Wilder ATR14). Cluster fields: `price`, `lo`, `hi`, `tfCount`, `famCount`, `score`, `nRanges`, `size`, `hasFib`. Qualification `FibConfluence.Qualifies(cluster, mode, minScore)`; type `FibConfluence.ConfType` (`Mtf`, `FibFam`, `MtfFam`).
- Witness groups (`EFibWitness`): `FibTf1..FibTf4`, `VolumeProfile`, `Vwap`, `PriorDay`, `Dvp`. The indicator supplies the non-Fib witnesses it can compute read-only: volume profile POC / VAH / VAL from the IND-01 profile builder (prior completed RTH session), session VWAP, prior-day high / low / close, and DVP rails when `FibWitnessDvp` is true. A witness that cannot be computed is left out and the badge lists it.
- Near filter: `FibConfluence.Near(price, lastClose, nearAtr, atr5)` with `nearAtr = 6` (`FibNearAtr`). `ShowOnlyNear` (default false) hides levels farther than `6 × ATR5` from the last close.

## 5. Level lifetime and non-repainting

- **G0-F:** a level set is drawn as horizontal rays starting at the bar where the set was **created** (known): `FibLevel.createdTime`. A ray extends right to the bar where the set is replaced or retired (new anchors, roll reset), or to the right edge if still current. A ray is **never** extended left before its creation bar, and an earlier bar never shows a level that was not yet known.
- **DVP lattice — `SegmentPerBar` (Rev 1.2, B5):** on each closed bar `t` the indicator records the membership of that bar: the list of levels `(range, ratio, price)` that `LatticeFor` returned for bar `t`, copied by value. Drawing joins consecutive bars:
  - A level key is `(range, ratio)`. Consecutive bars on which the same key is active at the same price form one horizontal **segment**, from the time of the first such bar to the time of the last.
  - A segment **breaks** when the key is not emitted on the next bar, when its price changes (new anchors or a changed merge), or when the bar has no valid snapshot (`LatticeFor` returns `null`: warmup, `crossesRoll` skip). After an invalid-snapshot gap, the next emission starts a new segment; nothing is drawn across the gap.
  - **Creation bar** of a segment: the first bar on which `LatticeFor` emitted that level (key and price). It is mapped to that bar's `Time`. It is not derived from the anchor confirmation bars, because a level can be emitted later than `max(AnchorA confirm, AnchorB confirm)` (for example after re-entering the `fibNear` clip).
  - Levels therefore **never repaint**: a bar drawn in the past keeps exactly the levels recorded when it closed, and a level **never appears on a bar where `DvpLattice` did not emit it**.
  - The current segment of a level still active on the newest closed bar extends right to the right edge of the view.
  - Membership is stored in the chunked append-only store (IND-00 §4.2); `Draw` binary-searches by time.
- Replaced sets stay visible in lighter style when `ShowHistory` is true (default true), up to `MaxHistorySets` (default 20) sets. For the DVP lattice, `ShowHistory = false` draws only segments that are still active on the newest closed bar (including their right extension); ended segments are hidden. `ShowHistory` never changes which bars a segment covers.

## 6. Visual layers

| Layer | Input | Default | Drawing |
|---|---|---|---|
| DVP lattice segments (`SegmentPerBar`) | mode | — | solid, `DvpLatticeColor` (Teal); range by line width: R1 1 px, R2 1.5 px, R3 2 px, R4 2.5 px |
| G0-F rays | mode | — | dashed per timeframe: 15m Dash, 30m DashDot, Daily Dot; colours `Fib15Color` (RoyalBlue), `Fib30Color` (DarkViolet), `FibDailyColor` (SaddleBrown) |
| Ratio labels | `ShowRatioLabels` | true | ratio, range (`R1`…) or timeframe, at the right end of each ray |
| Swing anchors | `ShowAnchors` | true | markers at A and B (`AnchorColor`, Black) and a thin connector A → B |
| Confluence clusters | `ShowClusters` | true | shaded horizontal band from `lo` to `hi` of each qualifying cluster, over the cluster's lifetime; opacity `ClusterOpacity` (0.15) scaled up with score (× 1.0, 1.5, 2.0 for score 2, 3, ≥ 4, capped at 0.60); colour by type: `Mtf` SteelBlue, `FibFam` Goldenrod, `MtfFam` DarkOrange |
| DVP lattice merged count | `ShowClusters` | true | in `DvpLattice` mode, bands where levels from ≥ 2 ranges lie within `0.40 ATR`, opacity scaled by merged count |
| Combined highlight (`Both`) | mode | — | bands where a DVP lattice level and a G0-F level lie within `0.30 × ATR5`, outlined `CombinedColor` (Crimson) |
| KD-09 badge | `ShowKd09Badge` | false | §7 |
| Near filter | `ShowOnlyNear` | false | §4 |

**Label de-collision:** labels at the right margin are sorted by Y; overlapping labels are moved apart by at least the label height, keeping price order, and kept inside the view (IND-00 F-T7). A moved label gets a short leader line to its ray. Labels that still cannot fit are merged into one label listing the ratios (`0.62/0.618`).

## 7. KD-09 badge (visual only)

KD-09 is the batch 2 Fibonacci family-count module: confluence tolerance fixed at 0.3 ATR, at least 2 lattice ranges inside the module, and a disagreement band of 0.3–1.0 ATR that is still a **[GAP]** in the Keller addendum. The badge is display only and does not implement a trading rule.

- `KD09 PASS` when the instance method `DvpConfluence.FamiliesAt(double price, double tolAtr, out int families, out int nRanges)` (`_DvpEngine.Function.CS:2481`), called after `DvpConfluence.Load(rails, lat)` and `DvpConfluence.Cluster(...)`, returns `nRanges >= 2` for `tolAtr = 0.30` at the reference level (`Kd09Reference`: `NearestLevel` default, or `Close`). Cluster qualification elsewhere uses the instance method `DvpConfluence.Qualifies(int cl)` (`:2471`).
- `KD09 DISAGREE?` when the nearest disagreeing lattice level is between 0.30 and 1.0 ATR away; shown with a question mark because the band is an open gap.
- `KD09 —` otherwise.
- The badge sits at the top-right of the view and names the reference price.

## 8. Calculation flow

1. `StartCalc()`: validate inputs; build profile; check instrument rules for G0-F; create the engines required by the mode; check required data streams exist (missing stream → `Error` and throw, naming the stream).
2. `CalcBar()` on the first bar: finish the instrument profile (`InstrumentStreams.FirstBar`) and build `FibHostFacts` (§4). On closed bars: feed engines; for G0-F, compare the current level sets with the stored ones and, when a set changes, close the old rays at this bar and open new rays; for the DVP lattice, record this bar's `LatticeFor` membership and extend or break segments (§5); update clusters; append immutable records; publish.
3. `Draw`: IND-00 rules; cull rays by time and price; draw cluster bands, rays, anchors; labels, badge in `BeforeFGShapes`.

## 9. Inputs (header §17 blocks)

Each input is documented with Purpose, Default, Units, Range, Effect, Interactions, and Fixed or research-tuned.

| Input | Type | Default | Units | Range |
|---|---|---|---|---|
| `LatticeMode` | `EFibLatticeMode` | `DvpLattice` (confirmed) | enum | `DvpLattice`, `G0FibMtf`, `Both` |
| `DvpDataStream` | int | 1 | data stream | ≥ 1 |
| `DvpFibRanges` | int | 3 | ranges | 1–4 |
| `DvpFibPivot` | int | 20 | bars (pivot strength) | ≥ 2 |
| `DvpFibLookMult` | int | 8 | multiplier | ≥ 1 |
| `DvpFibMergeAtr` | double | 0.40 | ATR | ≥ 0 |
| `DvpFibNearAtr` | double | 14 | ATR | > 0 |
| `FibStream1` | int | 2 | data stream | ≥ 2 |
| `FibStream2` | int | 3 | data stream | 0 or ≥ 2 |
| `FibStream3` | int | 4 | data stream | 0 or ≥ 2 |
| `FibPivot` | int | 20 | bars | ≥ 2 |
| `FibRanges` | int | 3 | ranges | 1–4 |
| `FibRatioSet` | `EFibRatioSet` | `StandardExt` | enum | `Standard`, `Core`, `StandardExt`, `Wide`, `Custom` |
| `FibRatioMask` | int | 0 | bit mask | read only for `Custom` |
| `FibMinLegAtr` | double | 1.5 | ATR | ≥ 0 |
| `FibTolAtr` | double | 0.30 | 5m ATR | > 0 |
| `FibConfMode` | `EFibConfMode` | `Any` | enum | `MtfOnly`, `FibPlusFamily`, `Any` |
| `FibMinScore` | int | 2 | witness groups | 2–8 |
| `FibNearAtr` | double | 6.0 | 5m ATR | > 0 |
| `FibWitnessVp` | bool | true | — | — |
| `FibWitnessVwap` | bool | true | — | — |
| `FibWitnessPriorDay` | bool | true | — | — |
| `FibWitnessDvp` | bool | false | — | — |
| `ShowRatioLabels` | bool | true | — | — |
| `ShowAnchors` | bool | true | — | — |
| `ShowClusters` | bool | true | — | — |
| `ShowHistory` | bool | true | — | — |
| `MaxHistorySets` | int | 20 | level sets | 0–500 |
| `ShowOnlyNear` | bool | false | — | — |
| `ShowKd09Badge` | bool | false | — | — |
| `Kd09Reference` | `EKd09Reference` | `NearestLevel` | enum | `NearestLevel`, `Close` |
| `ClusterOpacity` | double | 0.15 | fraction | 0–1 |
| colours in §6 | Color | as listed | — | — |
| `RightMarginPx`, `LabelFontSize`, `ShowBadge`, `LogFileName`, `MaxHistoryRecords` | — | IND-00 §9; `MaxHistoryRecords` 40000 | — | — |

`FibRatioMask` is an integer bit mask of `EFibRatio` flags, as in `FibConfig.ratioMask`; it is not a MultiCharts enum.

## 10. Test plan

### 10.1 Unit tests

| Id | Check |
|---|---|
| FIB-T1 | DVP lattice ratios equal `DvpLattice.FibLevel(0..23)` verbatim, including .22, .62, .71, −2.62. |
| FIB-T2 | Strengths 20 / 40 / 80 (160 for range 4); lookback `8 × strength`. |
| FIB-T3 | G0-F ray start = creation bar; no ray drawn before it; replaced set ends at the replacement bar. DVP lattice `SegmentPerBar`: a level is drawn only on bars where `LatticeFor` emitted it; a level that leaves and re-enters the `fibNear` clip gives two segments; segments break at invalid-snapshot gaps and at price changes; creation bar = first emitting bar's time; adding later bars never changes earlier segments (no repaint). |
| FIB-T4 | G0-F levels equal `FibRatios.Level` for `StandardExt`; tick rounding. |
| FIB-T5 | HTF feed uses closed / released bars only (no forming HTF bar): `Status == Close`, or `Status == None` and HTF time ≤ Data1 time. |
| FIB-T11 | `FibHostFacts`: `htfStreams` lists the enabled Fib streams; `FibPlusFamily` with no computable non-Fib witness logs one `Warning`, validates as `Any`, badge `NO WITNESS`, no throw. |
| FIB-T12 | Host parity: futures lattice pivot configs include `ApplyPresetDefaults(EPriceActionPreset.Futures)`; `pa.OnRoll` on roll-reset bars. |
| FIB-T6 | Clusters: tolerance `0.30 × ATR5`; qualification by mode and `minScore`; opacity scaling capped at 0.60. |
| FIB-T7 | `Both` highlight where DVP lattice and G0-F levels are within `0.30 × ATR5`. |
| FIB-T8 | Label de-collision keeps order and view bounds; merged labels. |
| FIB-T9 | KD-09 badge states, including `DISAGREE?` in 0.30–1.0 ATR. |
| FIB-T10 | Unsupported asset class → `Error` and throw; missing Fib stream → `Error` and throw. |

### 10.2 Native visual checklist (EttienneMiniPC, 2024 data)

1. `@ES` 1-minute Data1 with Data2 15-minute, Data3 30-minute, Data4 Daily, 2024-11-05 → 2024-12-31: each mode and `Both`.
2. G0-F rays start at creation bars; DVP lattice segments cover only the bars on which `LatticeFor` emitted the level and break at invalid-snapshot gaps; scrolling back shows history without backward extension, and later bars do not change earlier segments.
3. Compare DVP lattice levels with the DVP journal lattice tags (`DvpFib…R{j}`).
4. Compare G0-F levels with the G0-F log lines on sampled bars.
5. Labels legible when ratios overlap.
6. `PLTR` 1-minute with the same extra streams.
7. IND-00 §10.2 items.

## 11. Decisions and open points

### 11.1 Confirmed decisions (Ettienne, 2026-12-26, t1047u)

1. **Default mode `DvpLattice`**, as a starting mode. Resolved.

### 11.2 Open points for Ettienne

1. Whether `ShowHistory` should default to true (older sets visible) or false (current sets only).
2. KD-09 badge default off until the 0.3–1.0 ATR disagreement band is decided.
