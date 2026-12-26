# IND-00 · Custom-draw foundation for chart indicators — implementation spec

> **Percent, opacity and fraction inputs are 0–1 fractions** (`1` = 100%), per the standing rule from PR #200. This applies to every input in IND-00 … IND-03.

**Rev 1.2 (draft), Saturday 26 Dec 2026 (ET).** Resolves Coder's technical review of Rev 1.1 (Draft PR #246 @ `27c5342`): blockers B1 (instrument profile two-step lifecycle and an `_IndicatorHostHelper` replica of the protected zone / class helpers, §7.1), B2 (host-parity table for the protected host glue, including the futures PriceAction preset and roll resets, §7.6), B3 (`TickLadder` deferred from v1, §8 rule 4), B4 (`VisibleRange` by time from `Point2ChartPoint`; `PointX2BarIndex` / `BarIndex2PointX` dropped from the required contract, §2, §4.3, §6.1); the Step-0 native probe (§10.0); chunked append-only storage and end-of-history detection (§4.2, §4.4); paint-thread logging queue (§4.6); post-merge normalisation (§6.5); manifold panel scope (§7.4); RTH from `profile.exchangeRth` (§7.1); off-MultiCharts test harness notes (§10.1); and the IOG / GDI-cache nits (§4.1, §5.3). All cited members were re-checked against `origin/main` @ `8cd21c9`.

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
| `PowerLanguage.IDrawDataEnviroment` | `ChartPoint Point2ChartPoint(PointF)`, `PointF ChartPoint2Point(ChartPoint)`, `int Price2Y(double)`, `int BarIndex2PointX(uint)`, `uint PointX2BarIndex(int)`, `bool IsAxisSemilog()`, `bool IsAxisInvert()` | Coordinate conversion. The required contract uses only `Point2ChartPoint`, `ChartPoint2Point`, `Price2Y`, `IsAxisSemilog()` and `IsAxisInvert()`. `BarIndex2PointX(uint)` and `PointX2BarIndex(int)` are **optional / unverified** (Rev 1.2, B4): no indicator depends on them, and X positions and visible ranges are computed from bar **times**. |
| `PowerLanguage.ChartPoint` | ctors `ChartPoint(DateTime, double)`, `ChartPoint(int, double)`, `ChartPoint(double)`; props `DateTime Time`, `int? BarNumber`, `double Price`, `ChartPoint Empty` | Use the `(DateTime, double)` ctor for anchors, as `_VolumeProfileBaseLog` does, so an overlay stays on the time axis. |

`PLStudies.csproj` already references `System.Drawing.dll` and `System.Windows.Forms.dll`, so no new assembly reference is needed.

**Existing custom-draw code in the repo (patterns to follow):**
- `_VolumeProfileBaseLog.Indicator.CS` — `[SameAsSymbol(true)]`, implements `IChartCustomDrawer`; registers in `Create()` (guarded by `m_registered`) and again in `StartCalc()` if needed; unregisters in `StopCalc()` and `Destroy()` through `Detach()`; draws only when `phase == EDrawPhases.BeforeSeries` **and** `context.FinalDraw`; saves the graphics state, calls `g.SetClip(context.DrawRect)`, creates pens and brushes in `using` blocks, and restores the state in `finally`; converts the viewport with `Point2ChartPoint` at the left, right, top and bottom edges (`TryViewport`); publishes its data under a `lock` (`Publish` / `Snapshot`); converts opacity with `OpacityAlpha(fraction) = round(fraction × 255)`; and does **not** call `ReDraw()` from `CalcBar` (comment: price updates already repaint the chart and call `Draw`; another `ReDraw` clears the overlay and paints it again).
- `_RateOfChange.Strategy.CS` — draws in `EDrawPhases.Final` and converts with `ChartPoint2Point`. It shows that `Final` also works, but the new indicators follow the `BeforeSeries` + `FinalDraw` pattern of `_VolumeProfileBaseLog`, which is the tested overlay.

**Not yet verified natively (implementation must confirm on EttienneMiniPC before relying on it):**
1. Whether `Draw` is called once per phase per paint, and whether `FinalDraw` is true on exactly one call per phase.
2. Whether `BarIndex2PointX(uint)` takes the same bar numbering as `Bars.FullSymbolData.Current` or as `Bars.CurrentBar` (they differ by `FullSymbolData.Current − CurrentBar`; `_CustomSignal` uses that offset for PriceAction pivots). Rev 1.2: this no longer matters for the indicators, because X positions come from `ChartPoint2Point(new ChartPoint(time, price))` and the visible range comes from `Point2ChartPoint` times (§6.1). The two bar-index conversions stay optional.
3. Whether `Point2ChartPoint` returns a usable `Time` beyond the last bar (right margin) and before the first bar.
4. Whether `Draw` can run on a different thread from `CalcBar` (the snapshot hand-off in §4 is safe either way).
5. Whether `Draw` is non-reentrant and always runs on one UI thread (assumed by any GDI+ cache kept across paints, §5.3), and whether `Point2ChartPoint` at `DrawRect.Left` / `DrawRect.Right` returns usable times when the view extends past the first or last bar (clamped in §6.1).

Items 1–5 are checked by the Step-0 probe (§10.0) before implementation PR #1.

## 3. Files and project registration

| File (compiled copy in the repo root; reference copy `indicators/<same name>`) | Kind | Used by |
|---|---|---|
| `_CustomDrawHelper.Function.CS` | Plain classes in `PowerLanguage.Function` (class names = file stem prefix): `CustomDrawView`, `CustomDrawPixels`, `CustomDrawLabels`, `CustomDrawPalette`, `CustomDrawSnapshotBox<T>` | IND-01, IND-02, IND-03 |
| `_IndicatorEngineHost.Function.CS` | `IndicatorEngineHost` and its per-engine adapters (read-only) | IND-01, IND-02, IND-03 |
| `_IndicatorHostHelper.Function.CS` | `internal static class _IndicatorHostHelper`: typed replicas of the protected `_CustomSignal` / `_VolumeProfileFuturesBase` host glue (§7.1, §7.6), with mandatory parity tests | IND-01, IND-02, IND-03 |
| `_IND_01_VolumeProfile.Indicator.CS` | Indicator | IND-01 |
| `_IND_02_DvpBands.Indicator.CS` | Indicator | IND-02 |
| `_IND_03_FibonacciLattice.Indicator.CS` | Indicator | IND-03 |

### 3.1 File placement (confirmed by Ettienne, 2026-12-26, t1047u)

- **Compiled files live in the repo root.** MultiCharts compiles the studies in its `StudyServer\Techniques\CS` folder from the repo-root sources, so every compiled indicator `.Indicator.CS` and helper `.Function.CS` file of IND-00 … IND-03 is placed in the repo root, like the other `_*.Indicator.CS` files (for example `_VolumeProfileBaseLog.Indicator.CS`).
- **Reference copies live under `indicators/`.** An exact copy of each of those files is kept under `indicators/` (`indicators/_CustomDrawHelper.Function.CS`, `indicators/_IndicatorEngineHost.Function.CS`, `indicators/_IndicatorHostHelper.Function.CS`, `indicators/_IND_01_VolumeProfile.Indicator.CS`, `indicators/_IND_02_DvpBands.Indicator.CS`, `indicators/_IND_03_FibonacciLattice.Indicator.CS`) for organization and reference. The reference copy has the same file name as its repo-root counterpart.
- **Project registration:** only the repo-root files are added to `PLStudies.csproj`, each as a `<Compile Include="...">`, in the implementation PR. `RepoLintTests` checks that every root `_*.Function/Strategy/Indicator.CS` is listed.

### 3.2 Safety rule for `indicators/` (mandatory)

1. Files under `indicators/` must **not** be added to `PLStudies.csproj` (and not to any other project that compiles the root studies). If they were, C# would fail with duplicate type definitions, because each reference copy declares the same classes as its repo-root counterpart.
2. `RepoLintTests` must verify that no `<Compile Include>` in `PLStudies.csproj` **or any other production project, including `PLStudiesPY.csproj`**, points into `indicators/`.
3. `RepoLintTests` must verify **byte-identical sync** between every `indicators/*.CS` reference copy and its repo-root counterpart, and that every indicator or helper file has both copies, so the two never drift. A mismatch, a missing copy, or an extra `indicators/*.CS` file without a root counterpart fails the lint. If the Step-0 probe (§10.0) shows that MultiCharts compiles `.CS` files in subfolders, the reference copies are stored as `indicators/<name>.cs.ref` (or listed only in `indicators/README.md`); the sync check then compares those files instead, and `indicators/` holds no `.CS` file.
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
| `StartCalc()` | Validate inputs (invalid → log `Error` with the input name, value and allowed range, then throw `ArgumentException`). Start the instrument streams (§7.1 step 1: `InstrumentStreams.Start`) and create the engine host (§7). Apply the futures footprint guard if `ProfileSource = TickLadder` is selected (§8 rule 4; v1 then falls back to `BarUniform`). Reset all state (recalculation restarts from bar 1). Register if not registered. Call `ChartCustomDraw.ReDraw()` once. |
| `CalcBar()` | On the first `CalcBar`, finish the instrument profile (§7.1 step 2: `InstrumentStreams.FirstBar`). Flush the paint-thread log queue (§4.5). Only on closed bars (`Bars.Status == EBarState.Close`) feed the host and update the indicator's model. On the last bar of a historical calculation (§4.4), and on each new closed bar in real time, publish the render snapshot (§4.2). Never call `ReDraw()` from `CalcBar`. |
| `StopCalc()` | Unregister (guarded), publish an empty snapshot, call `ReDraw()` once so the overlay clears. |
| `Destroy()` | Same as `StopCalc()` (idempotent). |
| `Draw(context, phase)` | UI side. Reads the latest published snapshot; never touches engine objects. |

- **Bar-close updates (Rev 1.2 nit):** each indicator class carries `[UpdateOnEveryTick(false)]`, so `CalcBar` runs once per closed bar and developing profiles, rails and level sets update at bar close. Intra-bar generation (IOG) is a strategy feature and does not apply to indicators; the indicators never rely on it.

### 4.2 Snapshot hand-off

- `CustomDrawSnapshotBox<T>` holds one reference to an immutable snapshot of type `T` (arrays and lists that are never modified after publishing). `Publish(T)` and `Get()` swap or read the reference inside one `lock (m_gate)`, as `_VolumeProfileBaseLog.Publish` / `Snapshot` do.
- The calculation side builds a new snapshot object and publishes it; it never mutates a published one. The draw side takes the reference once at the start of `Draw` and uses it for the whole paint.
- Snapshots carry a monotonically increasing `revision`. `Draw` uses it only for diagnostics.
- Large histories: the snapshot stores per-bar or per-window records in arrays indexed for binary search by time, so `Draw` walks only records that can overlap the viewport (§6.4).
- **Chunked append-only storage (Rev 1.2):** per-bar records (IND-01 bar records, IND-02 `DvpBarRecord`, IND-03 per-bar membership) live in fixed-size chunks (default 4,096 records per chunk) that are never rewritten once full. A new closed bar appends to the last chunk; the calculation side then publishes a **volatile** `publishedCount` (and the chunk list reference, which changes only when a chunk is added) with `Volatile.Write`. `Draw` reads the count with `Volatile.Read` and walks records `[0, publishedCount)`. Publishing is therefore O(1) per real-time bar, not an O(n) copy of 40,000–60,000 records. Records that can change after publication (the developing profile, a naked-POC end, the newest manifold) are kept in a small separate immutable object swapped by reference under the §4.2 lock. Records are appended in time order, so binary search by time works over the published prefix. When `MaxHistoryRecords` drops old records, the drop advances a published `firstIndex` instead of moving records.
- Memory bound: each indicator input `MaxHistoryRecords` (default per indicator) caps stored records; older records are dropped from the front and the drop is logged once at `Info`.

### 4.3 Repaint policy

- Historical calculation: MultiCharts paints after the calculation, so no `ReDraw()` is needed per bar.
- Real time: new ticks and bars repaint the chart and call `Draw`. `CalcBar` publishes; it does not call `ReDraw()`.
- `ReDraw()` is allowed only in `StartCalc()` (once) and in `StopCalc()` / `Destroy()` (once), and in response to a user input change that MultiCharts handles by recalculating.
- `VisibleRange` (IND-01) depends on the viewport, which changes on scroll and zoom without a new bar. Scrolling and zooming repaint the chart, so `Draw` recomputes the visible-range profile from the published bar records when the viewport time bounds differ from the last drawn bounds. The visible range is defined **by time** (Rev 1.2, B4): `[LeftTime, RightTime]` from `Point2ChartPoint` at `DrawRect.Left` and `DrawRect.Right` (§6.1), clamped to `[firstRecord.Time, lastRecord.Time]`. The result is cached keyed by `(LeftTime, RightTime, publishedCount)` so repeated paints of the same viewport do no work. `PointX2BarIndex` is not used.
- Performance on the UI thread (Rev 1.2): the visible-range histogram is accumulated into a **dense price-bin array** (indexed by tick offset from the range low, grown geometrically), not a `SortedDictionary`. A scroll or zoom that keeps changing the viewport reuses the last computed profile until the viewport has been stable for one paint or the change exceeds a small threshold (debounce), and the number of bars accumulated per paint is capped by `VisibleRangeMaxBars` (IND-01 §4.5); beyond the cap the profile is built from evenly strided bars and the badge shows `SAMPLED`. Scrolling 60,000 bars must stay smooth.

### 4.4 End of historical calculation

- The last historical bar is detected with `Bars.LastBarOnChart` (used by existing studies such as `_CheckData.Strategy.CS` and `_FibLevelsTest.Strategy.CS`). Equivalent fallback: `Bars.Status == EBarState.Close && Environment.IsRealTimeCalc` on the first real-time calculation. At that bar the indicator publishes the snapshot once for the whole history; afterwards it publishes on each new closed bar.
- During the historical calculation, per-bar records are appended to the chunked store (§4.2) but no per-bar snapshot object is built.

### 4.5 Logging from `Draw`

- `LogDrawErrorOnce` (and any other diagnostic raised inside `Draw`) must **never** call `Output.WriteLine` or `File.AppendAllText` on the paint thread. It enqueues the level and message into a thread-safe queue under its own lock, the same pattern as `OrderFlowHostState.Enqueue` / `TakeQueue` (`_OrderFlow.Function.CS:1267`), and remembers distinct messages so each is queued once.
- `CalcBar` drains the queue (`TakeQueue`) and writes the lines with `Output.WriteLine` and, when `LogFileName` is set, per-line `File.AppendAllText`. Lines queued after the last `CalcBar` are written in `StopCalc()`.
- Unit test F-T13 checks that the `Draw` path contains no `Output.WriteLine` or `File.AppendAllText` call.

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
        LogDrawErrorOnce(ex);   // never throw out of Draw; only enqueues (§4.5)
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
- If an implementation keeps a GDI+ cache across paints (for example pens keyed by colour), that cache assumes `Draw` is non-reentrant and runs on a single UI thread. The Step-0 probe (§10.0) verifies this; if it does not hold, no GDI+ object is kept between paints.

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
- Visible range **by time** (Rev 1.2, B4): `LeftTime` and `RightTime` above are the visible range. They are clamped to the published records: `LeftTime = max(LeftTime, firstRecord.Time)` and `RightTime = min(RightTime, lastRecord.Time)`, so a view that extends before the first bar or into the right margin still maps to real records. No bar-index conversion is used. `PointX2BarIndex` / `BarIndex2PointX` are optional and unverified (§2) and must not be required by any indicator.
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
- **Post-merge normalisation (Rev 1.2):** a merged group holds the sum of its rows, so its value can exceed the largest single row before merging. Each paint therefore computes the width scale from the **post-merge maximum**: `width = value / max(postMergeMax, ε) × MaxWidthPct × windowPixelWidth` (and the equivalent for right-anchored and `MinProfileWidthPx` widths). No drawn row, merged or not, is wider than its `MaxWidthPct` width.
- Merging is computed per paint from the current zoom, and cached with the viewport key.

### 6.6 Opacity

`alpha = (int)Math.Round(Clamp01(fraction) × 255)`, as `_VolumeProfileBaseLog.OpacityAlpha`. Inputs outside `[0, 1]` are rejected in `StartCalc()`.

## 7. Read-only indicator engine host

`IndicatorEngineHost` (in `_IndicatorEngineHost.Function.CS`) wires the existing engines for an indicator. It is created in `StartCalc()` and fed closed Data1 bars (and closed higher-timeframe bars where an indicator needs them) in `CalcBar()`. It exposes read-only results. It does not duplicate engine math.

### 7.1 Instrument and clock

**Two-step profile lifecycle (Rev 1.2, B1).** The host follows exactly the `_CustomSignal` sequence (`buildProfiles()` in `StartCalc`, `profilesFirstBar()` on the first `CalcBar`):

1. **`StartCalc()` — `InstrumentStreams.Start(ds, inputs, startCalcSessions, InstrumentConfig, errorSink, warnSink)`** for each stream the indicator uses (Data1, plus DVP / Fib streams). `inputs` comes from `InstrumentMcFields.Read(info, cls)`, with `cls = _IndicatorHostHelper.ClassOf(info.Category)`, and the strict zones are filled as `_CustomSignal` fills them: `inputs.barZoneSetting = $"{info.TimeZone}"`, `inputs.exchangeZoneId = _IndicatorHostHelper.ExchangeTimeZoneId(info.Exchange)`, `inputs.exchangeZone = exchangeZoneId == null ? null : _IndicatorHostHelper.FindTzStrict(exchangeZoneId)`, `inputs.barZone = _IndicatorHostHelper.StrictBarTimeZone(info)`. `startCalcSessions = SessionReader.Read(BarsOfData(ds))`. `Start` calls `InstrumentProfile.Build`, which gives the asset class, tick (`MinMove / PriceScale`), root and calendar, and refuses with `tz:bar` when `barZone` is null (`_InstrumentProfile.Function.CS:1473`). The profile returned here has `exchangeRth`, `rthSplit` and `hasOvernight` **not yet set**.
2. **First `CalcBar()` — `InstrumentStreams.FirstBar(ds, firstBarSessions, firstBarTime, catLabel, tzLabel, bvoLabel, errorSink)`** for every pending stream. `firstBarSessions = SessionReader.Read(BarsOfData(ds))`, `firstBarTime = BarsOfData(ds).Time[0]`. `FirstBar` calls `InstrumentProfile.WithSessions(startCalc, firstBar, firstBarTime, errorSink)` (`_InstrumentProfile.Function.CS:1493`), which runs the S1 checks (`sessions:none` / `sessions:changed`: `Error` line, then throw) and sets `sessions`, `exchangeSessions`, `hasOvernight`, `rthSplit` and `exchangeRth`. The returned `INSTR` line is logged at `Info`.
3. Session-dependent setup (RTH windows, `CustomWindows` presets, session clock) runs only after step 2, on the first `CalcBar`. Nothing reads `exchangeRth`, `rthSplit` or `hasOvernight` before then. Bars are buffered until the profile is complete, then processed in order.

**`_IndicatorHostHelper` (Rev 1.2, B1).** `ClassOf(ESymbolCategory)` (`_CustomSignal.Strategy.CS:5204`), `strictBarTimeZone(IInstrumentSettings)` (`:5845`), `exchangeTimeZoneId(string)` (`:5696`) and `findTzStrict(string)` (`:5862`) are `protected` in `_CustomSignal`, so an `IndicatorObject` cannot call them. `_CustomSignal.Strategy.CS` is **not modified**. Instead `_IndicatorHostHelper.Function.CS` declares `internal static class _IndicatorHostHelper` with typed replicas that copy the bodies exactly:

| Replica | Source | Behaviour copied |
|---|---|---|
| `EAssetClass ClassOf(ESymbolCategory c)` | `_CustomSignal.ClassOf` (`:5204`) | exhaustive typed switch; `Future` / `FutureRolover` → `Future`, `Stock` → `Stock`, `Forex` → `SpotFx`, `Crypto` → `Crypto`, `Index` → `Index`, the listed option / fund / other categories → `Unsupported`; an unmapped value throws `InvalidOperationException` with the same message |
| `TimeZoneInfo StrictBarTimeZone(IInstrumentSettings info)` | `_CustomSignal.strictBarTimeZone` (`:5845`) | `Local` → `TimeZoneInfo.Local`, `GMT` → UTC, `Exchange` → exchange zone or null, anything else → null; no fallback zone |
| `string ExchangeTimeZoneId(string exchange)` | `_CustomSignal.exchangeTimeZoneId` (`:5696`) | returns `exchangeZoneIdOf(exchange)` (exact, case-insensitive token match) |
| `TimeZoneInfo FindTzStrict(string id)` | `_CustomSignal.findTzStrict` (`:5862`) | `FindSystemTimeZoneById`, null on `TimeZoneNotFoundException` / `InvalidTimeZoneException` |

`exchangeZoneIdOf(string)` is itself `protected static` (`_CustomSignal.Strategy.CS:5261`), so `_IndicatorHostHelper` also holds a typed replica `ExchangeZoneIdOf(string)` with the same exchange table, covered by the same parity test. A **mandatory parity unit test** (F-T14) compares every replica with the `_CustomSignal` member through a test subclass that exposes the protected members: `ClassOf` for **every** `ESymbolCategory` value plus one undefined value, and the zone helpers for `Local`, `GMT`, `Exchange` with known and unknown exchanges, an unknown `RequestTimeZone`, and resolvable / unresolvable ids. Any difference fails the test.

- Bar time → ET: `TimeZoneInfo.ConvertTime(barTime, profile.barZone, RthRows.EasternZone())`, using the profile's `barZone`. If the bar zone is already ET, the conversion is the identity.
- Session clock: `_CmeSessionClock` with the CME holiday table for futures (`IsGlobexClosedDay`, `IsNoRthDay`, `HolidayHaltEt`, `RthEarlyCloseEt`, `RthValueEndEt`, `GlobexDateEt`). `RthValueEndEt(globexDate)` returns the early RTH close when it is earlier, else `RthValueEnd` (default 16:00 ET). The RTH value window for close-stamped bars is `(RthStart, RthValueEndEt]` (`IsRthValueBarEt`).
- **RTH per instrument (Rev 1.2):** the RTH window of every instrument comes from `profile.exchangeRth` (`start`, `valueEnd`, `end`), which is filled from the `RthRows` table after `WithSessions`. `exchangeRth` is in **exchange time** (`RthSplit.Of(exch, assetClass, root)`), except the `EquityIndexLegacy` split of ES / NQ / MES / MNQ / NES / NNQ, which is already Eastern (`_CustomSignal.RegularEndOf` handles the same distinction). The host converts a `RootTable` split from `profile.exchangeZone` to ET with the zones themselves before comparing with ET bar times. So CL / MCL (08:00–13:30 CT = 09:00–14:30 ET), GC / MGC (07:20–12:30 CT), ZN and 6E (07:20–14:00 CT) use their own exchange RTH, not a hardcoded 09:30–16:00 ET. If `exchangeRth` is null (no row), the window is the instrument's chart session and the badge shows `SESSION`.

- Stocks / ETFs: RTH is the profile's RTH split (`profile.exchangeRth`: `start`, `valueEnd`, `end`) on the NYSE calendar; early closes use the NYSE early-close days where the calendar provides them. Non-futures without overnight trading have no `GlobexDay`; IND-01 §4.2 defines the fallback.
- Early-close note: the CME equity-index early RTH close in `_CmeHolidays.Rules` is 13:15 ET (`EarlyCloseEt`, 12:15 CT); 13:00 ET (`HolidayHaltEt`, 12:00 CT) is the holiday halt. The specs use the calendar values, not a fixed 13:00.

### 7.2 Bars

- `_BarRing` keeps the closed bars (`RingBar`: `bar`, `time`, `tradingDay`, `o`, `h`, `l`, `c`, `v`, `up`, `down`, `rth`, `rollBar`, `rollMixed`). Capacity: `BarRingConfig.MaxAutoBars` (40,000) unless the indicator needs more history; IND-01 keeps its own compact per-bar records for windows older than the ring.
- Bar numbering: `RingBar.bar` = `Bars.FullSymbolData.Current` (as `_CustomSignal` does for DVP).
- Ring records are built by the `_IndicatorHostHelper` replica of `ringBarOf(int ds, int ago = 0)` (`_CustomSignal.Strategy.CS:3505`), including `tradingDay = tradingDayKey(t)`, `rth = isRthBar(t)` and the roll flags `rollBar` / `rollMixed` (§7.6).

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

Internal types should be visible to the indicators if all root studies compile into the same `PLStudies` assembly, but no existing `*.Indicator.CS` uses them, so this is **proven only for strategies**. The Step-0 probe (§10.0) confirms it from an indicator before PR #1. The host uses them directly; it does not use reflection.

### 7.4 Known access limits (no engine edits)

- **DVP manifold rows.** `DvpStream` keeps its `DvpManifold` in private slots, and `_DvpEngine` exposes rails and snapshots but no manifold rows. The IND-02 side panel therefore builds a **display copy**: a private `DvpManifold(cfg.manRows, cfg.splitFlow)` filled with the public `DvpManifold.Build(fit, high, low, vol, up, down, manSpan, tick, vaFraction, nodeProm, maxNodes)`, using `DvpStream.FitFor(snap)` and the window bars from the ring. This calls the engine's own math; it does not reimplement it. The panel is built only when it is switched on, and only for the **newest bar's** snapshot (the latest closed bar of the DVP stream), not for the newest visible snapshot when the chart is scrolled back. It is rebuilt in `CalcBar` when that snapshot changes and published as the small separate object of §4.2. `DvpManifold.Build` needs exactly `fit.n` window bars, oldest first, ending at `t−1` (`i = n − 1` = bar `t−1`); after a roll truncation `n < winLen`, so the host takes the last `fit.n` ring bars, not `winLen` bars. `FitFor(snap)` serves only the cached slot just queried, so it is called right after `Snapshot` on the same bar (IND-02 §6).
- **DVP lattice pivots.** `DvpStream.LatticeFor` builds from `st.Pivots`, which the host must fill. The indicator host owns one `_PriceActionEngine` per range (strength `DvpLattice.Strength(cfg, j)`, `layers = 1`, `pivotMode = EPivotMode.Fractal`, `minBreakoutLayer = 0`, as `_CustomSignal.startDvpPa`), steps it on closed bars, and fills the pivots with `DvpPaBridge.Fill(pa, off, endBar, pivots)` at query time, after the PriceAction engines have stepped the closed bar (the `_CustomSignal.dvpLattice` rule). `_PriceActionEngine` is used, not edited.

### 7.5 Causality

- Every engine value drawn at bar `t` uses only closed bars up to `t` as the engine defines it (DVP rails for bar `t` come from the fit through `t−1`).
- Historical records are stored as they were known at the time. A later bar never changes an earlier drawn record, except for explicitly forward-looking decorations (naked-POC extension ends when touched; developing profiles update until their window closes).

### 7.6 Host-parity table (Rev 1.2, B2)

The host glue that `_CustomSignal` and `_VolumeProfileFuturesBase` use to feed the engines is `protected` (often `protected virtual`) or `private`, so an `IndicatorObject` cannot call it. `_CustomSignal.Strategy.CS` and `_VolumeProfileFuturesBase.Strategy.CS` are **not modified**. `IndicatorEngineHost` calls the `_IndicatorHostHelper` replicas below. Each replica has a **mandatory parity unit test** that compares it with the source member through a test subclass of `_CustomSignal` or `_VolumeProfileFuturesBase` that exposes the protected member (private members are compared through the protected members that use them, or through recorded strategy output).

| Hook | Source on `main` @ `8cd21c9` | Replica in `_IndicatorHostHelper` | Parity test |
|---|---|---|---|
| `ClassOf(ESymbolCategory)` | `_CustomSignal` `:5204`, `protected static` | `ClassOf` | F-T14: every `ESymbolCategory` |
| `strictBarTimeZone`, `exchangeTimeZoneId`, `findTzStrict`, `exchangeZoneIdOf` | `_CustomSignal` `:5845`, `:5696`, `:5862`, `:5261`, `protected` | `StrictBarTimeZone`, `ExchangeTimeZoneId`, `FindTzStrict`, `ExchangeZoneIdOf` | F-T14: zone cases |
| `tradingDayKey(DateTime)` | `_CustomSignal` `:5501` `protected virtual` (calendar date, or `autoTradingDay` under `ETradingDayRoll.Auto`); futures override `_VolumeProfileFuturesBase` `:374` → `GlobexDate(barTime)` | `TradingDayKey(barTime, assetClass, roll)`: futures → Globex date; otherwise the base rule | F-T15: futures and non-futures bars around 18:00 ET and midnight |
| `isRthBar(DateTime)` | `_CustomSignal` `:1385` `protected virtual` (always true); futures override `_VolumeProfileFuturesBase` `:515` → `IsRthValueBarEt(ToEastern(barTime))` | `IsRthBar(barTime, assetClass, clock)` | F-T15 |
| `todHalfDay(DateTime)` | `_CustomSignal` `:1415` `protected virtual` (false); futures override `_VolumeProfileFuturesBase` `:509` → `IsNoRthDay or HolidayHaltEt != null or RthEarlyCloseEt != null` | `TodHalfDay(sessionDate, assetClass, clock)` | F-T15: holiday, halt, early-close and normal dates |
| `todMinuteOfSession(DateTime)` | `_CustomSignal` `:1413` `protected virtual` (session clock time of day); futures override `_VolumeProfileFuturesBase` `:502` → ET minute − 18:00, +1440 when negative | `TodMinuteOfSession(barTime, assetClass, profile)` | F-T15 |
| `rthKnown()` | `_CustomSignal` `:521` `protected virtual` (false); futures override `_VolumeProfileFuturesBase` `:518` (true) | `RthKnown(assetClass)` passed to the `_DvpEngine` constructor | F-T15 |
| `ringBarOf(int ds, int ago = 0)` and roll flags | `_CustomSignal` `:3505` `protected`; `rollBar = ago == 0 && rollResetOn(ds)`, `rollMixed = ago == 0 && rollResetOn(ds) && rollMixedOn(ds)` | `RingBarOf(...)` with the host's own roll state | F-T16: ring records incl. roll flags on a recorded roll sequence |
| `m_rollDet` and roll resets | `_CustomSignal` `:4183` `private readonly _RollDetector m_rollDet`; `stepRollDetector()` `:4352`; `rollOn` `:4557`; `rollResetOn` `:4500`; `rollMixedOn` `:4486` | host owns its own `_RollDetector` and reproduces the `stepRollDetector` configuration and the `rollResetOn` rule (roll event or late splice) | F-T16; native DVP-journal comparison (IND-02 §9.2) |
| `presetExtraPriceAction(PriceActionConfig)` | `_CustomSignal` `:1278` `protected virtual` (empty); futures override `_VolumeProfileFuturesBase` `:126` → `c.ApplyPresetDefaults(EPriceActionPreset.Futures)`; called by `startDvpPa` (`:766`) | `PresetExtraPriceAction(c, assetClass)`: futures → `c.ApplyPresetDefaults(EPriceActionPreset.Futures)`, otherwise no change | F-T17: pivot-engine config equal to `startDvpPa` on futures and non-futures |
| `pa.OnRoll` before `pa.Step` | `_CustomSignal.stepDvp` `:830`: `if (rollResetOn(ds)) pa.OnRoll(b.Time[0]);` then `pa.Step(b)` | host `StepDvp`: same order, same roll condition | F-T17: pivots across a roll |
| `stepDvp()` order | `_CustomSignal` `:817` `private`: on a closed bar of the stream, step DVP-owned PA engines (with `OnRoll`), then `m_dvp.OnBar(ds, r, todHalfDay(r[0].tradingDay))` | host `StepDvp` | F-T17 |
| DVP lattice query | `_CustomSignal.dvpLattice` `:748` `private`: fill `st.Pivots` with `DvpPaBridge.Fill(pa, off, s.endBar, pivots)` at query time, `off = FullSymbolData.Current − CurrentBar`, then `LatticeOf` | host `DvpLattice(...)` | F-T17 |
| `dvpEndAgo` | `_CustomSignal` `:524` `private` → `DvpHtf.EndAgo(b.Status == EBarState.Close, ring.Count, ring[0].bar, b.FullSymbolData.Current)` | calls the public `DvpHtf.EndAgo` with the same arguments (`endAgo = 1` on Data1 closed bars) | F-T17 |
| `volumeBasisOf(BuildVolumeOn)` | `_CustomSignal` `:2374` `protected static` | `VolumeBasisOf(BuildVolumeOn)` | F-T18 |

**Rolls on indicator charts.** Roll detection is a strategy setting (`RollDetection`, default `ERollDetection.Off` in `_CustomSignal` `:4136`). The DVP strategies and `_DvpEngineTest` (`:119`) set `RollDetection = ERollDetection.Table` before `StartCalc`, because the DVP engine reads the mode there. The indicator host therefore uses `Table` on futures charts, with `RollTableFromProfile = true` so the roll dates come from the Data1 instrument profile (`_CustomSignal` `:4221`; `RollTableFromProfile` defaults to `false`, `:4161`) and `RollGapTicks` 8, and `Off` on non-futures. An indicator input `RollDetection` (`ERollDetection`, default `Table` on futures, `Off` otherwise) lets Ettienne match a strategy that uses another mode. The host steps its detector on each closed Data1 bar before building the ring record, sets `rollBar` / `rollMixed` as `ringBarOf` does, and calls `pa.OnRoll` before `pa.Step` on a reset bar. Without this, DVP windows would not truncate at rolls and lattice pivots would carry across rolls, so IND-02 / IND-03 on `@ES` would differ from the strategy journals.

**Futures PriceAction preset.** On futures charts each DVP lattice pivot engine config gets `ApplyPresetDefaults(EPriceActionPreset.Futures)` before `Validate()` and `Configure()`, as `startDvpPa` does through `presetExtraPriceAction`. On non-futures charts no preset is applied, as in the `_CustomSignal` default.

## 8. Standing rules that apply to the indicators

1. **Fractions:** every percentage, opacity or fraction input is 0–1.
2. **Inputs:** individual native `[Input]` parameters, no input structs or classes. Each input is documented in the indicator's header with the seven §17 fields: Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned. The header follows the shared core sections used by strategies where they apply to an indicator.
3. **Enums:** multi-value inputs are typed C# enums declared in the indicator or helper. MultiCharts API enums are used typed.
4. **Futures footprint rule and `TickLadder` scope (Rev 1.2, B3):** `TickLadder` runtime execution is **deferred from v1** of IND-01. The footprint feed that fills `_BarLadderStore` (`FlowEngine` fed by MC bid/ask levels, QuoteManager tick chunks or IOG trades) is hosted by `private` members of `_CustomSignal`, and IOG is not available to indicators. v1 supports `BarUniform` (default), `Close` and `Typical` through `_ProfileMath.Accumulator`.
   - `EVpSource.TickLadder` stays in the enum. In v1, selecting it logs one startup `Warning` ("TickLadder is not available in v1; using BarUniform") and the indicator runs with `BarUniform`.
   - The futures guard is still specified and still runs when `TickLadder` is selected: on a futures chart whose Build Volume On is Tick Count, the indicator logs an `Error` and throws at `StartCalc()` with a clear message that Build Volume On must be Trade Volume. On stocks, forex and other non-futures, Tick Count is fine: no exception and no warning. The guard uses the public typed check `_OrderFlow.FlowEngine.VolumeBasisError(isFuture, basis, stream)` (`_OrderFlow.Function.CS:487`) with `basis = _IndicatorHostHelper.VolumeBasisOf(Bars.Info.BVO)`, the typed replica of `protected static volumeBasisOf` (`_CustomSignal.Strategy.CS:2374`: `BuildVolumeOn.Volume` → `TradeVolume`, `BuildVolumeOn.TickCount` → `TickCount`, else `Unknown`); no string comparison.
   - The bar-based source (`OwnBars`) reads bar volume and is not a footprint source, so the guard does not apply to it.
   - **v2 requirement:** once an F-OF host is extracted from `_CustomSignal` (a shared-file change that needs Ettienne's approval), `TickLadder` adds ladder rows with `Accumulator.AddRow`, and `f-tod` weighting of ladder rows scales each row by its bar's `f-tod` weight before `AddRow`.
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

### 10.0 Step-0 native probe (mandatory, before implementation PR #1)

A 5-minute scratch indicator on EttienneMiniPC, created and removed by the assistant under the standing permission to set up chart checks, verifies:

1. **`internal` visibility from an indicator.** A temporary `.Indicator.CS` in `StudyServer\Techniques\CS` references `_TodNormaliser`, `_DvpEngine`, `DvpPaBridge` and `_PriceActionEngine` and compiles in the Study Editor with 0 errors. If any is not visible, implementation stops and the finding goes to Ettienne before any engine or shared-file change.
2. **Subfolder scanning.** Byte-identical copies of a scratch indicator are placed in `StudyServer\Techniques\CS\indicators\`. If the Study Editor compile reports duplicate class definitions, MultiCharts scans subfolders: the reference copies are then stored as `indicators/<name>.cs.ref` (or replaced by an `indicators/README.md` index), and the `RepoLintTests` sync check compares those files (§3.2). If the compile succeeds, `.CS` reference copies stay as specified.
3. **Draw behaviour.** The scratch indicator logs the phase, `FinalDraw`, thread id and re-entrancy of each `Draw` call, and the `Time` returned by `Point2ChartPoint` at `DrawRect.Left` / `DrawRect.Right` when the view extends past the first or last bar (§2 items 1, 3, 4, 5).

The probe result is recorded in the PR #1 description, and the scratch studies are removed afterwards.

### 10.1 Off-MultiCharts unit tests (`tests/IndicatorDrawTests/`, new suite)

The helper and host are written so the pure parts compile without MultiCharts (coordinate conversion is injected through a small interface, `IChartCoords`, implemented by an adapter over `IDrawDataEnviroment` in the indicator).

Off-MultiCharts limits (Rev 1.2):
- The Linux `net8.0` test projects have no GDI+ (`System.Drawing.Graphics`, `Pen`, `Brush`, `Font`, `GraphicsPath`, `StringFormat` are not available there). Pure geometry, merging, culling and label layout are tested without GDI+ objects. `CustomDrawLabels` takes an injected text-height delegate (`Func<string, float>` or a line-height value) instead of measuring with `Graphics`, so de-collision is testable off MultiCharts.
- PR #1 adds minimal stubs for `IndicatorObject`, `IChartCustomDrawer`, `DrawContext`, `EDrawPhases` and `IDrawDataEnviroment` to the test harness (as `tests/PriceActionTests/McShim.cs` does for PriceAction), so indicator classes can be compiled and driven off MultiCharts.
- PR #1 adds the three new `RepoLintTests` rules of §3.2: no `<Compile Include>` into `indicators/` in any production project (`PLStudies.csproj` and `PLStudiesPY.csproj`), byte-identical reference copies, and every indicator / helper file present in both places.

| Id | Check |
|---|---|
| F-T1 | `OpacityAlpha`: 0 → 0, 1 → 255, 0.25 → 64, 0.18 → 46; values outside 0–1 rejected by input validation. |
| F-T2 | Viewport from synthetic coordinates: left/right times and top/bottom prices, including inverted axis; `LeftTime` / `RightTime` clamped to `[firstRecord.Time, lastRecord.Time]`; no use of `PointX2BarIndex`. |
| F-T3 | Culling: binary search returns exactly the records overlapping `[LeftTime, RightTime]`, including records that start before and end inside, and extended records (naked POC). |
| F-T4 | Pixel-row merging: rows ≤ 1 px merge with summed values; POC flag kept; rows > 1 px unchanged; semilog spacing handled; widths scaled by the post-merge maximum, so a merged row never exceeds the `MaxWidthPct` width. |
| F-T5 | Band Y ordering on normal and inverted axes. |
| F-T6 | Snapshot hand-off: chunked append-only store returns exactly the published prefix; appending after a read does not change what the reader saw; adding a chunk keeps earlier chunks unchanged; `firstIndex` drop; publish is O(1) (no full copy). |
| F-T7 | Label de-collision (`CustomDrawLabels`): overlapping labels are pushed apart by at least the font height, order preserved, kept inside the view. |
| F-T8 | Custom window parser (IND-01 §4.7): valid lists, wrap-around, invalid tokens, `start == end`, too many windows. |
| F-T9 | Session windows: equity-index RTH `(09:30, 16:00]`; CL / GC / ZN / 6E RTH from `profile.exchangeRth` converted from exchange time to ET; early-close day clamped by `RthValueEndEt`, no-RTH day skipped, Globex day key from `GlobexDateEt`, week key; profile session fields unavailable before `FirstBar`. |
| F-T10 | `f-tod` weights (IND-01 §5): median from prior completed sessions only, `< 10` sessions → raw fallback, half-day exclusion, cap at `FTodMaxMultiplier`, rescale. |
| F-T11 | Source scan: no `ReDraw()` call inside `CalcBar`; no `StreamWriter`; no `Enum.Parse`; every new file in `PLStudies.csproj`. |
| F-T12 | Instrument lifecycle: `InstrumentStreams.Start` in `StartCalc`, `FirstBar` on the first `CalcBar`; `exchangeRth`, `rthSplit`, `hasOvernight` set only after `FirstBar`; unresolved bar zone → `tz:bar` refusal. |
| F-T13 | Paint-thread logging: `Draw` error path only enqueues; queue drained in `CalcBar`; source scan finds no `Output.WriteLine` / `File.AppendAllText` reachable from `Draw`. |
| F-T14 | `_IndicatorHostHelper` parity with `_CustomSignal`: `ClassOf` for every `ESymbolCategory`; `StrictBarTimeZone`, `ExchangeTimeZoneId`, `FindTzStrict`, `ExchangeZoneIdOf` for every zone case (§7.1). |
| F-T15 | Host-glue parity: `TradingDayKey`, `IsRthBar`, `TodHalfDay`, `TodMinuteOfSession`, `RthKnown` equal the `_CustomSignal` and `_VolumeProfileFuturesBase` members (§7.6). |
| F-T16 | Roll parity: host roll detector in `Table` mode flags the same Data1 bars as the strategy path; `RingBarOf` roll flags and `rollMixed` match `ringBarOf`. |
| F-T17 | DVP host parity: futures pivot-engine config includes `ApplyPresetDefaults(EPriceActionPreset.Futures)`; `pa.OnRoll` before `pa.Step` on reset bars; `StepDvp` order; lattice fill at query time; `endAgo` from `DvpHtf.EndAgo`. |
| F-T18 | `VolumeBasisOf` equals `_CustomSignal.volumeBasisOf` for `BuildVolumeOn.Volume`, `TickCount` and another value; v1 `TickLadder` logs one `Warning` and falls back to `BarUniform`; futures Tick Count + `TickLadder` still logs `Error` and throws. |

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
