// GDI+ stand-ins for the Linux net8.0 test run (specs/indicators/00-custom-draw-foundation.md §10.1: no System.Drawing.Graphics off Windows).
// Member names and signatures are the System.Drawing / System.Drawing.Drawing2D ones the indicators call; the real API is type-checked by the
// staged SandboxCompile build against System.Drawing.Common. Graphics records the calls so tests can drive Draw and count what it painted.
using System;
using System.Collections.Generic;

namespace System.Drawing.Drawing2D
{
	public enum DashStyle { Solid = 0, Dash = 1, Dot = 2, DashDot = 3, DashDotDot = 4, Custom = 5 }
	public enum SmoothingMode { Invalid = -1, Default = 0, HighSpeed = 1, HighQuality = 2, None = 3, AntiAlias = 4 }
	public sealed class GraphicsState { }
}

namespace System.Drawing
{
	public enum FontStyle { Regular = 0, Bold = 1, Italic = 2, Underline = 4, Strikeout = 8 }
	public abstract class Brush : IDisposable { public bool Disposed; public void Dispose() { Disposed = true; } }
	public sealed class SolidBrush : Brush { public Color Color; public SolidBrush(Color c) { Color = c; } }
	public sealed class Pen : IDisposable
	{
		public Color Color; public float Width; public System.Drawing.Drawing2D.DashStyle DashStyle; public bool Disposed;
		public Pen(Color c, float width) { Color = c; Width = width; }
		public void Dispose() { Disposed = true; }
	}
	public sealed class Font : IDisposable
	{
		public float Size; public int Height { get { return (int)Math.Ceiling(Size * 1.5f); } } public bool Disposed;
		public Font(string family, float emSize) { Size = emSize; }
		public Font(string family, float emSize, FontStyle style) { Size = emSize; }
		public void Dispose() { Disposed = true; }
	}
	public sealed class Graphics
	{
		public readonly List<string> Calls = new List<string>();
		public int Saves, Restores, Clips;
		public System.Drawing.Drawing2D.SmoothingMode SmoothingMode;
		public Func<string, Exception> ThrowOn;   // test hook: throw from a named call
		void Rec(string c) { Calls.Add(c); if (ThrowOn != null) { Exception e = ThrowOn(c); if (e != null) throw e; } }
		public System.Drawing.Drawing2D.GraphicsState Save() { Saves++; return new System.Drawing.Drawing2D.GraphicsState(); }
		public void Restore(System.Drawing.Drawing2D.GraphicsState s) { Restores++; }
		public void SetClip(RectangleF r) { Clips++; }
		public void FillRectangle(Brush b, float x, float y, float w, float h) { Rec("FillRectangle"); }
		public void DrawRectangle(Pen p, float x, float y, float w, float h) { Rec("DrawRectangle"); }
		public void DrawLine(Pen p, float x1, float y1, float x2, float y2) { Rec("DrawLine"); }
		public void FillPolygon(Brush b, PointF[] pts) { Rec("FillPolygon"); }
		public void DrawLines(Pen p, PointF[] pts) { Rec("DrawLines"); }
		public void DrawPolygon(Pen p, PointF[] pts) { Rec("DrawPolygon"); }
		public void DrawString(string s, Font f, Brush b, float x, float y) { Rec("DrawString:" + s); }
		public SizeF MeasureString(string s, Font f) { return new SizeF((s ?? "").Length * f.Size * 0.6f, f.Height); }
	}
}
