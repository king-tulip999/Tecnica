using System.Drawing;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using Color = System.Drawing.Color;
using Size = System.Drawing.Size;

namespace Core.Overlay;

internal enum TextAlign { Left, Center, Right }

internal readonly record struct TextFace(string? System, int Stretch = 5);

internal sealed class SharpText : IDisposable
{
    private readonly record struct Run(string Text, float Size, int Weight, Color Color, RectangleF Box, TextAlign Align, bool Crisp, TextFace Face, RectangleF Clip);

    private readonly record struct LayoutKey(string Text, float Size, int Weight, TextAlign Align, float Width, float Height, TextFace Face);

    private static ID2D1Factory? _d2d;
    private static IDWriteFactory? _dwrite;
    private static IDWriteRenderingParams? _rendering, _crisp;
    private static IDWriteFontCollection? _fonts;
    private static bool _failed;
    private static readonly Dictionary<(float, int, TextAlign, TextFace), IDWriteTextFormat> Formats = new();
    private static readonly Dictionary<(string, float, int, TextFace), float> Widths = new();
    private static readonly Dictionary<(string, float, int, TextFace), InkBox> Inks = new();

    public readonly record struct InkBox(float Left, float Right, float Top, float Bottom, float Baseline);

    private readonly List<Run> _runs = new();
    private readonly Dictionary<LayoutKey, (IDWriteTextLayout Layout, int Frame)> _layouts = new();
    private readonly List<LayoutKey> _unused = new();
    private int _frame;
    private ID2D1DCRenderTarget? _target;
    private ID2D1SolidColorBrush? _brush;
    private bool _crispApplied;
    private IntPtr _boundDc, _boundBitmap;
    private Size _boundSize;

    public static bool Available => Factories();

    private static bool Factories()
    {
        if (_dwrite is not null) return true;
        if (_failed) return false;
        try
        {
            _d2d = D2D1.D2D1CreateFactory<ID2D1Factory>(Vortice.Direct2D1.FactoryType.SingleThreaded);
            _dwrite = DWrite.DWriteCreateFactory<IDWriteFactory>(Vortice.DirectWrite.FactoryType.Shared);
            using var unhinted = _dwrite.QueryInterface<IDWriteFactory2>();
            _rendering = unhinted.CreateCustomRenderingParams(1.8f, 1f, 1f, 0f, PixelGeometry.Flat, RenderingMode.NaturalSymmetric, GridFitMode.Disabled);
            _crisp = unhinted.CreateCustomRenderingParams(1.8f, 1f, 1f, 0f, PixelGeometry.Flat, RenderingMode.NaturalSymmetric, GridFitMode.Disabled);
            _fonts = OverlayFonts.Collection(_dwrite);
            return true;
        }
        catch (Exception ex) when (ex is SharpGen.Runtime.SharpGenException or DllNotFoundException or EntryPointNotFoundException)
        {
            _failed = true;
            App.LogError(ex);
            return false;
        }
    }

    private static IDWriteTypography? _tabular;

    private static void Tabular(IDWriteTextLayout layout, string text)
    {
        if (!HasDigit(text)) return;
        if (_tabular is null)
        {
            _tabular = _dwrite!.CreateTypography();
            _tabular.AddFontFeature(new FontFeature { NameTag = FontFeatureTag.TabularFigures, Parameter = 1 });
        }
        layout.SetTypography(_tabular, new TextRange(0, (uint)text.Length));
    }

    private static bool HasDigit(string text)
    {
        foreach (char c in text)
            if (c is >= '0' and <= '9') return true;
        return false;
    }

    private static IDWriteTextFormat Format(float size, int weight, TextAlign align, TextFace face)
    {
        var key = (MathF.Round(size * 4) / 4, weight, align, face);
        if (Formats.TryGetValue(key, out var f)) return f;
        var stretch = face.Stretch is >= 1 and <= 9 ? (FontStretch)face.Stretch : FontStretch.Normal;
        f = face.System is { Length: > 0 } system
            ? _dwrite!.CreateTextFormat(system, (FontWeight)weight, Vortice.DirectWrite.FontStyle.Normal, stretch, key.Item1)
            : _fonts is null
            ? _dwrite!.CreateTextFormat("Segoe UI", (FontWeight)weight, Vortice.DirectWrite.FontStyle.Normal, FontStretch.Normal, key.Item1)
            : _dwrite!.CreateTextFormat(OverlayFonts.Family, _fonts, (FontWeight)weight, Vortice.DirectWrite.FontStyle.Normal, FontStretch.Normal, key.Item1, "en-us");
        f.WordWrapping = WordWrapping.NoWrap;
        f.ParagraphAlignment = ParagraphAlignment.Near;
        f.TextAlignment = align switch { TextAlign.Center => TextAlignment.Center, TextAlign.Right => TextAlignment.Trailing, _ => TextAlignment.Leading };
        return Formats[key] = f;
    }

    public static float Measure(string text, float size, int weight, TextFace face = default)
    {
        if (text.Length == 0 || !Factories()) return -1;
        var key = (text, size, weight, face);
        if (Widths.TryGetValue(key, out var w)) return w;
        if (Widths.Count >= 4096) Widths.Clear();
        using var layout = _dwrite!.CreateTextLayout(text, Format(size, weight, TextAlign.Left, face), float.MaxValue, float.MaxValue);
        Tabular(layout, text);
        return Widths[key] = layout.Metrics.WidthIncludingTrailingWhitespace;
    }

    public static InkBox? Ink(string text, float size, int weight, TextFace face = default)
    {
        if (text.Length == 0 || !Factories()) return null;
        var key = (text, MathF.Round(size * 4) / 4, weight, face);
        if (Inks.TryGetValue(key, out var known)) return known;
        if (Inks.Count >= 512) Inks.Clear();
        const float Room = 4096;
        using var layout = _dwrite!.CreateTextLayout(text, Format(key.Item2, weight, TextAlign.Left, face), Room, Room);
        Tabular(layout, text);
        var over = layout.OverhangMetrics;
        var lines = new LineMetrics[1];
        layout.GetLineMetrics(lines, out _);
        return Inks[key] = new InkBox(-over.Left, Room + over.Right, -over.Top, Room + over.Bottom, lines[0].Baseline);
    }

    private readonly List<(float X1, float Y1, float X2, float Y2, float Width, Color Color)> _lines = new();

    public void Clear()
    {
        _runs.Clear();
        _lines.Clear();
    }

    public void Line(float x1, float y1, float x2, float y2, float width, Color color)
    {
        if (color.A > 0 && width > 0) _lines.Add((x1, y1, x2, y2, width, color));
    }

    public const int Regular = 400, Semibold = 600, Bold = 700;

    public void Add(string text, float size, int weight, Color color, RectangleF box, TextAlign align, bool crisp = false, TextFace face = default, RectangleF clip = default)
    {
        if (text.Length > 0 && color.A > 0 && box.Width > 0) _runs.Add(new Run(text, size, weight, color, box, align, crisp, face, clip));
    }

    public bool Render(IntPtr dc, Size size)
    {
        if (_runs.Count == 0 && _lines.Count == 0) return true;
        if (dc == IntPtr.Zero || !Factories()) return false;
        try
        {
            if (_target is null)
            {
                var props = new RenderTargetProperties(RenderTargetType.Software, new Vortice.DCommon.PixelFormat(Vortice.DXGI.Format.B8G8R8A8_UNorm, AlphaMode.Premultiplied), 96, 96, RenderTargetUsage.None, Vortice.Direct2D1.FeatureLevel.Default);
                _target = _d2d!.CreateDCRenderTarget(props);
                _target.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Grayscale;
                _target.TextRenderingParams = _rendering;
                _crispApplied = false;
                _brush = _target.CreateSolidColorBrush(new Color4(1f, 1f, 1f, 1f));
            }
            GdiFlush();
            IntPtr bitmap = GetCurrentObject(dc, ObjBitmap);
            if (dc != _boundDc || size != _boundSize || bitmap != _boundBitmap)
            {
                _target.BindDC(dc, new Vortice.RawRect(0, 0, size.Width, size.Height));
                _boundDc = dc;
                _boundSize = size;
                _boundBitmap = bitmap;
            }
            _target.BeginDraw();
            _frame++;
            foreach (var r in _runs)
            {
                if (r.Crisp != _crispApplied)
                {
                    _target.TextRenderingParams = r.Crisp ? _crisp : _rendering;
                    _crispApplied = r.Crisp;
                }
                float a = r.Color.A / 255f;
                _brush!.Color = new Color4(r.Color.R / 255f, r.Color.G / 255f, r.Color.B / 255f, a);
                float left = r.Box.X, top = r.Box.Y, right = left + r.Box.Width, bottom = top + r.Box.Height;
                bool clipped = r.Clip.Width > 0 && r.Clip.Height > 0;
                if (clipped) _target.PushAxisAlignedClip(new Vortice.RawRectF(r.Clip.Left, r.Clip.Top, r.Clip.Right, r.Clip.Bottom), AntialiasMode.Aliased);
                _target.DrawTextLayout(new System.Numerics.Vector2(left, top), Layout(r, right - left, bottom - top), _brush);
                if (clipped) _target.PopAxisAlignedClip();
            }
            foreach (var l in _lines)
            {
                _brush!.Color = new Color4(l.Color.R / 255f, l.Color.G / 255f, l.Color.B / 255f, l.Color.A / 255f);
                _target.DrawLine(new System.Numerics.Vector2(l.X1, l.Y1), new System.Numerics.Vector2(l.X2, l.Y2), _brush, l.Width);
            }
            _target.EndDraw();
            GdiFlush();
            return true;
        }
        catch (SharpGen.Runtime.SharpGenException ex)
        {
            App.LogError(ex);
            DisposeTarget();
            return false;
        }
        finally
        {
            _runs.Clear();
            _lines.Clear();
            DropUnused();
        }
    }

    private IDWriteTextLayout Layout(in Run r, float width, float height)
    {
        var key = new LayoutKey(r.Text, MathF.Round(r.Size * 4) / 4, r.Weight, r.Align, width, height, r.Face);
        if (_layouts.TryGetValue(key, out var known))
        {
            if (known.Frame != _frame) _layouts[key] = (known.Layout, _frame);
            return known.Layout;
        }
        var layout = _dwrite!.CreateTextLayout(r.Text, Format(r.Size, r.Weight, r.Align, r.Face), width, height);
        Tabular(layout, r.Text);
        _layouts[key] = (layout, _frame);
        return layout;
    }

    private void DropUnused()
    {
        if (_layouts.Count == 0) return;
        _unused.Clear();
        foreach (var (key, entry) in _layouts)
            if (entry.Frame != _frame) _unused.Add(key);
        foreach (var key in _unused)
        {
            _layouts[key].Layout.Dispose();
            _layouts.Remove(key);
        }
        _unused.Clear();
    }

    private void DisposeTarget()
    {
        _brush?.Dispose();
        _brush = null;
        _target?.Dispose();
        _target = null;
        _boundDc = IntPtr.Zero;
        _boundBitmap = IntPtr.Zero;
        _boundSize = Size.Empty;
    }

    public void Dispose()
    {
        DisposeTarget();
        foreach (var entry in _layouts.Values) entry.Layout.Dispose();
        _layouts.Clear();
    }

    private const int ObjBitmap = 7;

    [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern bool GdiFlush();
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern IntPtr GetCurrentObject(IntPtr dc, int type);
}
