using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Core.Config;
using Core.SimRacing.Hud;

namespace Core.Overlay;

internal sealed partial class OverlayRenderer
{
    private static readonly TextFace MonoFace = new("Cascadia Mono");
    private Font? _monoBody, _monoSmall, _monoBig, _monoMid;
    private float _monoScale;
    private Pen? _dashPen, _edgePen;
    private readonly Dictionary<string, string> _lower = new();
    private readonly List<List<Cell>> _slots = new();
    private readonly List<(Group Group, List<List<Cell>> Slots)> _rows = new();

    private void EnsureMono(float scale)
    {
        if (_monoBody is not null && Math.Abs(scale - _monoScale) < 0.001f) return;
        _monoBody?.Dispose(); _monoSmall?.Dispose(); _monoBig?.Dispose(); _monoMid?.Dispose();
        _monoScale = scale;
        var family = new FontFamily(GenericFontFamilies.Monospace);
        foreach (var name in new[] { "Cascadia Mono", "Consolas" })
            try { family = new FontFamily(name); break; } catch (ArgumentException) { }
        _monoBody = new Font(family, 12.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        _monoSmall = new Font(family, 10.5f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        _monoBig = new Font(family, 36f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
        _monoMid = new Font(family, 18f * scale, FontStyle.Bold, GraphicsUnit.Pixel);
    }

    private void DisposeTerminal()
    {
        _monoBody?.Dispose(); _monoSmall?.Dispose(); _monoBig?.Dispose(); _monoMid?.Dispose();
        _dashPen?.Dispose(); _edgePen?.Dispose();
    }

    private float MonoWidth(string text, Font font)
    {
        if (text.Length == 0) return 0;
        int weight = font.Bold ? SharpText.Bold : SharpText.Regular;
        float w = SharpText.Measure(text, font.Size, weight, MonoFace);
        return w >= 0 ? w : _measure.MeasureString(text, font, PointF.Empty, _format).Width;
    }

    private float Chars(int count, Font font) => count * MonoWidth("0", font);

    private float MonoText(Graphics g, string text, Font font, Color color, float x, float y)
    {
        if (text.Length == 0) return 0;
        float w = MonoWidth(text, font);
        float h = font.GetHeight(g);
        if (SharpText.Available)
            _sharp.Add(text, font.Size, font.Bold ? SharpText.Bold : SharpText.Regular, color, new RectangleF(MathF.Round(x), MathF.Round(y), w + 4, h + 2), TextAlign.Left, face: MonoFace);
        else
            g.DrawString(text, font, BrushFor(color), MathF.Round(x), MathF.Round(y), _format);
        return w;
    }

    private string Lower(string text)
    {
        bool upper = false;
        foreach (char c in text) if (char.IsUpper(c)) { upper = true; break; }
        if (!upper) return text;
        if (_lower.TryGetValue(text, out var low)) return low;
        if (_lower.Count >= MaxCachedWidths) _lower.Clear();
        return _lower[text] = text.ToLowerInvariant();
    }

    private static string TerminalUnit(string unit) => unit switch
    {
        Services.CapsUnits.Ms => Services.Units.Ms,
        Services.CapsUnits.MHz => Services.Units.MHz,
        Services.CapsUnits.GHz => Services.Units.GHz,
        Services.CapsUnits.Rpm => "rpm",
        _ => unit,
    };

    private static bool Tight(string unit) => unit.StartsWith('°') || unit.StartsWith('%');

    private static int CellChars(Cell c)
    {
        int n = Math.Max(c.Value.Length, c.Tone == Tone.Dim ? 0 : c.Template.Length);
        if (c.Prefix.Length > 0) n += c.Prefix.Length + 1;
        string unit = TerminalUnit(c.Unit);
        if (unit.Length > 0) n += unit.Length + (Tight(unit) ? 0 : 1);
        return n;
    }

    private static int SlotChars(List<Cell> slot)
    {
        int n = 0;
        for (int i = 0; i < slot.Count; i++) n += CellChars(slot[i]) + (i > 0 ? 1 : 0);
        return n;
    }

    private static bool IsTemp(OverlayMetric? m) => m is OverlayMetric.GpuTemp or OverlayMetric.CpuTemp;
    private static bool IsAverageTemp(OverlayMetric? m) => m is OverlayMetric.AverageGpuTemp or OverlayMetric.AverageCpuTemp;
    private static bool IsLoad(OverlayMetric? m) => m is OverlayMetric.GpuLoad or OverlayMetric.CpuLoad;

    private List<List<Cell>> SlotsOf(Group group)
    {
        var slots = new List<List<Cell>>();
        foreach (var cell in group.Cells)
        {
            if (IsAverageTemp(cell.Metric) && slots.Count > 0 && IsTemp(slots[^1][0].Metric)) { slots[^1].Add(cell); continue; }
            slots.Add(new List<Cell> { cell });
        }
        int load = slots.FindIndex(s => IsLoad(s[0].Metric));
        if (load > 1)
        {
            var moved = slots[load];
            slots.RemoveAt(load);
            slots.Insert(1, moved);
        }
        return slots;
    }

    private float DrawSlot(Graphics g, Group group, List<Cell> slot, float x, float y, float lh, Palette colors, bool dim, bool hit = true)
    {
        float start = x;
        var font = _monoBody!;
        var faint = Color.FromArgb(150, colors.Secondary);
        for (int i = 0; i < slot.Count; i++)
        {
            var cell = slot[i];
            float cellStart = x;
            if (i > 0) x += Chars(1, font);
            if (cell.Prefix.Length > 0)
            {
                x += MonoText(g, Lower(cell.Prefix), font, dim ? faint : colors.Secondary, x, y);
                x += Chars(1, font);
            }
            var tone = cell.Tone == Tone.Normal && dim ? colors.Secondary : ToneColor(cell.Tone == Tone.Fps ? Tone.Normal : cell.Tone, colors);
            x += MonoText(g, cell.Value, font, tone, x, y);
            string unit = TerminalUnit(cell.Unit);
            if (unit.Length > 0)
            {
                if (!Tight(unit)) x += Chars(1, font);
                x += MonoText(g, unit, font, dim ? faint : colors.Secondary, x, y);
            }
            if (hit) Hits?.Add(new(group.Key, cell.Metric, new RectangleF(cellStart, y, x - cellStart, lh)));
        }
        return x - start;
    }

    private void Dashed(Graphics g, float x1, float x2, float y, Palette colors, float scale)
    {
        var pen = CachedPen(ref _dashPen, Color.FromArgb(90, colors.Secondary), Math.Max(1f, scale));
        pen.DashPattern = new[] { 3f, 3f };
        g.DrawLine(pen, x1, MathF.Round(y) + 0.5f, x2, MathF.Round(y) + 0.5f);
    }

    private static float? Fraction(Group group, OverlayData d) => group.Key switch
    {
        "VRAM" when d.Hardware is { VramUsedMb: { } u, VramTotalMb: { } t } && t > 0 => (float)(u / t),
        "RAM" when d.Hardware is { RamUsedGb: { } u, RamTotalGb: { } t } && t > 0 => (float)(u / t),
        _ => null,
    };

    private void Blocks(Graphics g, float right, float y, float lh, float fraction, Palette colors, float scale)
    {
        const int count = 10;
        float w = 5 * scale, gap = 2 * scale, h = 10 * scale;
        float x = right - count * w - (count - 1) * gap;
        int lit = (int)Math.Round(Math.Clamp(fraction, 0, 1) * count);
        for (int i = 0; i < count; i++)
            g.FillRectangle(BrushFor(i < lit ? colors.Accent : Color.FromArgb(70, colors.Secondary)), MathF.Round(x + i * (w + gap)), MathF.Round(y + (lh - h) / 2), MathF.Round(w), MathF.Round(h));
    }

    private static float BlocksWidth(float scale) => 10 * 5 * scale + 9 * 2 * scale;

    private Size RenderTerminal(OverlayLayout layout, OverlayData data, List<Group> groups, Palette colors, float scale, Func<Size, Graphics> surface)
    {
        EnsureMono(scale);
        var body = _monoBody!;
        bool compact = layout.Style == OverlayStyle.Compact;
        float pad = 9 * scale, side = 11 * scale, lh = body.GetHeight(_measure) * 1.3f, smallH = _monoSmall!.GetHeight(_measure) * 1.25f, gap = 18 * scale;

        Group? fps = groups.Find(x => x.Key == "FPS");
        Cell? big = fps?.Cells.Find(c => c.Tone == Tone.Fps);
        var note = fps?.Cells.Find(c => c.Tone == Tone.Dim);
        var frame = fps?.Cells.Find(c => c.Metric == OverlayMetric.FrameTime);
        var stats = fps is null ? new List<Cell>() : fps.Cells.FindAll(c => c.Tone != Tone.Fps && c.Tone != Tone.Dim && c.Metric != OverlayMetric.FrameTime);
        bool head = fps is not null && (big is not null || note is not null);

        _rows.Clear();
        foreach (var group in groups)
            if (!(head && ReferenceEquals(group, fps)))
                _rows.Add((group, SlotsOf(group)));

        bool graph = layout.ShowGraph && data.FrameTimes.Length > 1 && !compact && fps is not null;
        return compact
            ? RenderTerminalCompact(colors, scale, surface, head, big, note, frame, stats, fps, pad, side, lh, gap, layout.BackgroundOpacity)
            : RenderTerminalExpanded(data, colors, scale, surface, head, big, note, frame, stats, fps, graph, pad, side, lh, smallH, gap, layout);
    }

    private Graphics Begin(Func<Size, Graphics> surface, int width, int height, int opacity, Palette colors, float scale)
    {
        var g = surface(new Size(width, height));
        _drawn = g;
        _sharp.Clear();
        g.SmoothingMode = SmoothingMode.None;
        g.Clear(Color.Transparent);
        int alpha = (int)Math.Round(Math.Clamp(opacity, 0, 100) * 2.55);
        g.TextRenderingHint = alpha >= HudPainter.ClearTypeAlpha ? TextRenderingHint.ClearTypeGridFit : TextRenderingHint.AntiAlias;
        g.TextContrast = 0;
        if (alpha > 0)
        {
            g.FillRectangle(BrushFor(Color.FromArgb(alpha, colors.Background)), 0, 0, width, height);
            g.DrawRectangle(CachedPen(ref _edgePen, Color.FromArgb(Math.Min(alpha, 110), colors.Secondary), 1), 0, 0, width - 1, height - 1);
        }
        return g;
    }

    private Size RenderTerminalExpanded(OverlayData data, Palette colors, float scale, Func<Size, Graphics> surface, bool head, Cell? big, Cell? note, Cell? frame,
        List<Cell> stats, Group? fps, bool graph, float pad, float side, float lh, float smallH, float gap, OverlayLayout layout)
    {
        var body = _monoBody!; var small = _monoSmall!;
        string command = Lower(AppIdentity.Name) + (head ? " --perf" : " --hw");
        float headerW = Chars(command.Length + 2, small);

        float bigH = big is not null ? _monoBig!.GetHeight(_measure) : note is not null ? lh : 0;
        float statsW = 0;
        int statLabel = 0, statValue = 0;
        foreach (var s in stats) { statLabel = Math.Max(statLabel, s.Prefix.Length); statValue = Math.Max(statValue, Math.Max(s.Value.Length, s.Template.Length)); }
        if (stats.Count > 0) statsW = Chars(statLabel + 1 + statValue, body);
        float fpsW = head ? (big is not null ? MonoWidth(big.Value, _monoBig!) + Chars(4, small) : Chars(note!.Value.Length, body)) + (statsW > 0 ? gap + statsW : 0) : 0;
        float frameW = frame is not null || graph ? Chars(13, small) + (frame is not null ? gap + Chars(CellChars(frame), body) : 0) : 0;

        int labelChars = 0;
        float leftW = 0, rightW = 0, singleW = 0;
        foreach (var (group, slots) in _rows)
        {
            labelChars = Math.Max(labelChars, Lower(group.Label).Length + 3);
            bool bar = slots.Count == 1 && Fraction(group, data) is not null;
            for (int i = 0; i < slots.Count; i++)
            {
                float w = Chars(SlotChars(slots[i]), body);
                if (i % 2 == 0) { if (i + 1 < slots.Count || bar) leftW = Math.Max(leftW, w); else singleW = Math.Max(singleW, w); }
                else rightW = Math.Max(rightW, w);
            }
            if (bar) rightW = Math.Max(rightW, BlocksWidth(scale));
        }
        float labelW = Chars(labelChars, body);
        float rowsW = _rows.Count == 0 ? 0 : labelW + gap + Math.Max(singleW, leftW + (rightW > 0 ? gap + rightW : 0));
        float contentW = Math.Max(Math.Max(headerW, fpsW), Math.Max(Math.Max(frameW, rowsW), graph ? 150 * scale : 0));

        float graphH = 34 * scale;
        float height = pad + smallH + 6 * scale;
        if (head) height += bigH + 4 * scale;
        if (frame is not null || graph) height += smallH + (graph ? graphH + 8 * scale : 2 * scale);
        foreach (var (_, slots) in _rows) height += 7 * scale + (slots.Count + 1) / 2 * lh;
        height += pad - 2 * scale;

        int width = Math.Max(20, (int)Math.Ceiling(contentW + side * 2));
        var g = Begin(surface, width, Math.Max(20, (int)Math.Ceiling(height)), layout.BackgroundOpacity, colors, scale);
        float left = side, right = width - side, y = pad;
        var faint = Color.FromArgb(150, colors.Secondary);

        float x = left + MonoText(g, ">", small, colors.Accent, left, y);
        MonoText(g, " " + command, small, faint, x, y);
        y += smallH + 2 * scale;
        Dashed(g, left, right, y, colors, scale);
        y += 4 * scale;

        if (head && fps is not null)
        {
            float top = y;
            if (big is not null)
            {
                float bw = MonoText(g, big.Value, _monoBig!, colors.Accent, left, y);
                Hits?.Add(new(fps.Key, big.Metric, new RectangleF(left, y, bw, bigH)));
                MonoText(g, "fps", small, colors.Secondary, left + bw + Chars(1, small), y + bigH - smallH - 3 * scale);
            }
            else
                MonoText(g, note!.Value, body, colors.Secondary, left, y);
            Hits?.Add(new(fps.Key, null, new RectangleF(left, top, Chars(3, body), bigH)));
            float sy = top + (bigH - stats.Count * lh) / 2;
            foreach (var s in stats)
            {
                float sx = right - statsW;
                MonoText(g, Lower(s.Prefix), body, colors.Secondary, sx, sy);
                float vw = MonoWidth(s.Value, body);
                MonoText(g, s.Value, body, ToneColor(s.Tone, colors), right - vw, sy);
                Hits?.Add(new(fps.Key, s.Metric, new RectangleF(sx, sy, statsW, lh)));
                sy += lh;
            }
            y += bigH + 4 * scale;
        }

        if (frame is not null || graph)
        {
            x = left + MonoText(g, "#", small, faint, left, y);
            MonoText(g, " frame_time", small, colors.Secondary, x, y);
            if (frame is not null && fps is not null)
            {
                string unit = TerminalUnit(frame.Unit);
                float uw = MonoWidth(unit, small), vw = MonoWidth(frame.Value, small);
                MonoText(g, unit, small, colors.Secondary, right - uw, y);
                MonoText(g, frame.Value, small, colors.Text, right - uw - Chars(1, small) - vw, y);
                Hits?.Add(new(fps.Key, frame.Metric, new RectangleF(right - uw - vw - Chars(1, small), y, uw + vw + Chars(1, small), smallH)));
            }
            y += smallH;
            if (graph)
            {
                Dashed(g, left, right, y, colors, scale);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                DrawGraph(g, new RectangleF(left, y + 4 * scale, right - left, graphH - 8 * scale), data.FrameTimes, colors with { Graph = colors.Accent }, scale);
                g.SmoothingMode = SmoothingMode.None;
                y += graphH;
                Dashed(g, left, right, y, colors, scale);
                y += 8 * scale;
            }
            else y += 2 * scale;
        }

        bool firstRow = true;
        foreach (var (group, slots) in _rows)
        {
            if (!firstRow || head || frame is not null || graph) Dashed(g, left, right, y + 3 * scale, colors, scale);
            firstRow = false;
            y += 7 * scale;
            float gy = y;
            x = left + MonoText(g, "//", body, faint, left, y);
            x += Chars(1, body);
            MonoText(g, Lower(group.Label), body, colors.Accent, x, y);
            float vx = left + labelW + gap;
            var fraction = slots.Count == 1 ? Fraction(group, data) : null;
            for (int i = 0; i < slots.Count; i += 2)
            {
                bool dim = i > 0;
                DrawSlot(g, group, slots[i], vx, y, lh, colors, dim);
                if (i + 1 < slots.Count)
                {
                    float drawn = DrawSlotWidth(slots[i + 1], body);
                    DrawSlot(g, group, slots[i + 1], right - drawn, y, lh, colors, dim);
                }
                else if (fraction is { } f) Blocks(g, right, y, lh, f, colors, scale);
                y += lh;
            }
            Hits?.Add(new(group.Key, null, new RectangleF(left, gy, labelW, lh)));
        }

        return new Size(width, Math.Max(20, (int)Math.Ceiling(height)));
    }

    private float DrawSlotWidth(List<Cell> slot, Font font)
    {
        float w = 0;
        for (int i = 0; i < slot.Count; i++)
        {
            var c = slot[i];
            if (i > 0) w += Chars(1, font);
            if (c.Prefix.Length > 0) w += MonoWidth(Lower(c.Prefix), font) + Chars(1, font);
            w += MonoWidth(c.Value, font);
            string unit = TerminalUnit(c.Unit);
            if (unit.Length > 0) w += (Tight(unit) ? 0 : Chars(1, font)) + MonoWidth(unit, font);
        }
        return w;
    }

    private Size RenderTerminalCompact(Palette colors, float scale, Func<Size, Graphics> surface, bool head, Cell? big, Cell? note, Cell? frame,
        List<Cell> stats, Group? fps, float pad, float side, float lh, float gap, int opacity)
    {
        var body = _monoBody!; var mid = _monoMid!;
        float midH = mid.GetHeight(_measure);
        float one = Chars(1, body), col = 12 * scale;
        var faint = Color.FromArgb(150, colors.Secondary);

        float headW = 0;
        if (head)
        {
            headW = Chars(2, body) + (big is not null ? MonoWidth(big.Value, mid) + Chars(4, body) : Chars(note!.Value.Length, body));
            foreach (var s in stats) headW += one * 2 + Chars(CellChars(s), body);
            if (frame is not null) headW += gap + Chars(CellChars(frame), body);
        }

        int labelChars = 0, firstChars = 0, secondChars = 0;
        float rowsW = 0;
        foreach (var (group, slots) in _rows)
        {
            labelChars = Math.Max(labelChars, Lower(group.Label).Length);
            if (Spans(group)) continue;
            if (slots.Count > 0) firstChars = Math.Max(firstChars, SlotChars(slots[0]));
            if (slots.Count > 1) secondChars = Math.Max(secondChars, SlotChars(slots[1]));
        }
        float labelW = Chars(labelChars, body), firstW = Chars(firstChars, body), secondW = Chars(secondChars, body);
        foreach (var (group, slots) in _rows)
        {
            int rest = 0;
            for (int i = Spans(group) ? 0 : 2; i < slots.Count; i++) rest += SlotChars(slots[i]) + (rest > 0 ? 3 : 0);
            float w = Spans(group) ? labelW + col + Chars(rest, body)
                : labelW + col + firstW + (secondChars > 0 ? col + secondW : 0) + (rest > 0 ? col + Chars(rest, body) : 0);
            rowsW = Math.Max(rowsW, w);
        }

        float contentW = Math.Max(headW, rowsW);
        float headH = head ? midH + 2 * scale : 0;
        float height = pad + headH + (head && _rows.Count > 0 ? 6 * scale : 0) + _rows.Count * lh + pad - 2 * scale;
        int width = Math.Max(20, (int)Math.Ceiling(contentW + side * 2));
        int h = Math.Max(20, (int)Math.Ceiling(height));
        var g = Begin(surface, width, h, opacity, colors, scale);
        float left = side, right = width - side, y = pad;

        if (head && fps is not null)
        {
            float baseY = y + midH - body.GetHeight(g) - 2 * scale;
            float x = left + MonoText(g, ">", body, colors.Accent, left, baseY) + one;
            if (big is not null)
            {
                float bw = MonoText(g, big.Value, mid, colors.Accent, x, y);
                Hits?.Add(new(fps.Key, big.Metric, new RectangleF(x, y, bw, midH)));
                x += bw + one;
                x += MonoText(g, "fps", body, colors.Secondary, x, baseY);
            }
            else x += MonoText(g, note!.Value, body, colors.Secondary, x, baseY);
            Hits?.Add(new(fps.Key, null, new RectangleF(left, y, Chars(2, body), midH)));
            foreach (var s in stats)
            {
                x += one * 2;
                x += DrawSlot(g, fps, new List<Cell> { s }, x, baseY, lh, colors, false);
            }
            if (frame is not null)
            {
                float fw = DrawSlotWidth(new List<Cell> { frame }, body);
                DrawSlot(g, fps, new List<Cell> { frame }, right - fw, baseY, lh, colors, false);
            }
            y += headH;
            if (_rows.Count > 0) { Dashed(g, left, right, y + 2 * scale, colors, scale); y += 6 * scale; }
        }

        foreach (var (group, slots) in _rows)
        {
            MonoText(g, Lower(group.Label), body, colors.Accent, left, y);
            Hits?.Add(new(group.Key, null, new RectangleF(left, y, labelW, lh)));
            float x = left + labelW + col;
            int from = 0;
            if (!Spans(group))
            {
                if (slots.Count > 0) DrawSlot(g, group, slots[0], x, y, lh, colors, false);
                x += firstW + col;
                if (secondChars > 0)
                {
                    if (slots.Count > 1)
                    {
                        float sw = DrawSlotWidth(slots[1], body);
                        DrawSlot(g, group, slots[1], x + secondW - sw, y, lh, colors, false);
                    }
                    x += secondW + col;
                }
                from = 2;
            }
            for (int i = from; i < slots.Count; i++)
            {
                if (i > from) x += MonoText(g, " · ", body, faint, x, y);
                x += DrawSlot(g, group, slots[i], x, y, lh, colors, i > 0);
            }
            y += lh;
        }
        return new Size(width, h);
    }

    private static bool Spans(Group group) => group.Key is "NET" or "FAN";
}
