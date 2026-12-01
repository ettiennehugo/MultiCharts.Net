using System;
using System.Linq;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	///<summary>
	///Episodic Pivot trade management for instruments that have gapped up on earnings or some other catalyst.
	///See notes on base class as it implements all the functionality for this signal.
	///</summary>
	public class _EpisodicPivotLX : _EpisodicPivotBase
	{
		//constants

		//types

		public const string DEFAULT_ENTRY_ORDER_NAMES = "Le";   //the entry order name of _EpisodicPivotLE / _EpisodicPivotHighVolumeLE

		//properties
		/// <summary>RB-02: name(s) of the entry order(s) this exit manages, matched by "contains" like orderEntryTime. One name, or two
		/// separated by a comma (stop entry, limit entry). Default "Le" = _EpisodicPivotLE / _EpisodicPivotHighVolumeLE.</summary>
		[Input] public string EntryOrderNames { get; set; }

		//attribute

		//interface methods
		public _EpisodicPivotLX(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			base.Create();
			EntryOrderNames = DEFAULT_ENTRY_ORDER_NAMES;
		}

		protected override void StartCalc()
		{
			base.StartCalc();
			string[] names = splitEntryOrderNames(EntryOrderNames);
			m_stpEntryOrderName = names[0];
			m_lmtEntryOrderName = names[1];
			trace(ETraceLevel.Debug, $"StartCalc - entry order names stop({m_stpEntryOrderName}) limit({m_lmtEntryOrderName})");
		}

		//methods

		// <rb-pure> RB-02
		/// <summary>RB-02: "a" -> (a, a); "a,b" -> (a, b); blank -> the default "Le" for both.</summary>
		public static string[] splitEntryOrderNames(string names)
		{
			string[] p = (names ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
			string a = p.Length > 0 ? p[0].Trim() : "";
			string b = p.Length > 1 ? p[1].Trim() : a;
			if (a.Length == 0) a = DEFAULT_ENTRY_ORDER_NAMES;
			if (b.Length == 0) b = a;
			return new[] { a, b };
		}
		// </rb-pure>

	}
}