# IND-00 · Custom-draw foundation for chart indicators — implementation spec

> **Percent, opacity and fraction inputs are 0–1 fractions** (`1` = 100%), per the standing rule from PR #200. This applies to every input in IND-00 … IND-03.

**Rev 1.1 (draft), Saturday 26 Dec 2026 (ET).** Applies Ettienne's confirmed choices from 2026-12-26 (t1047u): the compiled indicator and helper files live in the repo root, with exact reference copies under `indicators/` (§3); the file-placement open point is resolved (§11). Rev 1.0 text is otherwise unchanged.

**Rev 1.0 (draft), Saturday 26 Dec 2026 (ET).** Docs only. Base: `origin/main` @ `8cd21c9` (after PR #245, engines manual v5.0). Requested by Ettienne on 2026-12-26 (t1043u): three chart indicators that visualise our own engines — a volume profile indicator (IND-01), a DVP bands indicator (IND-02) and a Fibonacci lattice indicator (IND-03) — drawn through MultiCharts .NET's custom rendering hook, because the rendering is more complex than standard MultiCharts plots allow. This document specifies the shared drawing layer and the shared read-only engine host that all three indicators use.

Design decisions confirmed by Ettienne on 2026-12-26:
- Volume profile `f-tod` = bar volume / M-TOD time-of-day median; `Raw` is the default and `f-tod` is an opt-in toggle.
- DVP shaded "valid ranges": all proposed shadings are supported, selected by an enum input.
- Fibonacci lattice: both the M-DVP 24-ratio lattice and the G0-F multi-timeframe Fibs, with a mode switch.
- Volume profile windows (t1045u / t1046u): session-driven windows (`RthSession` default, `GlobexDay`, `Weekly`, `CompositeN`, `VisibleRange`, `EveryNBars`) **plus** a `CustomWindows` mode with several non-uniform ET start/end slices (overnight, open, midday, close).

Companion specs: [01-volume-profile-indicator.md](01-volume-profile-indicator.md), [02-dvp-bands-indicator.md](02-dvp-bands-indicator.md), [03-fibonacci-lattice-indicator.md](03-fibonacci-lattice-indicator.md).

## 1. Scope and non-goals

- **In scope:** the verified custom-draw contract; indicator lifecycle and registration; the thread-safe hand-off from `CalcBar` to `Draw`; paint-phase and anti-flicker rules; clipping, disposal, axis awareness, viewport culling and pixel-row merging; coordinate helpers; the shared read-only engine host (`_IndicatorEngineHost`); logging; the shared input conventions; the test plan for the shared layer.
- **Out of scope:** trading logic. The indicators place no orders, size nothing and read no cost rows. They never write to a strategy's state.
- **Unchanged code:** the `PriceAction` library (`_PriceActionEngine.Function.CS`), `_CustomSignal.Strategy.CS`, `_VolumeProfileBase.Strategy.CS`, `_GenericExit`, and every existing engine (`_ProfileMath`, `_TodNormaliser`, `_BarRing`, `_BarLadder`, `_DvpEngine`, `_FibLevels`, `_InstrumentProfile`, `_CmeSessionClock`, `_CmeHolidays`, `_RollDetector`) stay as they are on `main`. The indicators **use** these engines; they do not edit them. If an engine lacks a read accessor an indicator needs, the spec names a workaround inside the indicator (see §7.4) rather than changing the engine. Any engine change needs Ettienne's approval first.

## 2. Verified installed custom-draw API

Verified on EttienneMiniPC on 2026-12-26 against the installed MultiCharts .NET64 assemblies `PLTypes.dll` (`3.0.30203.400`) and `PLStudiesProxy.dll` (`1.0.30203.400`). Code must use these typed members only. No reflection, no member lookup by name, and no `Enum.Parse`.

| Type | Member | Notes |
|---|---|---|
| `PowerLanguage.IChartCustomDrawer` | `void Draw(DrawContext context, EDrawPhases phase)` | Implemented by each indicator class. |
| `PowerLanguage.Indicator.IndicatorObject` | `IChartCustomDrawRegistrator ChartCustomDraw` | `Register(IChartCustomDrawer)`, `Unregister(IChartCustomDrawer)`, `ReDraw()`. |
| `PowerLanguage.Indicator.IndicatorObject` | `IProfilesCollection VolumeProfile`, `IInstrumentTPO TPOBars`, `IApplicationInfo Environment`, `IInstrument Bars` | Available, but IND-01 must **not** draw MultiCharts' built-in `VolumeProfile` (see IND-01 §2). |
| `PowerLanguage.EDrawPhases` | `AfterBGFill = 0`, `BeforeBGShapes = 1`, `BeforeSeries = 2`, `BeforeFGShapes = 3`, `Final = 4` | Typed enum; compare with `==`. |
| `PowerLanguage.DrawContext` | fields `Graphics graphics`, `RectangleF FullRect`, `RectangleF DrawRect`, `RectangleF DirtyRect`, `bool ReDraw`, `bool FinalDraw`, `IDrawDataEnviroment Environment`, `Color BackGround`, `Font StatusLineFont` | `graphics` is `System.Drawing.Graphics` (GDI+). |
| `PowerLanguage.DrawContext` | `void Free()` | Owned by MultiCharts; the indicator never calls it. |
| `PowerLanguage.IDrawDataEnviroment` | properties `IDrawSymbolBars Bars`, `IStatusLine StatusLine`, `int ChartBarCloseDistance` | Spelling `Enviroment` is exactly as in `PLTypes.dll`. |
| `PowerLanguage.IDrawDataEnviroment` | `ChartPoint Point2ChartPoint(PointF)`, `PointF ChartPoint2Point(ChartPoint)`, `int Price2Y(double)`, `int BarIndex2PointX(uint)`, `uint PointX2BarIndex(int)`, `bool IsAxisSemilog()`, `bool IsAxisInvert()` | Coordinate conversion. |
| `PowerLanguage.ChartPoint` | ctors `ChartPoint(DateTime, double)`, `ChartPoint(int, double)`, `ChartPoint(double)`; props `DateTime Time`, `int? BarNumber`, `double Price`, `ChartPoint Empty` | Use the `(DateTime, double)` ctor for anchors, as `_VolumeProfileBaseLog` does, so an overlay stays on the time axis. |

`PLStudies.csproj` already references `System.Drawing.dll` and `System.Windows.Forms.dll`, so no new assembly reference is needed.

**Existing custom-draw code in the repo (patterns to follow):**
- `_VolumeProfileBaseLog.Indicator.CS` — `[SameAsSymbol(true)]`, implements `IChartCustomDrawer`; registers in `Create()` (guarded by `m_registered`) and again in `StartCalc()` if needed; unregisters in `StopCalc()` and `Destroy()` through `Detach()`; draws only when `phase == EDrawPhases.BeforeSeries` **and** `context.FinalDraw`; saves the graphics state, calls `g.SetClip(context.DrawRect)`, creates pens and brushes in `using` blocks, and restores the state in `finally`; converts the viewport with `Point2ChartPoint` at the left, right, top and bottom edges (`TryViewport`); publishes its data under a `lock` (`Publish` / `Snapshot`); converts opacity with `OpacityAlpha(fraction) = round(fraction × 255)`; and does **not** call `ReDraw()` from `CalcBar` (comment: price updates already repaint the chart and call `Draw`; another `ReDraw` clears the overlay and paints it again).
- `_RateOfChange.Strategy.CS` — draws in `EDrawPhases.Final` and converts with `ChartPoint2Point`. It shows that `Final` also works, but the new indicators follow the `BeforeSeries` + `FinalDraw` pattern of `_VolumeProfileBaseLog`, which is the tested overlay.

**Not yet verified natively (implementation must confirm on EttienneMiniPC before relying on it):**
1. Whether `Draw` is called once per phase per paint, and whether `FinalDraw` is true on exactly one call per phase.
2. Whether `BarIndex2PointX(uint)` takes the same bar numbering as `Bars.FullSymbolData.Current` or as `Bars.CurrentBar` (they differ by `FullSymbolData.Current − CurrentBar`; `_CustomSignal` uses that offset for PriceAction pivots). Until confirmed, X positions come from `ChartPoint2Point(new ChartPoint(time, price))`.
3. Whether `Point2ChartPoint` returns a usable `Time` beyond the last bar (right margin) and before the first bar.
4. Whether `Draw` can run on a different thread from `CalcBar` (the snapshot hand-off in §4 is safe either way).

## 3. Files and project registration

| File (compiled copy in the repo root; reference copy `indicators/<same name>`) | Kind | Used by |
|---|---|---|
| `_CustomDrawHelper.Function.CS` | Plain classes in `PowerLanguage.Function` (class names = file stem prefix): `CustomDrawView`, `CustomDrawPixels`, `CustomDrawLabels`, `CustomDrawPalette`, `CustomDrawSnapshotBox<T>` | IND-01, IND-02, IND-03 |
| `_IndicatorEngineHost.Function.CS` | `IndicatorEngineHost` and its per-engine adapters (read-only) | IND-01, IND-02, IND-03 |
| `_IND_01_VolumeProfile.Indicator.CS` | Indicator | IND-01 |
| `_IND_02_DvpBands.Indicator.CS` | Indicator | IND-02 |
| `_IND_03_FibonacciLattice.Indicator.CS` | Indicator | IND-03 |

### 3.1 File placement (confirmed by Ettienne, 2026-12-26, t1047u)

- **Compiled files live in the repo root.** MultiCharts compiles the studies in its `StudyServer\Techniques\CS` folder from the repo-root sources, so every compiled indicator `.Indicator.CS` and helper `.Function.CS` file of IND-00 … IND-03 is placed in the repo root, like the other `_*.Indicator.CS` files (for example `_VolumeProfileBaseLog.Indicator.CS`).
- **Reference copies live under `indicators/`.** An exact copy of each of those files is kept under `indicators/` (`indicators/_CustomDrawHelper.Function.CS`, `indicators/_IndicatorEngineHost.Function.CS`, `indicators/_IND_01_VolumeProfile.Indicator.CS`, `indicators/_IND_02_DvpBands.Indicator.CS`, `indicators/_IND_03_FibonacciLattice.Indicator.CS`) for organization and reference. The reference copy has the same file name as its repo-root counterpart.
- **Project registration:** only the repo-root files are added to `PLStudies.csproj`, each as a `<Compile Include="...">`, in the implementation PR. `RepoLintTests` checks that every root `_*.Function/Strategy/Indicator.CS` is listed.

### 3.2 Safety rule for `indicators/` (mandatory)

1. Files under `indicators/` must **not** be added to `PLStudies.csproj` (and not to any other project that compiles the root studies). If they were, C# would fail with duplicate type definitions, because each reference copy declares the same classes as its repo-root counterpart.
2. `RepoLintTests` must verify that no `<Compile Include>` in `PLStudies.csproj` (or the other production projects) points into `indicators/`.
3. `RepoLintTests` must verify **byte-identical sync** between every `indicators/*.CS` reference copy and its repo-root counterpart, and that every indicator or helper file has both copies, so the two never drift. A mismatch, a missing copy, or an extra `indicators/*.CS` file without a root counterpart fails the lint.
4. Any change to an indicator or helper file is made in both copies in the same commit.

### 3.3 Other file rules

- Class names equal file stems (`_IND_01_VolumeProfile`, etc.). The `IND_0n` ids are indicator ids, separate from the strategy catalogue ids.
- A `.Function.CS` file that uses `PowerLanguage.Function` types starts with `using PowerLanguage.Function;` where the #199 lint requires it. The helper uses `System.Drawing` and `System.Drawing.Drawing2D`.
- Namespace: indicators in `PowerLanguage.Indicator`, helpers in `PowerLanguage.Function`.
- Implementation order: IND-00 + IND-01 first (one PR), then IND-02, then IND-03. Each is a separate PR that Ettienne reviews and merges.

## 4. Lifecycle and thread-safe snapshot hand-off

### 4.1 Lifecycle

| Event | Indicator action |
|---|---|
| `Create()` | Set input defaults. Register the drawer once (`ChartCustomDraw.Register(this)`, guarded by `m_registered`). |
| `StartCalc()` | Validate inputs (invalid → log `Error` with the input name, value and allowed range, then throw `ArgumentException`). Build the `InstrumentProfile` and the engine host (§7). Apply the futures footprint guard if a tick-ladder source is selected (§8). Reset all state (recalculation restarts from bar 1). Register if not registered. Call `ChartCustomDraw.ReDraw()` once. |
| `CalcBar()` | Only on closed bars (`Bars.Status == EBarState.Close`) feed the host and update the indicator's model. On the last bar of a historical calculation, and on each new closed bar in real time, publish an **immutable** render snapshot (§4.2). Never call `ReDraw()` from `CalcBar`. |
| `StopCalc()` | Unregister (guarded), publish an empty snapshot, call `ReDraw()` once so the overlay clears. |
| `Destroy()` | Same as `StopCalc()` (idempotent). |
| `Draw(context, phase)` | UI side. Reads the latest published snapshot; never touches engine objects. |

### 4.2 Snapshot hand-off

- `CustomDrawSnapshotBox<T>` holds one reference to an immutable snapshot of type `T` (arrays and lists that are never modified after publishing). `Publish(T)` and `Get()` swap or read the reference inside one `lock (m_gate)`, as `_VolumeProfileBaseLog.Publish` / `Snapshot` do.
- The calculation side builds a new snapshot object and publishes it; it never mutates a published one. The draw side takes the reference once at the start of `Draw` and uses it for the whole paint.
- Snapshots carry a monotonically increasing `revision`. `Draw` uses it only for diagnostics.
- Large histories: the snapshot stores per-bar or per-window records in arrays indexed for binary search by time, so `Draw` walks only records that can overlap the viewport (§6.4).
- Memory bound: each indicator input `MaxHistoryRecords` (default per indicator) caps stored records; older records are dropped from the front and the drop is logged once at `Info`.

### 4.3 Repaint policy

- Historical calculation: MultiCharts paints after the calculation, so no `ReDraw()` is needed per bar.
- Real time: new ticks and bars repaint the chart and call `Draw`. `CalcBar` publishes; it does not call `ReDraw()`.
- `ReDraw()` is allowed only in `StartCalc()` (once) and in `StopCalc()` / `Destroy()` (once), and in response to a user input change that MultiCharts handles by recalculating.
- `VisibleRange` (IND-01) depends on the viewport, which changes on scroll and zoom without a new bar. Scrolling and zooming repaint the chart, so `Draw` recomputes the visible-range profile from the published bar records when the viewport bounds differ from the last drawn bounds. It caches the result keyed by `(firstVisibleBar, lastVisibleBar, revision)` so repeated paints of the same viewport do no work.

## 5. Paint rules

### 5.1 Phases

| Layer | Phase | Reason |
|---|---|---|
| Histogram fills, value-area shading, band shading, confluence bands, VA boxes | `EDrawPhases.BeforeSeries` | Behind the price bars, so candles stay readable. |
| Profile outlines, POC / VAH / VAL lines, DVP rails, Fib rays, anchor connectors | `EDrawPhases.BeforeSeries` | Lines of the overlay sit with their fills. |
| Text labels, badges, markers (HVN/LVN, roll, anchors, KD-09 badge), right-margin labels | `EDrawPhases.BeforeFGShapes` | In front of the bars, so text is not hidden. |

`Draw` returns immediately for any other phase. Each phase that draws also applies the `FinalDraw` gate.

### 5.2 Anti-flicker gate

- Draw only when `context.FinalDraw` is true. Earlier dirty-rectangle passes are wiped when the price series updates, which causes flicker (the `_VolumeProfileBaseLog` finding).
- Return if `context`, `context.graphics` or `context.Environment` is null, or if `context.DrawRect` is narrower or shorter than 1 px.

### 5.3 State, clipping and disposal

```csharp
void IChartCustomDrawer.Draw(DrawContext context, EDrawPhases phase)
{
    if (phase != EDrawPhases.BeforeSeries && phase != EDrawPhases.BeforeFGShapes) return;
    if (context == null || context.graphics == null || context.Environment == null) return;
    if (!context.FinalDraw) return;
    RectangleF view = context.DrawRect;
    if (view.Width < 1f || view.Height < 1f) return;
    RenderSnapshot snap = m_box.Get();
    if (snap == null || snap.IsEmpty) return;

    Graphics g = context.graphics;
    GraphicsState state = g.Save();
    try
    {
        g.SetClip(view);
        CustomDrawView v = CustomDrawView.From(context, view);
        if (phase == EDrawPhases.BeforeSeries) DrawShapes(context, g, v, snap);
        else DrawLabels(context, g, v, snap);
    }
    catch (Exception ex)
    {
        LogDrawErrorOnce(ex);   // never throw out of Draw
    }
    finally
    {
        g.Restore(state);
    }
}
```

- Every `Pen`, `Brush`, `Font`, `GraphicsPath` and `StringFormat` is created in a `using` block (or disposed in `finally`). Nothing GDI+ is kept between paints except immutable colour values.
- An exception inside `Draw` is caught, logged once per distinct message (`Error`), and the paint ends cleanly. A drawing fault must never stop the chart.
- Pens and brushes are cached per paint in local variables, not created per row.

### 5.4 Axis awareness

- `Price2Y(double)` is the only price-to-Y conversion, so linear, semilog (`IsAxisSemilog()`) and inverted (`IsAxisInvert()`) axes all map correctly. Never compute Y from a linear interpolation of the viewport prices.
- A price band `[lo, hi]` maps to Y from `Price2Y(hi)` and `Price2Y(lo)`; on an inverted axis the top and bottom swap, so the helper orders them with `Math.Min` / `Math.Max`.
- Semilog: a band's pixel height is not proportional to its price height. Row merging (§6.5) works in pixels, so it stays correct.

## 6. Coordinates, viewport and pixel rows

### 6.1 `CustomDrawView`

Built once per paint from `DrawContext`:
- `RectangleF View` = `context.DrawRect`.
- `DateTime LeftTime`, `RightTime`: from `Point2ChartPoint(new PointF(View.Left, midY))` and `Point2ChartPoint(new PointF(View.Right, midY))`.
- `double PriceTop`, `PriceBottom`: from `Point2ChartPoint` at the top and bottom middle, ordered by axis inversion.
- `uint FirstVisibleBar`, `LastVisibleBar`: from `PointX2BarIndex((int)View.Left)` and `PointX2BarIndex((int)View.Right)`.
- `bool Semilog`, `bool Inverted`.
- `float BarPitchPx` = `context.Environment.ChartBarCloseDistance` (pixels per bar slot), used for widths that are expressed in bars.

### 6.2 X from time

- `float XOf(DateTime t, double price)` = `ChartPoint2Point(new ChartPoint(t, price)).X`.
- Records are anchored by bar **time**, not bar number, so the overlay stays aligned when the chart is scrolled.
- A time to the right of the last bar (for example a naked-POC extension or a Fib ray to the right edge) is drawn to `View.Right` when its X is beyond the view or cannot be converted.

### 6.3 Right margin

Right-anchored overlays (composite profiles, visible-range profiles, the DVP manifold panel, Fib labels) use a margin strip set by the `RightMarginPx` input (default 140 px, ≥ 0). Labels are placed inside the view and clipped to it.

### 6.4 Viewport culling

- Records are sorted by start time. `Draw` binary-searches the first record whose end time is ≥ `LeftTime` and walks until a record starts after `RightTime` (plus any extension such as a naked-POC line, which is stored with its own end time).
- A record whose price range `[low, high]` does not intersect `[PriceBottom, PriceTop]` (with a small pad) is skipped.
- Only records that pass both tests are converted to pixels.

### 6.5 Sub-pixel row merging

When zoomed out, one tick row can be less than one pixel high. Drawing every row wastes time and produces moiré.
- Compute the pixel span of each row: `yTop = Price2Y(rowPrice + tick/2)`, `yBottom = Price2Y(rowPrice − tick/2)`.
- Consecutive rows whose union spans **≤ 1 px** are merged into one drawn rectangle whose value is the **sum** of the merged rows (volume) — never the max — so the histogram area stays proportional to volume. The POC row is never merged away: a merged group that contains the POC keeps the POC flag.
- Rows taller than 1 px are drawn individually, with a minimum height of 1 px.
- Merging is computed per paint from the current zoom, and cached with the viewport key.

### 6.6 Opacity

`alpha = (int)Math.Round(Clamp01(fraction) × 255)`, as `_VolumeProfileBaseLog.OpacityAlpha`. Inputs outside `[0, 1]` are rejected in `StartCalc()`.

## 7. Read-only indicator engine host

`IndicatorEngineHost` (in `_IndicatorEngineHost.Function.CS`) wires the existing engines for an indicator. It is created in `StartCalc()` and fed closed Data1 bars (and closed higher-timeframe bars where an indicator needs them) in `CalcBar()`. It exposes read-only results. It does not duplicate engine math.

### 7.1 Instrument and clock

- `InstrumentProfile.Build(InstrumentProfile.Inputs, InstrumentConfig, errorSink)` with inputs from `InstrumentMcFields.Read(Bars.Info, cls)` gives the asset class, tick (`MinMove / PriceScale`), root and calendar. The host builds the profile with the default `InstrumentConfig`.
- Bar time → ET: `TimeZoneInfo.ConvertTime(barTime, profile.barZone, RthRows.EasternZone())`, using the profile's `barZone`. If the bar zone is already ET, the conversion is the identity.
- Session clock: `_CmeSessionClock` with the CME holiday table for futures (`IsGlobexClosedDay`, `IsNoRthDay`, `HolidayHaltEt`, `RthEarlyCloseEt`, `RthValueEndEt`, `GlobexDateEt`). `RthValueEndEt(globexDate)` returns the early RTH close when it is earlier, else `RthValueEnd` (default 16:00 ET). The RTH value window for close-stamped bars is `(RthStart, RthValueEndEt]` (`IsRthValueBarEt`).
- Stocks / ETFs: RTH is the profile's RTH split (`profile.exchangeRth`: `start`, `valueEnd`, `end`) on the NYSE calendar; early closes use the NYSE early-close days where the calendar provides them. Non-futures without overnight trading have no `GlobexDay`; IND-01 §4.2 defines the fallback.
- Early-close note: the CME equity-index early RTH close in `_CmeHolidays.Rules` is 13:15 ET (`EarlyCloseEt`, 12:15 CT); 13:00 ET (`HolidayHaltEt`, 12:00 CT) is the holiday halt. The specs use the calendar values, not a fixed 13:00.

### 7.2 Bars

- `_BarRing` keeps the closed bars (`RingBar`: `bar`, `time`, `tradingDay`, `o`, `h`, `l`, `c`, `v`, `up`, `down`, `rth`, `rollBar`, `rollMixed`). Capacity: `BarRingConfig.MaxAutoBars` (40,000) unless the indicator needs more history; IND-01 keeps its own compact per-bar records for windows older than the ring.
- Bar numbering: `RingBar.bar` = `Bars.FullSymbolData.Current` (as `_CustomSignal` does for DVP).

### 7.3 Engines by indicator

| Engine | Type visibility | IND-01 | IND-02 | IND-03 |
|---|---|---|---|---|
| `_ProfileMath.Accumulator`, `_ProfileMath.ValueAreaExpansion`, `_ProfileMath.Prominence`, `_ProfileMath.ToDense` | public | yes | — | — |
| `_BarLadderStore` / `LadderBar` (`LadderBar.total`, `_BarLadderStore.Dense`) | public | optional tick-ladder source | — | — |
| `_TodNormaliser` (`VolumePool`, `Add`, `Sessions`) | **internal** sealed | `f-tod` weights | — | — |
| `_DvpEngine` (`OnBar`, `Snapshot`, `RailsOf`, `LatticeOf`, `Stream`) | **internal** sealed | — | yes | `DvpLattice` mode |
| `DvpPaBridge` (fills `DvpPivots` from `_PriceActionEngine`) | **internal** static | — | optional `DvpConf` markers | `DvpLattice` mode |
| `_FibLevels` (`FibCore`, `FibHtfFeed`, `FibClusterer`, `FibConfluence`, `FibAtr5`, `FibRthBucket`) | public (except `FibRange`) | — | — | `G0FibMtf` mode |
| `_RollDetector` | public | roll markers | roll styling | roll resets |

Internal types are visible to the indicators because all root studies compile into the same `PLStudies` assembly. The host uses them directly; it does not use reflection.

### 7.4 Known access limits (no engine edits)

- **DVP manifold rows.** `DvpStream` keeps its `DvpManifold` in private slots, and `_DvpEngine` exposes rails and snapshots but no manifold rows. The IND-02 side panel therefore builds a **display copy**: a private `DvpManifold(cfg.manRows, cfg.splitFlow)` filled with the public `DvpManifold.Build(fit, high, low, vol, up, down, manSpan, tick, vaFraction, nodeProm, maxNodes)`, using `DvpStream.FitFor(snap)` and the window bars from the ring. This calls the engine's own math; it does not reimplement it. The panel is built only when it is switched on, and only for the newest visible snapshot.
- **DVP lattice pivots.** `DvpStream.LatticeFor` builds from `st.Pivots`, which the host must fill. The indicator host owns one `_PriceActionEngine` per range (strength `DvpLattice.Strength(cfg, j)`, `layers = 1`, `pivotMode = EPivotMode.Fractal`, `minBreakoutLayer = 0`, as `_CustomSignal.startDvpPa`), steps it on closed bars, and fills the pivots with `DvpPaBridge.Fill(pa, off, endBar, pivots)` at query time, after the PriceAction engines have stepped the closed bar (the `_CustomSignal.dvpLattice` rule). `_PriceActionEngine` is used, not edited.

### 7.5 Causality

- Every engine value drawn at bar `t` uses only closed bars up to `t` as the engine defines it (DVP rails for bar `t` come from the fit through `t−1`).
- Historical records are stored as they were known at the time. A later bar never changes an earlier drawn record, except for explicitly forward-looking decorations (naked-POC extension ends when touched; developing profiles update until their window closes).

## 8. Standing rules that apply to the indicators

1. **Fractions:** every percentage, opacity or fraction input is 0–1.
2. **Inputs:** individual native `[Input]` parameters, no input structs or classes. Each input is documented in the indicator's header with the seven §17 fields: Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned. The header follows the shared core sections used by strategies where they apply to an indicator.
3. **Enums:** multi-value inputs are typed C# enums declared in the indicator or helper. MultiCharts API enums are used typed.
4. **Futures footprint rule:** if IND-01 selects the tick-ladder source (`ProfileSource = TickLadder`) on a futures chart whose Build Volume On is Tick Count, the indicator logs an `Error` and throws at `StartCalc()` with a clear message that Build Volume On must be Trade Volume. On stocks, forex and other non-futures, Tick Count is fine: no exception and no warning. The bar-based source (`OwnBars`) reads bar volume and is not a footprint source, so the guard does not apply to it. The guard reuses the existing typed check (`_OrderFlow.FlowEngine.VolumeBasisError` with the typed `BuildVolumeOn` mapping used by `_VolumeProfileBase.StartCalc`), not a string comparison.
5. **Logging:** optional file log written with per-line `File.AppendAllText` (no `StreamWriter`, no held-open stream). Log lines also go to `Output.WriteLine`. Startup logs one `Info` line with the indicator id, symbol, asset class, tick, detected session clock and the non-default inputs.
6. **Data limits:** specs, tests and reviews never cite 2025–2026 trading results, prices, equity, dollar P&L or risk amounts. Native checks use 2024 data.
7. **No orders:** indicators never call order methods.

## 9. Shared inputs (each indicator repeats them in its own §17 list)

| Input | Type | Default | Notes |
|---|---|---|---|
| `RightMarginPx` | int | 140 | Right-anchored overlays and labels; ≥ 0. |
| `LabelFontSize` | int | 8 | Points; 6–20. |
| `ShowBadge` | bool | true | Status badge in the top-left of the view. |
| `LogFileName` | string | "" | Empty = no file log. |
| `MaxHistoryRecords` | int | per indicator | Stored windows / bars. |

Colours are `Color` inputs, as in `_VolumeProfileBaseLog`.

## 10. Test plan

### 10.1 Off-MultiCharts unit tests (`tests/IndicatorDrawTests/`, new suite)

The helper and host are written so the pure parts compile without MultiCharts (coordinate conversion is injected through a small interface, `IChartCoords`, implemented by an adapter over `IDrawDataEnviroment` in the indicator).

| Id | Check |
|---|---|
| F-T1 | `OpacityAlpha`: 0 → 0, 1 → 255, 0.25 → 64, 0.18 → 46; values outside 0–1 rejected by input validation. |
| F-T2 | Viewport from synthetic coordinates: left/right times and top/bottom prices, including inverted axis. |
| F-T3 | Culling: binary search returns exactly the records overlapping `[LeftTime, RightTime]`, including records that start before and end inside, and extended records (naked POC). |
| F-T4 | Pixel-row merging: rows ≤ 1 px merge with summed values; POC flag kept; rows > 1 px unchanged; semilog spacing handled. |
| F-T5 | Band Y ordering on normal and inverted axes. |
| F-T6 | Snapshot box: publish/get returns the latest reference; a published snapshot is not mutated by later calculation (copy-on-publish test). |
| F-T7 | Label de-collision (`CustomDrawLabels`): overlapping labels are pushed apart by at least the font height, order preserved, kept inside the view. |
| F-T8 | Custom window parser (IND-01 §4.7): valid lists, wrap-around, invalid tokens, `start == end`, too many windows. |
| F-T9 | Session windows: RTH `(09:30, 16:00]`, early-close day clamped by `RthValueEndEt`, no-RTH day skipped, Globex day key from `GlobexDateEt`, week key. |
| F-T10 | `f-tod` weights (IND-01 §5): median from prior completed sessions only, `< 10` sessions → raw fallback, half-day exclusion, cap at `FTodMaxMultiplier`, rescale. |
| F-T11 | Source scan: no `ReDraw()` call inside `CalcBar`; no `StreamWriter`; no `Enum.Parse`; every new file in `PLStudies.csproj`. |

`RepoLintTests` must stay at 0 failures.

### 10.2 Native MultiCharts .NET64 visual checklist (EttienneMiniPC)

1. Indicator compiles in the Study Editor with 0 errors and 0 warnings.
2. Insert on `@ES` 1-minute or 5-minute (2024 data) and on `PLTR` 1-minute. Overlay appears behind the bars; labels in front.
3. Scroll and zoom: no flicker, no lag spikes, overlay stays aligned with bar times.
4. Change the price axis to semilog and inverted: bands and rows stay on the right prices.
5. Change an input: the chart recalculates and the overlay updates once.
6. Remove the indicator: the overlay disappears.
7. Two indicators on one chart (for example IND-01 and IND-02): both draw, no interference.
8. Output log: one startup `Info` line, no repeated errors.

## 11. Decisions and open points

### 11.1 Confirmed decisions

1. **File placement (Ettienne, 2026-12-26, t1047u):** compiled indicator and helper files in the repo root (registered in `PLStudies.csproj`), plus exact reference copies under `indicators/` that are not compiled; `RepoLintTests` checks that `indicators/` is not compiled and that the copies are byte-identical (§3.1, §3.2). Resolved.

### 11.2 Open points for Ettienne

1. Default right margin 140 px.
2. Implementation order IND-00 + IND-01 → IND-02 → IND-03.
