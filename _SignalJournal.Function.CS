using System;

namespace PowerLanguage.Function
{
	/// <summary>
	/// Spec CS-0 (analyst-base-class-spec.md): compile probe for a plain (non-study) helper class in its own
	/// *.Function.CS file. It does not derive from FunctionSimple/FunctionSeries and has no MultiCharts lifecycle.
	/// If the PowerLanguage .NET Editor compiles this file (and _CustomSignal's nameof reference to it), the helper
	/// types of CS-1, CS-2, VPB-1, VPB-9 and VPF-7 can live in their own files; if not, they stay nested classes.
	/// Nothing calls this class at run time. CS-1 (per-trade journal) is expected to replace it with the real
	/// journal component.
	/// </summary>
	internal sealed class _SignalJournal
	{
		//constants
		public const string PROBE_ID = "CS-0";

		//interface methods
		public static string Describe()
		{
			return "_SignalJournal helper-file probe (" + PROBE_ID + ")";
		}
	}

	/// <summary>
	/// CS-7 log rate limit (MC-free; tests/TickTests): a repeating per-bar fact is written once per (trading day, rule). The rule is
	/// the text before the first '(' ("at/after FlatBy(15:55:00)" -> "at/after FlatBy"), so changing numbers in the reason do not
	/// re-open it. A new day clears the set. Returns true when the caller should write the line.
	/// </summary>
	internal sealed class DailyOnceLog
	{
		private DateTime m_day = DateTime.MinValue;
		private readonly System.Collections.Generic.HashSet<string> m_seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
		/// <summary>Lines held back since the last reset (diagnostics).</summary>
		public long Suppressed { get; private set; }

		public static string RuleOf(string reason)
		{
			if (reason == null) return "";
			int i = reason.IndexOf('(');
			return (i > 0 ? reason.Substring(0, i) : reason).Trim();
		}

		public bool ShouldLog(DateTime tradingDay, string reason)
		{
			if (tradingDay != m_day) { m_day = tradingDay; m_seen.Clear(); }
			if (m_seen.Add(RuleOf(reason))) return true;
			Suppressed++;
			return false;
		}

		public void Reset() { m_day = DateTime.MinValue; m_seen.Clear(); Suppressed = 0; }
	}

	/// <summary>
	/// Skip log (MC-free; tests/TickTests): the per-day and per-run tally behind _CustomSignal.logSkip. A strategy that decides not to take an
	/// entry for a condition that is not met names the condition (the reason) and the values involved (the detail). Nothing is written per bar:
	/// Add returns true only for the first occurrence of a reason on a trading day (the caller writes the line with its detail); every
	/// occurrence is counted. When the day changes, Add hands back the finished day's summary line ("skip summary yyyy-MM-dd: reason=n, ..."),
	/// FlushDay returns the current day's, and RunLine the run total ("skip summary (run): reason=n, ..., total=N"). The reason is the key, so
	/// callers keep it free of changing numbers and put those in the detail. Dirty is true when something was counted since the last Flush.
	/// </summary>
	internal sealed class SkipTally
	{
		private DateTime m_day = DateTime.MinValue;
		private readonly System.Collections.Generic.SortedDictionary<string, int> m_dayCounts = new System.Collections.Generic.SortedDictionary<string, int>(StringComparer.Ordinal);
		private readonly System.Collections.Generic.SortedDictionary<string, int> m_runCounts = new System.Collections.Generic.SortedDictionary<string, int>(StringComparer.Ordinal);
		private long m_total;
		// reasons whose line was already offered on m_day: kept across Flush() (RUN-END clears the day counts, but a skip that follows it on the same trading day is not a first occurrence)
		private readonly System.Collections.Generic.HashSet<string> m_dayLogged = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);

		/// <summary>Skips counted this run (every occurrence).</summary>
		public long Total { get { return m_total; } }
		/// <summary>True when a skip was counted since the last Flush (so a second flush of an unchanged run writes nothing).</summary>
		public bool Dirty { get; private set; }

		public void Reset() { m_day = DateTime.MinValue; m_dayLogged.Clear(); m_dayCounts.Clear(); m_runCounts.Clear(); m_total = 0; Dirty = false; }

		/// <summary>Call on each bar: when the trading day has moved on, returns the finished day's summary (null if nothing was counted) so it can be written without waiting for the next skip or RUN-END.</summary>
		public string OnDay(DateTime day)
		{
			if (day == m_day) return null;
			string line = FlushDay();
			m_day = day; m_dayLogged.Clear();
			return line;
		}

		/// <summary>Counts one skip. firstOfDay: true when this is the first occurrence of reason on day. dayLine: the previous day's summary when day moved on (else null).</summary>
		public bool Add(DateTime day, string reason, out string dayLine)
		{
			dayLine = null;
			if (day != m_day) { dayLine = FlushDay(); m_day = day; m_dayLogged.Clear(); }
			if (reason == null) reason = "";
			int n; m_dayCounts.TryGetValue(reason, out n);
			m_dayCounts[reason] = n + 1;
			m_runCounts.TryGetValue(reason, out n);
			m_runCounts[reason] = n + 1;
			m_total++;
			Dirty = true;
			return m_dayLogged.Add(reason);
		}

		/// <summary>The current day's summary line (null when nothing was counted); clears the day.</summary>
		public string FlushDay()
		{
			string line = m_dayCounts.Count == 0 ? null : "skip summary " + m_day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + ": " + Join(m_dayCounts);
			m_dayCounts.Clear();
			return line;
		}

		/// <summary>The run total line (null when nothing was counted).</summary>
		public string RunLine()
		{
			return m_runCounts.Count == 0 ? null : "skip summary (run): " + Join(m_runCounts) + ", total=" + m_total.ToString(System.Globalization.CultureInfo.InvariantCulture);
		}

		/// <summary>End of run / StopCalc: the lines to write (current day, then the run total) and clears Dirty. Empty when nothing was counted since the last flush.</summary>
		public System.Collections.Generic.List<string> Flush()
		{
			var lines = new System.Collections.Generic.List<string>();
			if (!Dirty) return lines;
			string d = FlushDay(); if (d != null) lines.Add(d);
			string r = RunLine(); if (r != null) lines.Add(r);
			Dirty = false;
			return lines;
		}

		private static string Join(System.Collections.Generic.SortedDictionary<string, int> d)
		{
			var sb = new System.Text.StringBuilder();
			foreach (var kv in d) { if (sb.Length > 0) sb.Append(", "); sb.Append(kv.Key).Append('=').Append(kv.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
			return sb.ToString();
		}
	}
}
