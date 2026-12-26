# IND-02 · DVP bands indicator (`_IND_02_DvpBands`) — implementation spec

> **Percent, opacity and fraction inputs are 0–1 fractions** (`1` = 100%), per the standing rule from PR #200. `BandOpacity = 0.18`, `DvpVaPct = 0.70`.

**Rev 1.1 (draft), Saturday 26 Dec 2026 (ET).** Applies Ettienne's confirmed choices from 2026-12-26 (t1047u): `ValueArea` confirmed as the default `EDvpShadeMode` (§5); file placement in the repo root plus an `indicators/` reference copy. Rev 1.0 text is otherwise unchanged.

**Rev 1.0 (draft), Saturday 26 Dec 2026 (ET).** Docs only. Base: `origin/main` @ `8cd21c9`. Shared drawing and host rules: [00-custom-draw-foundation.md](00-custom-draw-foundation.md) (IND-00). Engine spec: [../m-dvp-spec.md](../m-dvp-spec.md) rev 6. Requested by Ettienne on 2026-12-26 (t1043u): a DVP bands indicator that draws the bands as lines and shades the areas around the bands that form the valid ranges. Ettienne chose (same day) that **all** proposed shaded "valid ranges" are supported, selected by an enum input.

Target file: `_IND_02_DvpBands.Indicator.CS` (class `_IND_02_DvpBands : IndicatorObject, IChartCustomDrawer`, `[SameAsSymbol(true)]`). File placement (IND-00 §3): the compiled file is `_IND_02_DvpBands.Indicator.CS` in the **repo root**, added to `PLStudies.csproj` as `<Compile Include>`; an exact byte-identical reference copy is kept at `indicators/_IND_02_DvpBands.Indicator.CS`, which must **not** be added to `PLStudies.csproj`.

## 1. Purpose

Draw the M-DVP rails as smooth curves on the price chart, with shaded zones around them, so Ettienne can see the detrended trend, the residual-space value area and nodes, the sigma envelope, and the tolerance and acceptance zones the DVP strategies use.

## 2. Engine values

- Engine: `_DvpEngine` (internal; same assembly), configured by a `DvpConfig` built from the indicator inputs (§8). The host creates it in `StartCalc()` with `enabled = true`, feeds each closed bar of the chosen stream through `_BarRing` and `_DvpEngine.OnBar(ds, ring, halfDay)`, and reads `_DvpEngine.Snapshot(ds, ring, endAgo)` and `_DvpEngine.RailsOf(ds, ring, endAgo)`.
- Rail price (DV-4.8): `P_t(z) = yhat_{t−1}(u_t) + z · sigma_{t−1}` (`DvpRails.Price(z)`). The rails drawn on bar `t` are the causal rails for bar `t`, from bars up to `t−1`.
- `DvpRails.Items` holds `DvpRail { kind, z, price }`:
  - `ELevelKind.DvpPoc` at `man.PocZ`;
  - `ELevelKind.DvpVah` at `man.VaHiZ`, `ELevelKind.DvpVal` at `man.VaLoZ`;
  - `ELevelKind.DvpHvn` / `ELevelKind.DvpLvn`, up to `maxNodes` (default 3) per side;
  - `ELevelKind.DvpSigma` at `+k` and `−k` for each `k` in `sigmaList` (default `{1, 2, 3}`).
- `z = 0` trend curve: `DvpRails.YhatT`.
- Snapshot flags used for styling (`DvpSnapshot`): `valid`, `warming`, `lowR2`, `crossesRoll`, `rollTruncated`, `degChanged`, `calibrating`, `atr`, `sigma`, `r2`, `deg`.
- Acceptance buffer: `DvpAccept.Delta = 0.10` ATR (DV-1.4 / DV-8.2). Confluence tolerance: `DvpConfig.confTol = 0.30` ATR (DV-6).
- `DvpConf` markers: `_DvpEngine.ConfluenceOf(ds, snap, rails, lat, cPrev)`; clusters qualify at `families >= DvpConst.MinFamilies` (3) (`DvpConfluence.Qualifies`). The lattice for confluence needs the pivot engines (IND-00 §7.4).

## 3. Per-bar snapshot ring

`DvpSnapshot`, `DvpRails` and `DvpLattice` objects are reused by the engine and valid only until the next closed bar. The indicator therefore copies, on each closed bar, an immutable `DvpBarRecord`:

- `bar`, `time`, `close`;
- `valid` and the styling flags;
- `yhatT`, `sigma`, `atr`;
- rail list `(kind, z, price)` copied by value;
- optional confluence cluster prices and family counts when `ShowConfMarkers`;
- optional manifold rows for the side panel only for the newest bar (§6).

Records are kept in an array ordered by time, capped by `MaxHistoryRecords` (default 40,000 bars). `Draw` binary-searches the visible time range and builds polylines and polygons from consecutive valid records.

Gaps: a bar with no valid snapshot (warmup, roll skip) breaks the polyline; the next valid bar starts a new segment. No line is drawn across a gap.

## 4. Lines

| Line | Input | Default | Style |
|---|---|---|---|
| `DvpPoc` | `ShowPoc` | true | solid, `PocColor` (DarkOrange), 2 px |
| `DvpVah`, `DvpVal` | `ShowValueArea` | true | solid, `ValueAreaColor` (SteelBlue), 1 px |
| `DvpHvn` (up to 3 per side) | `ShowHvn` | true | solid, `HvnColor` (SeaGreen), 1 px |
| `DvpLvn` (up to 3 per side) | `ShowLvn` | false | dotted, `LvnColor` (IndianRed), 1 px |
| `DvpSigma` ±1σ | `ShowSigma1` | true | dashed, `SigmaColor` (Gray) |
| `DvpSigma` ±2σ | `ShowSigma2` | true | dashed, `SigmaColor` |
| `DvpSigma` ±3σ | `ShowSigma3` | false | dashed, `SigmaColor` |
| `z = 0` trend curve | `ShowTrend` | false | solid, `TrendColor` (Black), 1 px |
| `DvpConf` markers | `ShowConfMarkers` | false | small diamonds at qualifying cluster prices on each bar |

- Curves are drawn as `Graphics.DrawLines` polylines through `ChartPoint2Point(new ChartPoint(time, price))` for each record, so they follow the rails bar by bar.
- Node rails (`DvpHvn`, `DvpLvn`) can change identity between bars because nodes are re-selected. Each node rail is joined to the nearest node rail of the same kind on the previous bar within `NodeJoinMaxAtr` (default 0.50) × ATR; otherwise a new segment starts. This avoids lines jumping between unrelated nodes.
- **Styling states:**
  - `warming` or `calibrating`: lines drawn dimmed (alpha × 0.5) and dashed; badge `WARMUP`.
  - `lowR2` (fit below `minR2`, default 0.35): dimmed; badge `WEAK FIT`.
  - `crossesRoll` or `rollTruncated`: dimmed; badge `ROLL`.
  - `degChanged`: a small tick mark at the bar; badge `DEG d`.
- Right-edge labels: rail name and price at the last visible record, de-collided (IND-00 F-T7).

## 5. Shaded valid ranges (`EDvpShadeMode`)

Ettienne asked for all proposed shadings, selectable by enum.

| Value | Shading |
|---|---|
| `None` | no shading |
| `ValueArea` (default, confirmed by Ettienne 2026-12-26, t1047u) | band between the `DvpVal` and `DvpVah` rails |
| `ConfluenceTol` | ribbon `± confTol × ATR` (`DvpConfig.confTol`, default 0.30 ATR) around each **active** rail |
| `AcceptanceBuffer` | ribbon `± δ × ATR` (`DvpAccept.Delta`, default 0.10 ATR) around each **active** rail |
| `SigmaBands` | nested bands between `−1σ`/`+1σ`, `−2σ`/`+2σ`, `−3σ`/`+3σ` (each pair drawn when its `ShowSigmaN` is true) |
| `ValueAreaAndTol` | `ValueArea` plus `ConfluenceTol` |
| `All` | `ValueArea` + `SigmaBands` + `ConfluenceTol` + `AcceptanceBuffer` |

Rules:
- **Active rails** for the ribbons: the rails whose line is switched on (§4), excluding sigma rails unless `RibbonOnSigma` is true (default false), because sigma ribbons overlap the sigma bands.
- **Polygons:** a band between an upper and a lower rail over consecutive valid records is one `GraphicsPath` (or `FillPolygon`) with the upper rail forward and the lower rail backward. Gaps split the polygon.
- **Ribbons:** for each active rail, upper edge `price + k × ATR_{t−1}` and lower edge `price − k × ATR_{t−1}`, using the record's `atr` (the snapshot ATR at `t−1`).
- **Opacity:** `BandOpacity` (default 0.18) for `ValueArea`, `ConfluenceTol` and `AcceptanceBuffer`. In `SigmaBands`, the inner ±1σ band uses `BandOpacity`, ±2σ uses `BandOpacity × 0.66`, ±3σ uses `BandOpacity × 0.33`. Layered modes draw in the order sigma bands → value area → confluence ribbon → acceptance ribbon, so the narrower zones stay visible.
- **Colours:** `ValueAreaShadeColor` (SteelBlue), `ConfluenceShadeColor` (Goldenrod), `AcceptanceShadeColor` (MediumPurple), `SigmaShadeColor` (Gray).
- Shading is drawn in `EDrawPhases.BeforeSeries`, behind the bars and behind the rail lines.

## 6. Manifold side panel (optional)

`ShowManifoldPanel` (default false): draws the residual-space manifold histogram of the newest visible snapshot at the right edge, inside `RightMarginPx`.

- Source: a display copy `new DvpManifold(cfg.manRows, cfg.splitFlow)` built with the public `DvpManifold.Build(fit, high, low, vol, up, down, manSpan, tick, vaFraction, nodeProm, maxNodes)` from `DvpStream.FitFor(snap)` and the window bars of the ring (IND-00 §7.4). Built only when the panel is on and only when the newest snapshot changes.
- Rows: `DvpManifold.Rows`, row centre `z = RowZ(r)`; each row is drawn as a horizontal bar at the price `YhatT + z × Sigma` of the newest record, length proportional to row volume.
- POC row, VA rows (`VaLo`..`VaHi`), HVN and LVN nodes (`Hvn`, `Lvn`) use the same colours as the rails.
- The panel is labelled `MANIFOLD z` with the snapshot time.

## 7. Calculation flow

1. `StartCalc()`: validate inputs; build profile and host; build `DvpConfig`; create `_DvpEngine`; create pivot engines if `ShowConfMarkers`.
2. `CalcBar()` on each closed bar of the DVP stream (`DvpDataStream`, default 1): add to ring, step pivot engines, call `OnBar`, read snapshot and rails, copy a `DvpBarRecord`, publish.
3. `Draw`: IND-00 rules; cull records; draw shading, then lines, then markers; labels and badge in `BeforeFGShapes`.

Higher-timeframe stream: `DvpDataStream > 1` uses `BarsOfData(DvpDataStream)`; records are anchored on the HTF bar times. HTF streams are tradeable only when `DvpConst.P2_PASSED` (true on `main`).

## 8. Inputs (header §17 blocks)

Each input is documented with Purpose, Default, Units, Range, Effect, Interactions, and Fixed or research-tuned.

### 8.1 Display inputs

| Input | Type | Default | Units | Range |
|---|---|---|---|---|
| `ShadeMode` | `EDvpShadeMode` | `ValueArea` (confirmed) | enum | §5 values |
| `BandOpacity` | double | 0.18 | fraction | 0–1 |
| `RibbonOnSigma` | bool | false | — | — |
| `ShowPoc` | bool | true | — | — |
| `ShowValueArea` | bool | true | — | — |
| `ShowHvn` | bool | true | — | — |
| `ShowLvn` | bool | false | — | — |
| `ShowSigma1` | bool | true | — | — |
| `ShowSigma2` | bool | true | — | — |
| `ShowSigma3` | bool | false | — | — |
| `ShowTrend` | bool | false | — | — |
| `ShowConfMarkers` | bool | false | — | — |
| `ShowManifoldPanel` | bool | false | — | — |
| `NodeJoinMaxAtr` | double | 0.50 | ATR | 0–5 |
| `DvpDataStream` | int | 1 | data stream | ≥ 1 |
| colours in §4 and §5 | Color | as listed | — | — |
| `RightMarginPx`, `LabelFontSize`, `ShowBadge`, `LogFileName`, `MaxHistoryRecords` | — | IND-00 §9; `MaxHistoryRecords` 40000 | — | — |

### 8.2 Engine inputs (mirror `DvpConfig`, same defaults and validation)

| Input | Type | Default | `DvpConfig` field | Range (`Validate`) |
|---|---|---|---|---|
| `DvpSrc` | `EDvpSrc` | `HL2` | `src` | `HL2`, `Close` |
| `DvpWinLen` | int | 240 | `winLen` | 30–1000 |
| `DvpDegMode` | `EDvpDegMode` | `SelfCalibrate` | `degMode` | `SelfCalibrate`, `Fixed1`, `Calibrate` |
| `DvpDegMax` | int | 3 | `degMax` | 1–3 |
| `DvpMinR2` | double | 0.35 | `minR2` | 0–1 |
| `DvpManRows` | int | 64 | `manRows` | 8–256 |
| `DvpManSpan` | double | 3 | `manSpan` | 1–6 |
| `DvpVaPct` | double | 0.70 | `vaPct` (fraction) | 0.5–0.95 |
| `DvpNodeProm` | double | 0.12 | `nodeProm` | 0.01–0.5 |
| `DvpMaxNodes` | int | 3 | `maxNodes` | 0–10 |
| `DvpConfTol` | double | 0.30 | `confTol` (ATR) | > 0 |
| `DvpAcceptDelta` | double | 0.10 | ribbon half-width (ATR), default `DvpAccept.Delta` | ≥ 0 |

`DvpConfig.Validate()` errors are logged as `Error` and thrown in `StartCalc()`. Engine inputs are research-tuned in the same way as the strategy DVP settings; to compare with a strategy, set them to the strategy's values.

## 9. Test plan

### 9.1 Unit tests

| Id | Check |
|---|---|
| DVP-T1 | Record copy: changing the engine after a bar does not change the stored record. |
| DVP-T2 | Rail prices in records equal `DvpRails.Price(z)` for the same snapshot. |
| DVP-T3 | Polyline gaps at invalid records; no segment across a gap. |
| DVP-T4 | Node joining: nearest same-kind node within `NodeJoinMaxAtr`; otherwise new segment. |
| DVP-T5 | Each `ShadeMode` produces the expected polygon set; layered order; sigma opacities 1 / 0.66 / 0.33 × `BandOpacity`. |
| DVP-T6 | Ribbon edges = rail ± k × ATR with k = 0.30 (`ConfluenceTol`) and 0.10 (`AcceptanceBuffer`). |
| DVP-T7 | Styling flags map to dimmed / dashed states. |
| DVP-T8 | Manifold display copy rows equal the engine manifold for the same window (compare POC row and VA rows with the rails' z). |
| DVP-T9 | `DvpConfig.Validate()` errors are surfaced. |

### 9.2 Native visual checklist (EttienneMiniPC, 2024 data)

1. `@ES` 5-minute or 1-minute, 2024-11-05 → 2024-12-31: rails curve smoothly; compare rail prices with the DVP journal (`DVP RAIL` lines) on sampled bars.
2. Switch `ShadeMode` through all seven values.
3. Scroll and zoom: no flicker, no lag.
4. Warmup and roll regions dimmed.
5. Manifold panel matches the rails' POC / VA.
6. IND-00 §10.2 items.

## 10. Decisions and open points

### 10.1 Confirmed decisions (Ettienne, 2026-12-26, t1047u)

1. **Default `ShadeMode = ValueArea`**, as a starting mode. Resolved.

### 10.2 Open points for Ettienne

1. Whether ribbons should include sigma rails by default (`RibbonOnSigma`).
