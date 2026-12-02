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
	/// Data3+ Optional higher-timeframe price. Point ConfluenceDataStream2 / 3 at those
	///        streams (base properties, default -1 = off). This signal does not build a
	///        confluence engine.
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

		/// <summary>Minimum target profit $: ProfitFactor x actual dollar risk (not the RiskPercent budget).</summary>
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

		/// <summary>RB-40: minutes until the 17:00 ET Globex close from an ET time of day.
		/// Returns -1 during the 17:00–18:00 halt (already at or past the close).</summary>
		public static int minutesUntilGlobexCloseEt(TimeSpan timeOfDay, TimeSpan globexOpen, TimeSpan globexClose)
		{
			if (timeOfDay >= globexClose && timeOfDay < globexOpen)
				return -1;
			if (timeOfDay < globexClose)
				return (int)(globexClose - timeOfDay).TotalMinutes;
			return (int)(TimeSpan.FromDays(1) - timeOfDay + globexClose).TotalMinutes;
		}

		/// <summary>RB-40: flatten when the close is FlatMinutesBeforeClose minutes away (or already past it).
		/// When AllowOutsideRth is false the close is RTH (16:15 ET); otherwise it is the Globex close (17:00 ET).
		/// minutesUntil* is -1 when the clock says we are not in that session. flatMinutes &lt; 0 disables the flatten.</summary>
		public static bool shouldFlatBeforeClose(int flatMinutes, bool allowOutsideRth, bool inRth, int minutesUntilRthClose, bool globexOpen, int minutesUntilGlobexClose)
		{
			if (flatMinutes < 0)
				return false;
			if (!allowOutsideRth)
			{
				if (!inRth)
					return true;
				return minutesUntilRthClose >= 0 && minutesUntilRthClose <= flatMinutes;
			}
			if (!globexOpen)
				return true;
			return minutesUntilGlobexClose >= 0 && minutesUntilGlobexClose <= flatMinutes;
		}
		// </rb-pure>
	}
	// </lelx-rules>

	public class _DeltaDivRevFuturesLELX : _VolumeProfileFuturesBase
	{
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

		[Input] public double RiskPercent { get; set; }          // > 0 and <= 1. 0.01 = 1% of available equity
		[Input] public double ProfitFactor { get; set; }         // > 0. min profit = risk equity * factor
		[Input] public int PivotStrength { get; set; }           // >= 1
		[Input] public int EqualLowTicks { get; set; }           // >= 0. stall tolerance vs prior swing low
		[Input] public double MinDeltaRise { get; set; }         // >= 0. delta-chart units
		[Input] public int MaxEntryDistanceTicks { get; set; }   // >= 1. max close distance above swing low
		[Input] public int StopBufferTicks { get; set; }         // >= 0. stop = swing low - buffer
		[Input] public bool RequireBullishClose { get; set; }
		[Input] public bool AllowOutsideRth { get; set; }
		[Input] public bool AllowAsia { get; set; }
		[Input] public bool OneTradePerGlobexDay { get; set; }
		[Input] public double MaximumEquityPerPosPercent { get; set; } // > 0 and <= 1. Caps contracts at equityAvailable(this) / (price * BigPointValue), same as LELX2
		[Input] public int TargetScanCount { get; set; }         // >= 1. passed to GetConfluenceTargets
		[Input] public int ProfileLookback { get; set; }         // >= 1. completed profiles walked for POC/HVN
		[Input] public double HvnStrengthFloor { get; set; }     // 0..1. Node.strength minimum
		[Input] public bool TargetAtTouch { get; set; }          // order at touch; false = anchor/peak
		[Input] public int FlatMinutesBeforeClose { get; set; }  //RB-40: market-exit this many minutes before the session close; default 5

		private IOrderMarket m_le;
		private IOrderPriced m_lxStop;
		private IOrderPriced m_lxTgt;
		private IOrderMarket m_lxFlat;   //RB-40

		private bool m_data2Missing;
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

			RiskPercent = 0.01;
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
			MaximumEquityPerPosPercent = 1.0;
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
			base.StartCalc();
			validateInputs();
			m_data2Missing = false;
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

		private void validateInputs()
		{
			if (!(RiskPercent > 0.0) || RiskPercent > 1.0)
				throw new ArgumentException("RiskPercent must be greater than 0 and less than or equal to 1.");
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
			if (!(MaximumEquityPerPosPercent > 0.0) || MaximumEquityPerPosPercent > 1.0)
				throw new ArgumentException("MaximumEquityPerPosPercent must be greater than 0 and less than or equal to 1.");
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
				return false;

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
				trace(ETraceLevel.Error, "Data2 cumulative delta is missing. No trades.");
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
				trace(ETraceLevel.Debug, $"entry blocked already in position({StrategyInfo.MarketPosition})");
			else if (diverged && m_armed)
				trace(ETraceLevel.Debug, $"entry blocked ticket already armed armBar({m_armBar})");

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
				return false;
			}

			//RB-41: still remember the new swing (caller always does); do not diverge across a Globex reset
			if (!LelxRules.sameGlobexSession(GlobexDate(Bars.Time[swingAgo]), GlobexDate(Bars.Time[prevAgo])))
			{
				trace(ETraceLevel.Debug, $"div reject previous swing in an earlier Globex session swingAgo({swingAgo}) prevAgo({prevAgo})");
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
				return false;
			}

			if (double.IsNaN(deltaAtSwing) || double.IsNaN(deltaAtPrev) || double.IsNaN(deltaNow))
			{
				trace(ETraceLevel.Debug, $"div reject delta NaN swing({deltaAtSwing}) prev({deltaAtPrev}) now({deltaNow})");
				return false;
			}
			if (deltaAtSwing < deltaAtPrev + MinDeltaRise)
			{
				trace(ETraceLevel.Debug, $"div reject delta not higher swing({deltaAtSwing}) prev({deltaAtPrev}) minRise({MinDeltaRise})");
				return false;
			}
			// Higher delta low that is already rolling over is not an entry.
			if (!(deltaNow > deltaAtSwing))
			{
				trace(ETraceLevel.Debug, $"div reject delta not rising now({deltaNow}) swing({deltaAtSwing})");
				return false;
			}

			double close = Bars.Close[0];
			if (close < swingLow)
			{
				trace(ETraceLevel.Debug, $"div reject close({close}) below swing({swingLow})");
				return false;
			}
			double distance = close - swingLow;
			if (distance > MaxEntryDistanceTicks * tick)
			{
				trace(ETraceLevel.Debug, $"div reject chase close({close}) swing({swingLow}) distance({distance}) max({MaxEntryDistanceTicks * tick})");
				return false;
			}
			if (RequireBullishClose && !(close > Bars.Open[0]))
			{
				trace(ETraceLevel.Debug, $"div reject close({close}) not above open({Bars.Open[0]})");
				return false;
			}
			trace(ETraceLevel.Debug, $"div pass swingAgo({swingAgo}) prevAgo({prevAgo}) swing({swingLow}) prevSwing({m_prevSwingLow}) deltaSwing({deltaAtSwing}) deltaPrev({deltaAtPrev}) deltaNow({deltaNow}) close({close}) open({Bars.Open[0]})");
			return true;
		}

		private bool inFlatWindow()
		{
			int untilRth = MinutesUntilClose(MarketSession.Rth);
			int untilGx = LelxRules.minutesUntilGlobexCloseEt(EasternNow().TimeOfDay, DefaultGlobexOpen, DefaultGlobexClose);
			bool flat = LelxRules.shouldFlatBeforeClose(FlatMinutesBeforeClose, AllowOutsideRth, IsRth(), untilRth, GetGlobexState() == GlobexState.Open, untilGx);
			if (flat)
				trace(ETraceLevel.Debug, $"flat window allowOutsideRth({AllowOutsideRth}) inRth({IsRth()}) untilRth({untilRth}) gx({GetGlobexState()}) untilGx({untilGx}) flatMin({FlatMinutesBeforeClose})");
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
				return false;
			}
			if (inFlatWindow())
			{
				trace(ETraceLevel.Debug, "session reject flat window (RB-40)");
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
			return false;
		}

		private bool blockedByDayLimit()
		{
			if (!OneTradePerGlobexDay)
				return false;
			DateTime today = GlobexDate(Bars.Time[0]);
			bool blocked = m_entryGlobexDate == today;
			trace(ETraceLevel.Debug, $"day limit globexDate({today:yyyy-MM-dd}) lastEntry({m_entryGlobexDate:yyyy-MM-dd}) blocked({blocked})");
			return blocked;
		}

		private void enterLong(int swingBar, double swingLow, double tick)
		{
			double close = Bars.Close[0];
			double stopPrice = swingLow - StopBufferTicks * tick;
			double riskEquity = equityAvailable(RiskPercent);   // risk budget $ (RiskPercent of equity)
			trace(ETraceLevel.Debug, $"stop swing({swingLow}) bufferTicks({StopBufferTicks}) tick({tick}) stop({stopPrice}) close({close})");
			if (close <= stopPrice)
			{
				trace(ETraceLevel.Info, $"skip size time({Bars.Time[0]:MM/dd/yyyy HH:mm}) reason(close not above stop) swing({swingLow}) close({close}) stop({stopPrice}) risk$(0) budget$({riskEquity})");
				return;
			}

			double pointValue = Bars.Info.BigPointValue;
			if (double.IsNaN(pointValue) || double.IsInfinity(pointValue) || pointValue <= 0)
			{
				trace(ETraceLevel.Error, "BigPointValue is missing or not positive. No trade.");
				trace(ETraceLevel.Info, $"skip size time({Bars.Time[0]:MM/dd/yyyy HH:mm}) reason(BigPointValue missing) pointValue({pointValue}) risk$(0) budget$({riskEquity})");
				return;
			}

			// Dollar risk per contract (price distance x BigPointValue). stopLossBasedPositionSize now applies
			// BigPointValue too and gives the same qty; sizeForRisk (CS-4) is the consolidated API.
			// qty = floor( equityAvailable(RiskPercent) / dollarRiskPerContract ), round lots off.
			double dollarRiskPerContract = Math.Round(Math.Abs(close - stopPrice) * pointValue, 2);
			int qty = riskBasedPositionSize(dollarRiskPerContract, RiskPercent, false);
			// Cap by MaximumEquityPerPosPercent of equityAvailable at the full contract notional (as LELX2, deae040).
			double contractNotional = close * pointValue;
			int riskQty = qty;
			qty = capByNotional(qty, contractNotional, MaximumEquityPerPosPercent);
			trace(ETraceLevel.Debug, $"size dollarRiskPerContract({dollarRiskPerContract}) riskPercent({RiskPercent}) riskQty({riskQty}) notional({contractNotional:F2}) maxEquityPct({MaximumEquityPerPosPercent}) qty({qty}) pointValue({pointValue})");
			if (qty < 1)
			{
				trace(ETraceLevel.Info, $"skip size time({Bars.Time[0]:MM/dd/yyyy HH:mm}) reason(qty below 1 riskQty({riskQty}) cause({(riskQty < 1 ? "riskBudget" : "notionalCap")})) swing({swingLow}) stop({stopPrice}) pointValue({pointValue}) dollarRiskPerContract({dollarRiskPerContract}) notional({contractNotional:F2}) qty({qty}) riskPerContract$({dollarRiskPerContract}) risk$({LelxRules.RiskDollars(dollarRiskPerContract, qty)}) budget$({riskEquity})");
				return;
			}

			// Hurdle on the risk actually taken after every cap, not on the RiskPercent budget (a capped qty would
			// otherwise need ProfitFactor x the whole budget). Model change: awaiting Analyst review.
			double riskDollars = LelxRules.RiskDollars(dollarRiskPerContract, qty);
			double minProfit = LelxRules.MinProfit(ProfitFactor, dollarRiskPerContract, qty);
			double minTarget = close + minProfit / (pointValue * qty);
			trace(ETraceLevel.Debug, $"target hurdle profitFactor({ProfitFactor}) dollarRiskPerContract({dollarRiskPerContract}) qty({qty}) risk$({riskDollars}) budget$({riskEquity}) minProfit({minProfit}) minTarget({minTarget})");
			ExitCandidate target;
			int examined;
			if (!trySelectTarget(close, pointValue, qty, minProfit, out target, out examined))
			{
				trace(ETraceLevel.Info, $"skip target time({Bars.Time[0]:MM/dd/yyyy HH:mm}) reason(no target clears hurdle) qty({qty}) risk$({riskDollars}) budget$({riskEquity}) profitFactor({ProfitFactor}) minProfit({minProfit}) minTarget({minTarget}) candidates({examined})");
				return;
			}

			m_stopPrice = stopPrice;
			m_targetPrice = target.orderPrice;
			m_qty = qty;
			m_armed = true;
			m_armBar = Bars.FullSymbolData.Current;
			m_entryGlobexDate = GlobexDate(Bars.Time[0]);

			trace(ETraceLevel.Debug, $"send LE Div qty({qty}) LX Stop({stopPrice}) LX Target({target.orderPrice}) kind({target.kind}) touch({target.touchPrice}) armBar({m_armBar})");
			m_le.Send(qty);
			m_lxStop.Send(stopPrice, qty);
			m_lxTgt.Send(target.orderPrice, qty);
			m_lastProtectTraceBar = m_armBar;

			double profit = profitDollars(target.orderPrice, close, pointValue, qty);
			trace(ETraceLevel.Info, $"entry time({Bars.Time[0]:MM/dd/yyyy HH:mm}) swingBar({swingBar}) swingLow({swingLow}) stop({stopPrice}) qty({qty}) pointValue({pointValue}) dollarRiskPerContract({dollarRiskPerContract}) risk$({riskDollars}) budget$({riskEquity}) minProfit({minProfit}) target({target.kind}) price({target.orderPrice}) profitDollars({profit})");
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
