using System;
using System.Collections.Generic;
using PowerLanguage.Function;
using ATCenterProxy.interop;

namespace PowerLanguage.Strategy
{
	/// <summary>
	/// Delta divergence reversal long for futures. Volume Profile Book 1 chapter 6.1. Scalp.
	/// Keep the shorter-timeframe bias. Long only. No short entry, no scale-out, no breakeven.
	///
	/// Data1  Price. Execution stream. Volume profile is built here by the base.
	/// Data2  Cumulative delta, same bar type and interval as Data1. Required, bar-aligned.
	/// Data3  Daily, same instrument: ADV20 for the #159 sizer (AdvDataStream default 3, pr191-sizing-followup §3.3). Required with
	///        ThreeCap. If Data3 carries a confluence series, add the daily series as Data4 and set AdvDataStream = 4.
	/// Data4+ Optional higher-timeframe price. Point ConfluenceDataStream2 / 3 at those
	///        streams (base properties, default -1 = off). This signal does not build a
	///        confluence engine.
	///
	/// D4 (D-10 spec §8 (a), §10 D4): the stop is max(structural swing-low stop, M-INSTR cost floor); the #159 sizer measures its risk cap on that widened stop
	/// (no separate 1% skip) and the widened stop is the one sent. A wrong-side structural stop and every other skipped entry write a rate-limited Info line.
	///
	/// Inheritance: _DeltaDivRevFuturesLELX : _VolumeProfileFuturesBase : _VolumeProfileBase : _CustomSignal.
	/// Public volume-profile bar indexes are 1-based Status Bar # (FullSymbolData.Current).
	/// </summary>
	// <lelx-rules>
	/// <summary>MC-free LELX rules (unit tested in tests/VpHelperTests).</summary>
	public static class LelxRules
	{
		/// <summary>Safety net for the profile fallback walk (bars without a profile before it stops).</summary>
		public const int WalkMissCap = 20000;

		/// <summary>Loop condition of the profile walk: down to bar 1 (no floor, so closed profiles older than anything
		/// stored are still built on demand, as on main), until lookback completed profiles or WalkMissCap misses.</summary>
		public static bool WalkContinue(int barIndex, int completed, int lookback, int misses)
		{
			return barIndex >= 1 && completed < lookback && misses < WalkMissCap;
		}

		/// <summary>Backward profile walk (main's algorithm plus the miss cap). lookup(bar) returns the profile covering bar or
		/// null; developing profiles are skipped and do not consume lookback; each distinct completed profile is passed to
		/// onCompleted(profile, ordinal) once. Returns the number of completed profiles.</summary>
		public static int WalkProfiles<T>(int asOf, int lookback, Func<int, T> lookup, Func<T, int> startOf, Func<T, bool> isComplete,
			Action<T, int> onCompleted, Action<T> onDeveloping, out int misses, out int stoppedAt) where T : class
		{
			return WalkProfiles<T>(asOf, null, lookback, lookup, startOf, isComplete, onCompleted, onDeveloping, out misses, out stoppedAt);
		}

		/// <summary>As above, but when <paramref name="starts"/> (ascending profile start bars) is non-empty only those bars are
		/// looked up, newest first (one lookup per profile instead of one per bar). Null/empty starts: bar-by-bar walk.</summary>
		public static int WalkProfiles<T>(int asOf, int[] starts, int lookback, Func<int, T> lookup, Func<T, int> startOf, Func<T, bool> isComplete,
			Action<T, int> onCompleted, Action<T> onDeveloping, out int misses, out int stoppedAt) where T : class
		{
			int completed = 0;
			misses = 0;
			HashSet<int> seen = null;   // lazy
			if (starts != null && starts.Length > 0)
			{
				stoppedAt = asOf;
				int last = int.MaxValue;
				for (int i = starts.Length - 1; i >= 0 && completed < lookback && misses < WalkMissCap; i--)
				{
					int bar = starts[i];
					if (bar < 1) continue;   // unreadable start: the bar walk below reaches it
					if (bar > asOf || bar == last) continue;
					last = bar;
					stoppedAt = bar;
					T e = lookup(bar);
					if (e == null) { misses++; continue; }
					int st = startOf(e);
					if (st > 0)
					{
						if (seen == null) seen = new HashSet<int>();
						if (!seen.Add(st)) continue;
					}
					if (!isComplete(e)) { if (onDeveloping != null) onDeveloping(e); continue; }
					completed++;
					onCompleted(e, completed);
				}
				// F1: profiles stored but not in MC's list, or listed with an unreadable start, are only reachable bar by bar.
				// Fall through to the capped bar walk (sharing seen + misses) when the starts pass came up short.
				if (completed >= lookback || misses >= WalkMissCap) return completed;
			}
			int barIndex = asOf;
			while (WalkContinue(barIndex, completed, lookback, misses))
			{
				T extra = lookup(barIndex);
				if (extra == null)
				{
					misses++;
					barIndex--;
					continue;
				}
				int start = startOf(extra);
				if (start > 0)
				{
					if (seen == null) seen = new HashSet<int>();
					if (!seen.Add(start))
					{
						barIndex = start < barIndex ? start - 1 : barIndex - 1;
						continue;
					}
				}
				int next = start > 0 && start <= barIndex ? start - 1 : barIndex - 1;
				if (!isComplete(extra))
				{
					if (onDeveloping != null) onDeveloping(extra);
					barIndex = next;
					continue;
				}
				completed++;
				onCompleted(extra, completed);
				barIndex = next;
			}
			stoppedAt = barIndex;
			return completed;
		}

		/// <summary>Dollar risk actually taken: per-contract risk x final qty (after every cap).</summary>
		public static double RiskDollars(double dollarRiskPerContract, int qty)
		{
			return qty > 0 && dollarRiskPerContract > 0 ? dollarRiskPerContract * qty : 0.0;
		}

		/// <summary>Minimum target profit $: ProfitFactor x actual dollar risk (not a percent-of-equity budget).</summary>
		public static double MinProfit(double profitFactor, double dollarRiskPerContract, int qty)
		{
			return profitFactor * RiskDollars(dollarRiskPerContract, qty);
		}

		// <rb-pure> RB-39/40/41
		/// <summary>RB-41: two swings (or two adjacent bars) belong to the same Globex session when their Globex dates match.</summary>
		public static bool sameGlobexSession(DateTime globexDateA, DateTime globexDateB)
		{
			return globexDateA.Date == globexDateB.Date;
		}

		/// <summary>RB-39: 0 (or less) means unlimited; otherwise block once count reaches the cap.</summary>
		public static bool sessionEntryAllowed(int entriesThisSession, int entriesPerSession)
		{
			return entriesPerSession <= 0 || entriesThisSession < entriesPerSession;
		}

		/// <summary>RB-39: the counter resets at the open of a new Globex session.</summary>
		public static int resetSessionEntries(int entriesThisSession, bool isNewGlobexDay)
		{
			return isNewGlobexDay ? 0 : entriesThisSession;
		}

		/// <summary>RB-40: minutes until the RTH value close (16:00 ET, or an earlier RTH close) from an ET time of day.
		/// The value window is (rthStart, rthValueEnd]; returns -1 when the time is outside that window.</summary>
		public static int minutesUntilRthValueEndEt(TimeSpan timeOfDay, TimeSpan rthStart, TimeSpan rthValueEnd)
		{
			if (timeOfDay <= rthStart || timeOfDay > rthValueEnd)
				return -1;
			return (int)(rthValueEnd - timeOfDay).TotalMinutes;
		}

		/// <summary>RB-40: flatten only when AllowOutsideRth is false. The close is the RTH value end (16:00 ET).
		/// Flatten FlatMinutesBeforeClose minutes before that close, or at once if already outside the RTH value window.
		/// When AllowOutsideRth is true, never flatten here (positions may be held overnight). flatMinutes &lt; 0 disables.</summary>
		public static bool shouldFlatBeforeClose(int flatMinutes, bool allowOutsideRth, bool inRthValue, int minutesUntilRthValueEnd)
		{
			if (flatMinutes < 0)
				return false;
			if (allowOutsideRth)
				return false;
			if (!inRthValue)
				return true;
			return minutesUntilRthValueEnd >= 0 && minutesUntilRthValueEnd <= flatMinutes;
		}
		// </rb-pure>
	}
	// </lelx-rules>

	public class _DeltaDivRevFuturesLELX : _VolumeProfileFuturesBase
	{
		public const int DEFAULT_ADV_DATA_STREAM = 3;   //pr191-sizing-followup §3.3 (Ettienne 2026-12-08 Q2): Data2 is the cumulative delta, so the daily ADV20 series is Data3
		// A structural exit candidate. Eligibility is the conservative touch.
		// The order price is that touch, or the anchor when TargetAtTouch is off.
		private sealed class ExitCandidate
		{
			public double orderPrice;
			public double touchPrice;
			public int sources;
			public int kindRank;
			public double quality;
			public string kind;
		}

		[Input] public double ProfitFactor { get; set; }         // > 0. min profit = ProfitFactor x the dollar risk of the sized qty
		[Input] public int PivotStrength { get; set; }           // >= 1
		[Input] public int EqualLowTicks { get; set; }           // >= 0. stall tolerance vs prior swing low
		[Input] public double MinDeltaRise { get; set; }         // >= 0. delta-chart units
		[Input] public int MaxEntryDistanceTicks { get; set; }   // >= 1. max close distance above swing low
		[Input] public int StopBufferTicks { get; set; }         // >= 0. stop = swing low - buffer
		[Input] public bool RequireBullishClose { get; set; }
		[Input] public bool AllowOutsideRth { get; set; }
		[Input] public bool AllowAsia { get; set; }
		[Input] public bool OneTradePerGlobexDay { get; set; }
		[Input] public int TargetScanCount { get; set; }         // >= 1. passed to GetConfluenceTargets
		[Input] public int ProfileLookback { get; set; }         // >= 1. completed profiles walked for POC/HVN
		[Input] public double HvnStrengthFloor { get; set; }     // 0..1. Node.strength minimum
		[Input] public bool TargetAtTouch { get; set; }          // order at touch; false = anchor/peak
		[Input] public int FlatMinutesBeforeClose { get; set; }  //RB-40: market-exit this many minutes before the 16:00 ET RTH value close when AllowOutsideRth is false; default 5
		// ## 17. Parameters (pr191-sizing-followup rev 2.1: the #159 shared sizer inputs)
		// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
		// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
		// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 3
		// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
		// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1.
		// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
		// Required chart data: a separate DAILY series (1-day bars) of the traded instrument at Data3. ThreeCap needs it for ADV20; without it, or if it is not 1-day, the study stops at StartCalc with SIZE Error.
		// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); AbsoluteSize > 0 (where it exists) overrides the sizer.
		// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		private const string ID = "DDRLE";

		private IOrderMarket m_le;
		private IOrderPriced m_lxStop;
		private IOrderPriced m_lxTgt;
		private IOrderMarket m_lxFlat;   //RB-40

		private bool m_data2Missing;
		private int m_floorTicks;   // D4: M-INSTR cost floor in ticks (ensureFloor); 0 until known
		private bool m_floorBad;
		private bool m_hasPrevSwing;
		private double m_prevSwingLow;
		private int m_prevSwingBar;          // 1-based Status Bar # of the prior confirmed swing
		private int m_lastSwingBar;          // last swing bar identity already consumed

		private bool m_armed;
		private bool m_seenLong;
		private int m_armBar;
		private double m_stopPrice;
		private double m_targetPrice;
		private int m_qty;
		private DateTime m_entryGlobexDate;
		private int m_lastProtectTraceBar;
		private int m_lastEntrySkipBar;
		private bool m_data2ReadyTraced;
		private HashSet<int> m_unconnectedWarned;   // lazy: streams already warned as not connected

		public _DeltaDivRevFuturesLELX(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			base.Create();
			UsesConfluenceZones = true;   // PR #47: ranks confluence targets; enables Atr20d for the zone split

			ProfitFactor = 2.0;
			PivotStrength = 3;
			EqualLowTicks = 1;
			MinDeltaRise = 0;
			MaxEntryDistanceTicks = 8;
			StopBufferTicks = 1;
			RequireBullishClose = true;
			AllowOutsideRth = false;
			AllowAsia = false;
			OneTradePerGlobexDay = false;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = DEFAULT_ADV_DATA_STREAM;   //#159 ThreeCap defaults (pr191-sizing-followup §3.1); AdvDataStream per §3.3 (Ettienne 2026-12-08 Q2)
			TargetScanCount = 12;
			ProfileLookback = 4;
			HvnStrengthFloor = 0.35;
			TargetAtTouch = true;
			FlatMinutesBeforeClose = 5;

			//RB-14: UserSpecified so the computed Send(qty) sizes are the order sizes (every Send in this file passes a qty)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "LEDDR", EOrderAction.Buy));
			m_lxStop = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "LXStp", EOrderAction.Sell, OrderExit.FromAll));
			m_lxTgt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "LXTgt", EOrderAction.Sell, OrderExit.FromAll));
			m_lxFlat = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "DdrFlat", EOrderAction.Sell, OrderExit.FromAll));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   //#159: before base.StartCalc (validation and the loud failures run there)
			base.StartCalc();
			validateInputs();
			m_data2Missing = false;
			m_floorTicks = 0; m_floorBad = false;
			m_hasPrevSwing = false;
			m_prevSwingLow = 0;
			m_prevSwingBar = 0;
			m_lastSwingBar = 0;
			m_entryGlobexDate = DateTime.MinValue;
			m_lastProtectTraceBar = 0;
			m_lastEntrySkipBar = 0;
			m_data2ReadyTraced = false;
			m_unconnectedWarned = null;
			clearTicket();
			m_seenLong = false;
		}

		protected override void CalcBar()
		{
			// Steps VWAP, stamps VpExtra, stamps naked POCs, marks confluence dirty.
			base.CalcBar();
			maintainProtection();

			// The pivot is a closed-bar fact. Protective orders still resend intra-bar.
			if (Bars.Status != EBarState.Close)
			{
				int bar = Bars.FullSymbolData.Current;
				if (bar != m_lastEntrySkipBar)
				{
					m_lastEntrySkipBar = bar;
					trace(ETraceLevel.Debug, $"entry skip bar({bar}) status({Bars.Status}) is not Close");
				}
				return;
			}
			if (!deltaStreamReady())
				return;

			tryConfirmAndEnter();
		}

		/// <summary>D4 (D-10 §2.6 item 2): the M-INSTR cost floor, or one Error and no trades (no fallback floor, as _PS_02 ensureFloor).</summary>
		private bool ensureFloor()
		{
			if (m_floorTicks > 0) return true;
			InstrumentProfile p = null;
			try { p = InstrumentProfileOf(1); } catch (Exception) { p = null; }
			if (!m_floorBad && p != null && p.cost.known && p.costFloorTicks > 0) { m_floorTicks = p.costFloorTicks; return true; }
			string root = p != null && !string.IsNullOrEmpty(p.root) ? p.root : Bars.Info.Name;
			if (!m_floorBad) { m_floorBad = true; trace(ETraceLevel.Error, ID + " Error: unknown-field:cost - no M-INSTR cost floor for " + root + "; no trades this run"); }
			logSkip("no-cost-floor", skip("root(" + root + ")", double.NaN, "M-INSTR cost floor"));
			return false;
		}

		/// <summary>D-10 §2.9: every skip detail ends with risk$/ct(..) rule(..) (the shared _POCPullbackLELX.skipDetail).</summary>
		private static string skip(string body, double riskPerCt, string rule)
		{
			return _POCPullbackLELX.skipDetail(body, riskPerCt, rule);
		}

		private static string px(double v) { return _POCPullbackLELX.px(v); }

		private void validateInputs()
		{
			if (!(ProfitFactor > 0.0))
				throw new ArgumentException("ProfitFactor must be greater than 0.");
			if (PivotStrength < 1)
				throw new ArgumentException("PivotStrength must be 1 or greater.");
			if (EqualLowTicks < 0)
				throw new ArgumentException("EqualLowTicks must be 0 or greater.");
			if (MinDeltaRise < 0.0)
				throw new ArgumentException("MinDeltaRise must be 0.0 or greater.");
			if (MaxEntryDistanceTicks < 1)
				throw new ArgumentException("MaxEntryDistanceTicks must be 1 or greater.");
			if (StopBufferTicks < 0)
				throw new ArgumentException("StopBufferTicks must be 0 or greater.");
			if (TargetScanCount < 1)
				throw new ArgumentException("TargetScanCount must be 1 or greater.");
			if (ProfileLookback < 1)
				throw new ArgumentException("ProfileLookback must be 1 or greater.");
			if (HvnStrengthFloor < 0.0 || HvnStrengthFloor > 1.0)
				throw new ArgumentException("HvnStrengthFloor must be between 0.0 and 1.0.");
			if (FlatMinutesBeforeClose < 0)
				throw new ArgumentException("FlatMinutesBeforeClose must be larger than or equal to zero.");
		}

		// Generated orders are bar-scoped. Resend the frozen stop and target on every
		// CalcBar while the long is open, including intra-bar. Do not flatten because
		// the session filter flipped, and do not move the stop.
		// MarketNextBar is still flat on the signal bar. Keep the ticket until that
		// working entry has been long and is flat again, so the fill bar still has a stop.
		private void maintainProtection()
		{
			int pos = StrategyInfo.MarketPosition;
			int bar = Bars.FullSymbolData.Current;
			if (pos > 0)
			{
				if (!m_seenLong)
					trace(ETraceLevel.Debug, $"position opened bar({bar}) pos({pos}) armed({m_armed}) stop({m_stopPrice}) target({m_targetPrice}) qty({m_qty})");
				m_seenLong = true;
				if (inFlatWindow())
				{
					int qty = pos;
					trace(ETraceLevel.Debug, $"RB-40 flatten {m_lxFlat.Info.Name} qty({qty}) bar({bar})");
					m_lxFlat.Send(qty);
				}
				resendProtection();
				return;
			}

			if (m_seenLong)
			{
				trace(ETraceLevel.Debug, $"position flat after long bar({bar}) clearing ticket stop({m_stopPrice}) target({m_targetPrice}) qty({m_qty})");
				clearTicket();
				m_seenLong = false;
				return;
			}

			if (!m_armed)
				return;

			if (bar > m_armBar)
				resendProtection();

			// Fill bar closed and still flat: the market-next-bar entry did not fill.
			if (bar > m_armBar && Bars.Status == EBarState.Close)
			{
				trace(ETraceLevel.Debug, $"entry unfilled bar({bar}) armBar({m_armBar}) still flat, clearing ticket");
				clearTicket();
			}
		}

		private void resendProtection()
		{
			if (!m_armed || m_qty < 1)
			{
				trace(ETraceLevel.Debug, $"resend skipped armed({m_armed}) qty({m_qty}) stop({m_stopPrice}) target({m_targetPrice})");
				return;
			}
			m_lxStop.Send(m_stopPrice, m_qty);
			m_lxTgt.Send(m_targetPrice, m_qty);
			// Orders are bar-scoped, so one trace per bar is enough. Intra-bar repeats send the same ticket.
			int bar = Bars.FullSymbolData.Current;
			if (bar != m_lastProtectTraceBar)
			{
				m_lastProtectTraceBar = bar;
				trace(ETraceLevel.Debug, $"send LX Stop({m_stopPrice}) LX Target({m_targetPrice}) qty({m_qty}) bar({bar}) status({Bars.Status}) pos({StrategyInfo.MarketPosition})");
			}
		}

		private void clearTicket()
		{
			if (m_armed)
				trace(ETraceLevel.Debug, $"clear ticket armBar({m_armBar}) stop({m_stopPrice}) target({m_targetPrice}) qty({m_qty})");
			m_armed = false;
			m_armBar = 0;
			m_stopPrice = 0;
			m_targetPrice = 0;
			m_qty = 0;
		}

		private bool deltaStreamReady()
		{
			if (m_data2Missing)
			{
				logMissingData("Data2 cumulative delta");
				return false;
			}

			IInstrument delta = null;
			try
			{
				if (MaxDataStream >= 2)
					delta = BarsOfData(2);
			}
			catch
			{
				delta = null;
			}

			if (delta == null)
			{
				m_data2Missing = true;
				logMissingData("Data2 cumulative delta");
				return false;
			}

			if (delta.Info.Resolution.DeltaType == DeltaType.None)
			{
				trace(ETraceLevel.Error, "Data2 is not setup as a cumulative delta chart.");
				throw new Exception("Data2 is not setup as a cumulative delta chart.");
			}

			if (!m_data2ReadyTraced)
			{
				m_data2ReadyTraced = true;
				trace(ETraceLevel.Debug, $"Data2 ready MaxDataStream({MaxDataStream}) deltaType({delta.Info.Resolution.DeltaType}) bar({delta.FullSymbolData.Current})");
			}
			return true;
		}

		private void tryConfirmAndEnter()
		{
			int strength = PivotStrength;
			int span = 2 * strength;
			if (Bars.CurrentBar < span)
			{
				trace(ETraceLevel.Debug, $"pivot skip CurrentBar({Bars.CurrentBar}) span({span})");
				return;
			}

			double swingLow = Bars.Low[strength];
			if (!(swingLow > 0) || double.IsNaN(swingLow) || double.IsInfinity(swingLow))
			{
				trace(ETraceLevel.Debug, $"pivot skip swingLow({swingLow}) ago({strength}) invalid");
				return;
			}

			for (int i = 0; i <= span; i++)
			{
				double low = Bars.Low[i];
				if (low < swingLow)
				{
					trace(ETraceLevel.Debug, $"pivot miss ago({strength}) low({swingLow}) undercut by ago({i}) low({low})");
					return;
				}
			}

			int swingBar = Bars.FullSymbolData.Current - strength;
			if (swingBar < 1 || swingBar == m_lastSwingBar)
			{
				trace(ETraceLevel.Debug, $"pivot duplicate swingBar({swingBar}) lastSwingBar({m_lastSwingBar})");
				return;
			}
			if (m_hasPrevSwing && swingBar <= m_prevSwingBar)
			{
				trace(ETraceLevel.Debug, $"pivot not after previous swingBar({swingBar}) prevSwingBar({m_prevSwingBar})");
				return;
			}

			// First confirmed swing arms the chain. A divergence needs a prior low.
			if (!m_hasPrevSwing)
			{
				trace(ETraceLevel.Debug, $"pivot first swing bar({swingBar}) low({swingLow}) no previous, chain armed");
				rememberSwing(swingBar, swingLow);
				return;
			}

			double tick = tickSize();
			int prevAgo = Bars.FullSymbolData.Current - m_prevSwingBar;
			if (prevAgo < 0)
			{
				trace(ETraceLevel.Debug, $"pivot prevAgo({prevAgo}) invalid, replacing previous swing");
				rememberSwing(swingBar, swingLow);
				return;
			}

			bool diverged = isDeltaDivergence(strength, prevAgo, swingLow, tick);
			bool flat = StrategyInfo.MarketPosition == 0;
			bool session = diverged && sessionAllowsEntry();
			bool dayBlocked = diverged && blockedByDayLimit();
			bool canEnter = diverged && flat && !m_armed && session && !dayBlocked;
			trace(ETraceLevel.Debug, $"swing confirm bar({swingBar}) low({swingLow}) prevBar({m_prevSwingBar}) prevLow({m_prevSwingLow}) tick({tick}) diverged({diverged}) flat({flat}) pos({StrategyInfo.MarketPosition}) armed({m_armed}) session({session}) dayBlocked({dayBlocked}) canEnter({canEnter})");
			if (canEnter)
				enterLong(swingBar, swingLow, tick);
			else if (diverged && !flat)
			{
				trace(ETraceLevel.Debug, $"entry blocked already in position({StrategyInfo.MarketPosition})");
				logSkip("position open", skip("pos(" + px(StrategyInfo.MarketPosition) + ")", double.NaN, "flat only"));
			}
			else if (diverged && m_armed)
			{
				trace(ETraceLevel.Debug, $"entry blocked ticket already armed armBar({m_armBar})");
				logSkip("order pending", skip("armBar(" + px(m_armBar) + ")", double.NaN, "one ticket at a time"));
			}

			rememberSwing(swingBar, swingLow);
		}

		private void rememberSwing(int swingBar, double swingLow)
		{
			trace(ETraceLevel.Debug, $"remember swing bar({swingBar}) low({swingLow}) was bar({m_prevSwingBar}) low({m_prevSwingLow})");
			m_prevSwingBar = swingBar;
			m_prevSwingLow = swingLow;
			m_hasPrevSwing = true;
			m_lastSwingBar = swingBar;
		}

		private bool isDeltaDivergence(int swingAgo, int prevAgo, double swingLow, double tick)
		{
			double stallLimit = m_prevSwingLow + EqualLowTicks * tick;
			// Lower low, or a stall within EqualLowTicks of the prior swing. A higher low is not a reversal.
			if (swingLow > stallLimit)
			{
				trace(ETraceLevel.Debug, $"div reject higher low swing({swingLow}) prev({m_prevSwingLow}) stallLimit({stallLimit}) equalTicks({EqualLowTicks})");
				logSkip("higher low not stall", skip("low(" + px(swingLow) + ") prevLow(" + px(m_prevSwingLow) + ") stallLimit(" + px(stallLimit) + ")", double.NaN, "EqualLowTicks=" + px(EqualLowTicks)));
				return false;
			}

			//RB-41: still remember the new swing (caller always does); do not diverge across a Globex reset
			if (!LelxRules.sameGlobexSession(GlobexDate(Bars.Time[swingAgo]), GlobexDate(Bars.Time[prevAgo])))
			{
				trace(ETraceLevel.Debug, $"div reject previous swing in an earlier Globex session swingAgo({swingAgo}) prevAgo({prevAgo})");
				logSkip("cvd across reset", skip("swingDay(" + GlobexDate(Bars.Time[swingAgo]).ToString("yyyy-MM-dd") + ") prevDay(" + GlobexDate(Bars.Time[prevAgo]).ToString("yyyy-MM-dd") + ")", double.NaN, "same Globex session (RB-41)"));
				return false;
			}

			double deltaAtSwing;
			double deltaAtPrev;
			double deltaNow;
			try
			{
				IInstrument delta = BarsOfData(2);
				deltaAtSwing = delta.Close[swingAgo];
				deltaAtPrev = delta.Close[prevAgo];
				deltaNow = delta.Close[0];
			}
			catch (Exception ex)
			{
				trace(ETraceLevel.Debug, $"div reject Data2 read failed swingAgo({swingAgo}) prevAgo({prevAgo}) error({ex.Message})");
				logSkip("delta unavailable", skip("Data2 read failed swingAgo(" + px(swingAgo) + ") prevAgo(" + px(prevAgo) + ")", double.NaN, "Data2 cumulative delta"));
				return false;
			}

			if (double.IsNaN(deltaAtSwing) || double.IsNaN(deltaAtPrev) || double.IsNaN(deltaNow))
			{
				trace(ETraceLevel.Debug, $"div reject delta NaN swing({deltaAtSwing}) prev({deltaAtPrev}) now({deltaNow})");
				logSkip("delta unavailable", skip("swing(" + px(deltaAtSwing) + ") prev(" + px(deltaAtPrev) + ") now(" + px(deltaNow) + ")", double.NaN, "Data2 cumulative delta"));
				return false;
			}
			if (deltaAtSwing < deltaAtPrev + MinDeltaRise)
			{
				trace(ETraceLevel.Debug, $"div reject delta not higher swing({deltaAtSwing}) prev({deltaAtPrev}) minRise({MinDeltaRise})");
				logSkip("no divergence", skip("cS(" + px(deltaAtSwing) + ") cP(" + px(deltaAtPrev) + ") need(" + px(deltaAtPrev + MinDeltaRise) + ")", double.NaN, "MinDeltaRise=" + px(MinDeltaRise)));
				return false;
			}
			// Higher delta low that is already rolling over is not an entry.
			if (!(deltaNow > deltaAtSwing))
			{
				trace(ETraceLevel.Debug, $"div reject delta not rising now({deltaNow}) swing({deltaAtSwing})");
				logSkip("cvd not rising", skip("c0(" + px(deltaNow) + ") cS(" + px(deltaAtSwing) + ")", double.NaN, "c0>cS"));
				return false;
			}

			double close = Bars.Close[0];
			if (close < swingLow)
			{
				trace(ETraceLevel.Debug, $"div reject close({close}) below swing({swingLow})");
				logSkip("close below swing", skip("close(" + px(close) + ") low(" + px(swingLow) + ")", double.NaN, "close >= swing low"));
				return false;
			}
			double distance = close - swingLow;
			if (distance > MaxEntryDistanceTicks * tick)
			{
				trace(ETraceLevel.Debug, $"div reject chase close({close}) swing({swingLow}) distance({distance}) max({MaxEntryDistanceTicks * tick})");
				logSkip("chase", skip("close(" + px(close) + ") low(" + px(swingLow) + ")", double.NaN, "MaxEntryDistanceTicks=" + px(MaxEntryDistanceTicks)));
				return false;
			}
			if (RequireBullishClose && !(close > Bars.Open[0]))
			{
				trace(ETraceLevel.Debug, $"div reject close({close}) not above open({Bars.Open[0]})");
				logSkip("close not bullish", skip("close(" + px(close) + ") open(" + px(Bars.Open[0]) + ")", double.NaN, "RequireBullishClose=true"));
				return false;
			}
			trace(ETraceLevel.Debug, $"div pass swingAgo({swingAgo}) prevAgo({prevAgo}) swing({swingLow}) prevSwing({m_prevSwingLow}) deltaSwing({deltaAtSwing}) deltaPrev({deltaAtPrev}) deltaNow({deltaNow}) close({close}) open({Bars.Open[0]})");
			return true;
		}

		private bool inFlatWindow()
		{
			//RB-40: RTH flat-by is measured from the 16:00 ET value close (RthValueEnd), not 16:15 (RthEnd).
			//When AllowOutsideRth is true, do not flatten — positions may be held overnight.
			DateTime et = EasternNow();
			int until = LelxRules.minutesUntilRthValueEndEt(et.TimeOfDay, m_rthStart, RthValueEndEt(GlobexDate(Bars.Time[0])));
			bool inValue = until >= 0;
			bool flat = LelxRules.shouldFlatBeforeClose(FlatMinutesBeforeClose, AllowOutsideRth, inValue, until);
			if (flat)
				trace(ETraceLevel.Debug, $"flat window allowOutsideRth({AllowOutsideRth}) inRthValue({inValue}) untilValueEnd({until}) flatMin({FlatMinutesBeforeClose})");
			return flat;
		}

		// Open Globex only. Default is RTH. AllowOutsideRth adds Europe or New York.
		// Asia stays off unless AllowAsia. Halt and weekend are not Open.
		private bool sessionAllowsEntry()
		{
			GlobexState state = GetGlobexState();
			MarketSession sessions = GetSessions();
			if (state != GlobexState.Open)
			{
				trace(ETraceLevel.Debug, $"session reject globex({state})");
				logSkip("not RTH", skip("globex(" + state + ")", double.NaN, "Globex Open only"));
				return false;
			}
			if (inFlatWindow())
			{
				trace(ETraceLevel.Debug, "session reject flat window (RB-40)");
				logSkip("entry window (flat-by)", skip("flat window", double.NaN, "FlatMinutesBeforeClose=" + px(FlatMinutesBeforeClose)));
				return false;
			}
			if (InSession(MarketSession.Rth))
			{
				trace(ETraceLevel.Debug, $"session pass rth sessions({sessions})");
				return true;
			}
			if (AllowOutsideRth && (InSession(MarketSession.Europe) || InSession(MarketSession.NewYork)))
			{
				trace(ETraceLevel.Debug, $"session pass outside rth sessions({sessions})");
				return true;
			}
			if (AllowAsia && InSession(MarketSession.Asia))
			{
				trace(ETraceLevel.Debug, $"session pass asia sessions({sessions})");
				return true;
			}
			trace(ETraceLevel.Debug, $"session reject sessions({sessions}) allowOutsideRth({AllowOutsideRth}) allowAsia({AllowAsia})");
			logSkip("not RTH", skip("sessions(" + sessions + ")", double.NaN, "AllowOutsideRth=" + AllowOutsideRth + " AllowAsia=" + AllowAsia));
			return false;
		}

		private bool blockedByDayLimit()
		{
			if (!OneTradePerGlobexDay)
				return false;
			DateTime today = GlobexDate(Bars.Time[0]);
			bool blocked = m_entryGlobexDate == today;
			trace(ETraceLevel.Debug, $"day limit globexDate({today:yyyy-MM-dd}) lastEntry({m_entryGlobexDate:yyyy-MM-dd}) blocked({blocked})");
			if (blocked) logSkip("session entry limit", skip("globexDate(" + today.ToString("yyyy-MM-dd") + ")", double.NaN, "OneTradePerGlobexDay=true"));
			return blocked;
		}

		private void enterLong(int swingBar, double swingLow, double tick)
		{
			double close = Bars.Close[0];
			double structural = swingLow - StopBufferTicks * tick;
			trace(ETraceLevel.Debug, $"stop swing({swingLow}) bufferTicks({StopBufferTicks}) tick({tick}) structural({structural}) close({close})");
			// D4 (pr191-sizing-followup rev 2.3, as #208): a protective stop on the wrong side of the entry is a normal market state, not an
			// Error: skip with a rate-limited Info line before the cost floor and the sizer (which would call it Invalid).
			if (!_POCPullbackLELX.stopBeyondEntry(true, close, structural))
			{
				logSkip("stop wrong side", skip("entry stop side", double.NaN, "StopBufferTicks=" + px(StopBufferTicks)));
				return;
			}

			double pointValue = Bars.Info.BigPointValue;
			if (double.IsNaN(pointValue) || double.IsInfinity(pointValue) || pointValue <= 0)
			{
				trace(ETraceLevel.Error, "BigPointValue is missing or not positive. No trade.");
				logSkip("point value missing", skip("pointValue(" + px(pointValue) + ")", double.NaN, "BigPointValue>0"));
				return;
			}

			// D4 (D-10 §2.6, decision D13): stop distance = max(structural, M-INSTR cost floor). The widened stop is the stop that is sent,
			// and the sizer's risk cap qR is measured on it, so the trade is resized to stay within RiskPct (no separate 1% skip).
			if (!ensureFloor()) return;
			double stopPrice = _POCPullbackLELX.widenStop(true, close, structural, m_floorTicks, tick);
			double dollarRiskPerContract = Math.Round(_POCPullbackLELX.riskPerContract(close, stopPrice, pointValue), 2);
			trace(ETraceLevel.Debug, $"stop structural({structural}) floorTicks({m_floorTicks}) widened({stopPrice}) risk$/ct({dollarRiskPerContract})");

			// The #159 ThreeCap proposal q = min(qA, qR, qV) at the close with the structural stop and the widened stop. A q of 0 is
			// skipped; the sizer writes the rate-limited "size 0 (<cap>)" line.
			int qty = proposeSize(+1, close, structural, stopPrice);
			trace(ETraceLevel.Debug, $"size dollarRiskPerContract({dollarRiskPerContract}) qty({qty}) pointValue({pointValue}) (#159 ThreeCap)");
			if (qty < 1)
				return;

			// Hurdle on the risk actually taken after every cap, not on a percent-of-equity budget (a capped qty would
			// otherwise need ProfitFactor x the whole budget). Model change: awaiting Analyst review.
			double riskDollars = LelxRules.RiskDollars(dollarRiskPerContract, qty);
			double minProfit = LelxRules.MinProfit(ProfitFactor, dollarRiskPerContract, qty);
			double minTarget = close + minProfit / (pointValue * qty);
			trace(ETraceLevel.Debug, $"target hurdle profitFactor({ProfitFactor}) dollarRiskPerContract({dollarRiskPerContract}) qty({qty}) risk$({riskDollars}) minProfit({minProfit}) minTarget({minTarget})");
			ExitCandidate target;
			int examined;
			if (!trySelectTarget(close, pointValue, qty, minProfit, out target, out examined))
			{
				logSkip("no target clears hurdle", skip("qty(" + px(qty) + ") risk$(" + px(riskDollars) + ") minProfit(" + px(minProfit) + ") minTarget(" + px(minTarget) + ") candidates(" + px(examined) + ")", dollarRiskPerContract, "ProfitFactor=" + px(ProfitFactor)));
				return;
			}

			m_stopPrice = stopPrice;
			m_targetPrice = target.orderPrice;
			m_qty = qty;
			m_armed = true;
			m_armBar = Bars.FullSymbolData.Current;
			m_entryGlobexDate = GlobexDate(Bars.Time[0]);

			trace(ETraceLevel.Debug, $"send LE Div qty({qty}) LX Stop({stopPrice}) LX Target({target.orderPrice}) kind({target.kind}) touch({target.touchPrice}) armBar({m_armBar})");
			// K7: journal plan at the entry send (entry order name LEDDR), as exitPlan does for the sibling D-10 strategies: planned entry = signal close,
			// initial stop = the widened stop that is sent (so riskTicks is measured on it), target = the chosen target
			if (journalOn()) journalArm("LEDDR", close, stopPrice, target.orderPrice);
			m_le.Send(qty);
			m_lxStop.Send(stopPrice, qty);
			m_lxTgt.Send(target.orderPrice, qty);
			m_lastProtectTraceBar = m_armBar;

			double profit = profitDollars(target.orderPrice, close, pointValue, qty);
			trace(ETraceLevel.Info, $"entry time({Bars.Time[0]:MM/dd/yyyy HH:mm}) swingBar({swingBar}) swingLow({swingLow}) stop({stopPrice}) qty({qty}) pointValue({pointValue}) dollarRiskPerContract({dollarRiskPerContract}) risk$({riskDollars}) minProfit({minProfit}) target({target.kind}) price({target.orderPrice}) profitDollars({profit})");
		}

		// Nearest structural level that pays the factor. The factor is a floor, not a
		// target to maximize. No eligible level means no trade — do not invent a limit
		// at the raw dollar price.
		private bool trySelectTarget(double close, double pointValue, int qty, double minProfit, out ExitCandidate best, out int examined)
		{
			best = null;
			examined = 0;

			List<ConfluenceTarget> zones = GetConfluenceTargets(close, EVpDirection.Bullish, TargetScanCount);
			trace(ETraceLevel.Debug, $"confluence targets({(zones == null ? 0 : zones.Count)}) scan({TargetScanCount}) close({close}) atTouch({TargetAtTouch})");
			if (zones != null)
			{
				for (int i = 0; i < zones.Count; i++)
				{
					ConfluenceTarget t = zones[i];
					if (t == null || t.zone == null)
					{
						trace(ETraceLevel.Debug, $"confluence skip null target index({i})");
						continue;
					}
					// Engine already drops Rejection and Mixed. Keep Magnet and Acceptance only.
					if (t.zone.role != EConfluenceRole.Magnet && t.zone.role != EConfluenceRole.Acceptance)
					{
						trace(ETraceLevel.Debug, $"confluence skip role({t.zone.role}) use({t.zone.suggestedUse.ToString().ToLowerInvariant()}) low({t.zone.low}) high({t.zone.high})");
						continue;
					}

					double touch = t.touch > 0 ? t.touch : t.zone.low;
					double anchor = t.zone.center > 0 ? t.zone.center : t.price;
					double order = TargetAtTouch ? touch : anchor;
					int rank = t.zone.role == EConfluenceRole.Magnet ? 3 : 2;
					string kind = t.zone.role == EConfluenceRole.Magnet ? "Magnet" : "Acceptance";
					consider(ref best, ref examined, touch, order, t.zone.independentSources, rank, t.zone.acceptanceScore, kind, close, pointValue, qty, minProfit);
				}
			}

			List<int> streams = new List<int>();
			addStream(streams, 1);
			addStream(streams, ConfluenceDataStream1);
			addStream(streams, ConfluenceDataStream2);
			addStream(streams, ConfluenceDataStream3);
			trace(ETraceLevel.Debug, $"target streams({string.Join(",", streams)})");

			for (int s = 0; s < streams.Count; s++)
			{
				int stream = streams[s];
				int asOf = streamBar(stream);
				if (asOf < 1)
				{
					trace(ETraceLevel.Debug, $"stream({stream}) has no bar index");
					continue;
				}

				List<VpExtra> naked = NakedPocs(stream, asOf);
				trace(ETraceLevel.Debug, $"naked pocs stream({stream}) asOf({asOf}) count({(naked == null ? 0 : naked.Count)})");
				if (naked != null)
				{
					for (int i = 0; i < naked.Count; i++)
					{
						VpExtra extra = naked[i];
						if (extra == null || !(extra.poc > 0))
							continue;
						consider(ref best, ref examined, extra.poc, extra.poc, 1, 4, 1.0, "NakedPoc", close, pointValue, qty, minProfit);
					}
				}

				collectCompletedProfiles(stream, asOf, close, pointValue, qty, minProfit, ref best, ref examined);
			}

			if (best == null)
				trace(ETraceLevel.Debug, $"target none examined({examined}) minProfit({minProfit})");
			else
				trace(ETraceLevel.Debug, $"target best kind({best.kind}) touch({best.touchPrice}) order({best.orderPrice}) sources({best.sources}) rank({best.kindRank}) quality({best.quality}) examined({examined})");
			return best != null;
		}

		private void collectCompletedProfiles(int stream, int asOf, double close, double pointValue, int qty, double minProfit, ref ExitCandidate best, ref int examined)
		{
			// DER-06: read the last ProfileLookback completed profiles straight from the base's extras (no per-step query with
			// side effects). Only when fewer exist (start of a backtest, profiles older than the first calculated bar) fall back
			// to the original backward walk, so the candidate set is unchanged.
			if (!IsProfileStreamConnected(stream))
			{
				if (m_unconnectedWarned == null) m_unconnectedWarned = new HashSet<int>();
				if (m_unconnectedWarned.Add(stream))
					trace(ETraceLevel.Warning, $"profile targets: Data{stream} has no connected MultiCharts volume profile; POC/HVN targets from it are disabled");
				return;
			}
			List<VpExtra> recent = RecentCompletedProfiles(stream, ProfileLookback, asOf);
			if (recent.Count < ProfileLookback)
			{
				walkCompletedProfiles(stream, asOf, close, pointValue, qty, minProfit, ref best, ref examined);
				return;
			}
			for (int p = 0; p < recent.Count; p++)
				considerCompletedProfile(recent[p], stream, p + 1, close, pointValue, qty, minProfit, ref best, ref examined);
		}

		private void considerCompletedProfile(VpExtra extra, int stream, int ordinal, double close, double pointValue, int qty, double minProfit, ref ExitCandidate best, ref int examined)
		{
			int start = extra.startBar;
			trace(ETraceLevel.Debug, $"profile complete stream({stream}) start({start}) end({extra.endBar}) poc({extra.poc}) hvns({(extra.hvns == null ? 0 : extra.hvns.Count)}) lookback({ordinal}/{ProfileLookback})");
			if (extra.poc > 0)
				consider(ref best, ref examined, extra.poc, extra.poc, 1, 1, 1.0, "POC", close, pointValue, qty, minProfit);

			List<Node> hvns = extra.hvns;
			if (hvns == null) return;
			for (int i = 0; i < hvns.Count; i++)
			{
				Node node = hvns[i];
				if (!(node.peak > 0) || node.strength < HvnStrengthFloor)
				{
					trace(ETraceLevel.Debug, $"hvn skip stream({stream}) start({start}) peak({node.peak}) strength({node.strength}) floor({HvnStrengthFloor})");
					continue;
				}
				consider(ref best, ref examined, node.peak, node.peak, 1, 0, node.strength, "HVN", close, pointValue, qty, minProfit);
			}
		}

		// Original backward walk (fallback for collectCompletedProfiles). No floor: it still reaches closed profiles older
		// than anything stored and builds them on demand (VPB-28), as on main. Bounded only by LelxRules.WalkMissCap
		// (unbounded, it walked every chart bar to 1 with a Debug line each: 1.38M lines, then a silent MC exit).
		private void walkCompletedProfiles(int stream, int asOf, double close, double pointValue, int qty, double minProfit, ref ExitCandidate best, ref int examined)
		{
			ExitCandidate localBest = best;
			int localExamined = examined;
			int misses, stoppedAt;
			int[] starts = ProfileStartBars(stream);   // one lookup per listed profile; empty -> bar-by-bar (capped)
			int completed = LelxRules.WalkProfiles<VpExtra>(asOf, starts, ProfileLookback,
				bar => ExtraVolumeProfileForBar(stream, bar),   // no catch-all: would also hide MaxBarsBack auto-detect exceptions
				e => e.startBar,
				e => e.pocComplete,
				(e, ordinal) => considerCompletedProfile(e, stream, ordinal, close, pointValue, qty, minProfit, ref localBest, ref localExamined),
				e => { if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, $"profile developing stream({stream}) start({e.startBar}) end({e.endBar}) poc({e.poc})"); },
				out misses, out stoppedAt);
			best = localBest;
			examined = localExamined;
			if (traceOn(ETraceLevel.Debug))
				trace(ETraceLevel.Debug, $"profile walk stream({stream}) from({asOf}) starts({starts.Length}) stoppedAt({stoppedAt}) misses({misses}) missCap({LelxRules.WalkMissCap}) completed({completed}/{ProfileLookback})");
		}

		private void consider(ref ExitCandidate best, ref int examined, double touch, double order, int sources, int kindRank, double quality, string kind, double close, double pointValue, int qty, double minProfit)
		{
			if (!(touch > 0) || !(order > 0) || double.IsNaN(touch) || double.IsNaN(order))
			{
				trace(ETraceLevel.Debug, $"target reject kind({kind}) invalid touch({touch}) order({order})");
				return;
			}
			examined++;
			double profit = profitDollars(touch, close, pointValue, qty);
			// Touch must clear the dollar hurdle even when the order sits at the anchor.
			if (profit + 0.01 < minProfit)
			{
				trace(ETraceLevel.Debug, $"target reject kind({kind}) touch({touch}) order({order}) profit({profit}) minProfit({minProfit})");
				return;
			}
			if (!(order > close))
			{
				trace(ETraceLevel.Debug, $"target reject kind({kind}) order({order}) is not above close({close})");
				return;
			}

			ExitCandidate candidate = new ExitCandidate();
			candidate.orderPrice = order;
			candidate.touchPrice = touch;
			candidate.sources = sources;
			candidate.kindRank = kindRank;
			candidate.quality = quality;
			candidate.kind = kind;
			bool wins = best == null || prefer(candidate, best);
			string versus = best == null ? "none" : $"{best.kind} {best.touchPrice}";
			trace(ETraceLevel.Debug, $"target result({(wins ? "take" : "lose")}) kind({kind}) touch({touch}) order({order}) sources({sources}) rank({kindRank}) quality({quality}) profit({profit}) vs({versus})");
			if (wins)
				best = candidate;
		}

		// Nearest touch first. Tie-break: more independent sources, then NakedPoc,
		// Magnet, Acceptance, POC, HVN, then strength / acceptanceScore.
		private static bool prefer(ExitCandidate candidate, ExitCandidate incumbent)
		{
			int price = candidate.touchPrice.CompareTo(incumbent.touchPrice);
			if (price != 0)
				return price < 0;
			if (candidate.sources != incumbent.sources)
				return candidate.sources > incumbent.sources;
			if (candidate.kindRank != incumbent.kindRank)
				return candidate.kindRank > incumbent.kindRank;
			return candidate.quality > incumbent.quality;
		}

		private static double profitDollars(double price, double close, double pointValue, int qty)
		{
			return (price - close) * pointValue * qty;
		}

		private static void addStream(List<int> streams, int stream)
		{
			if (stream <= 0)
				return;
			for (int i = 0; i < streams.Count; i++)
				if (streams[i] == stream)
					return;
			streams.Add(stream);
		}

		private int streamBar(int stream)
		{
			try
			{
				if (stream < 1 || stream > MaxDataStream)
					return -1;
				IInstrument bars = stream == 1 ? Bars : BarsOfData(stream);
				if (bars == null)
					return -1;
				int n = bars.FullSymbolData.Current;
				return n >= 1 ? n : -1;
			}
			catch
			{
				return -1;
			}
		}

	}
}
