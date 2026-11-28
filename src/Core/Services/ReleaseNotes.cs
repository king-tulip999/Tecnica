using System.Text.RegularExpressions;

namespace Core.Services;

internal enum ChangeKind { Important, New, Improved, Fixed }

internal sealed record NoteEntry(ChangeKind Kind, string Area, string? Name, string Text, IReadOnlyList<string> Details, string? Change = null, string? Intro = null, bool Beta = false);

internal sealed record ReleaseNoteSet(IReadOnlyList<NoteEntry> Entries, bool HasOtherApps)
{
    public int Count => Entries.Count;

    public IEnumerable<NoteEntry> Of(ChangeKind kind) => Entries.Where(e => e.Kind == kind);

    public int CountOf(ChangeKind kind) => Entries.Count(e => e.Kind == kind);
}

internal static class ReleaseNotes
{
    public const string General = "";

    private sealed class Item
    {
        public string Text = "";
        public readonly List<string> Details = new();
    }

    private sealed class Section
    {
        public string Name = "";
        public AppKind[]? Scope;
        public readonly List<string> Intro = new();
        public readonly List<Item> Items = new();
    }

    private static readonly RegexOptions Options = RegexOptions.CultureInvariant;
    private static readonly RegexOptions NoCase = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;
    private static readonly Regex HeadingLine = new(@"^\s{0,3}(#{1,6})\s+(.*?)\s*#*\s*$", Options);
    private static readonly Regex BulletLine = new(@"^(\s*)(?:[-*+]|\d+[.)])\s+(.*)$", Options);
    private static readonly Regex Rule = new(@"^\s{0,3}([-*_])(\s*\1){2,}\s*$", Options);
    private static readonly Regex Definition = new(@"^\s{0,3}\[[^\]]+\]:\s*\S+", Options);
    private static readonly Regex Image = new(@"!\[([^\]]*)\]\([^)]*\)", Options);
    private static readonly Regex Link = new(@"\[([^\]]+)\]\([^)]*\)", Options);
    private static readonly Regex RefLink = new(@"\[([^\]]+)\]\[[^\]]*\]", Options);
    private static readonly Regex AutoLink = new(@"<(https?://[^>\s]+)>", Options);
    private static readonly Regex Tag = new(@"</?[A-Za-z][^>]*>", Options);
    private static readonly Regex UnderscoreStrong = new(@"__(?=\S)(.+?)(?<=\S)__", Options);
    private static readonly Regex StarEmphasis = new(@"(?<![\*\w])\*(?=[^\s*])(.+?)(?<=[^\s*])\*(?![\*\w])", Options);
    private static readonly Regex UnderscoreEmphasis = new(@"(?<!\w)_(?=\S)(.+?)(?<=\S)_(?!\w)", Options);
    private static readonly Regex Strike = new(@"~~(.+?)~~", Options);
    private static readonly Regex Code = new(@"`+([^`]*)`+", Options);
    private static readonly Regex Escape = new(@"\\([\\`*_{}\[\]()#+\-.!>~|])", Options);
    private static readonly Regex Spaces = new(@"\s{2,}", Options);

    private static readonly Regex NewOrBeta = new(@"\((new|beta)\)", NoCase);
    private static readonly Regex Beta = new(@"\(beta\)", NoCase);
    private static readonly Regex Was = new(@"\(was ([^)]*)\)", NoCase);
    private static readonly Regex AreaMarks = new(@"\s*\((new|beta|was [^)]*)\)\s*", NoCase);
    private static readonly Regex NewHeading = new(@"^New\s+", NoCase);
    private static readonly Regex FixHeading = new(@"^(Fixed|Fixes)$", NoCase);
    private static readonly Regex ImportantHeading = new(@"^(Important|Action needed)\b", NoCase);
    private static readonly Regex ActionLead = new(@"^(Important|Action needed):\s*", NoCase);
    private static readonly Regex RemovedLead = new(@"^Removed:\s*", NoCase);
    private static readonly Regex FixedLead = new(@"^Fixed:\s*", NoCase);
    private static readonly Regex NewLead = new(@"^New\b", Options);
    private static readonly Regex BoldName = new(@"^\*\*(.+?)\*\*\s*:?\s*(.*)$", Options);
    private static readonly Regex PlainName = new(@"^([A-Z][^:.!?""*]{0,38}?):\s+(.*)$", Options);
    private static readonly Regex Lead = new(@"^(Fixed|Removed|Important|Action needed)$", NoCase);

    private static readonly (Regex Pattern, string Change)[] Changes =
    {
        (new Regex(@"\b(is|are) now called\b", NoCase), "Renamed"),
        (new Regex(@"\b(is|are) gone\b|\bwere removed\b", NoCase), "Removed"),
        (new Regex(@"\bnow come from\b|^(\S+\s){0,4}(are )?moved (to|onto)\b|\b(is|are) now (under|in|at)\b", NoCase), "Moved"),
        (new Regex(@"\breplaces\s+\w", NoCase), "Changed"),
    };

    public static ReleaseNoteSet For(string? markdown, AppKind app)
    {
        var sections = Parse(markdown);
        var mine = sections.Where(s => Relevant(s, app)).ToList();
        return new ReleaseNoteSet(Sort(mine), sections.Any(s => !Relevant(s, app) && (s.Items.Count > 0 || s.Intro.Count > 0)));
    }

    private static List<Section> Parse(string? markdown)
    {
        var sections = new List<Section>();
        AppKind[]? scope = null;
        Section? area = null;
        Item? item = null;
        var paragraph = new List<string>();
        Section Open(string name)
        {
            var section = new Section { Name = name, Scope = scope };
            sections.Add(section);
            item = null;
            return section;
        }
        void EndParagraph()
        {
            if (paragraph.Count == 0) return;
            area ??= Open("");
            area.Intro.Add(string.Join(" ", paragraph));
            paragraph.Clear();
        }
        foreach (var raw in (markdown ?? "").Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal) || Rule.IsMatch(line) || Definition.IsMatch(line) || line.Trim().Length == 0)
            {
                EndParagraph();
                continue;
            }
            if (HeadingLine.Match(line) is { Success: true } h)
            {
                EndParagraph();
                var text = Inline(h.Groups[2].Value);
                var apps = Enum.GetValues<AppKind>().Where(a => Regex.IsMatch(text, $@"\b{a}\b", NoCase)).ToArray();
                if (h.Groups[1].Value.Length <= 2 && apps.Length > 0)
                {
                    scope = apps;
                    area = null;
                    item = null;
                    continue;
                }
                area = Open(text);
                continue;
            }
            if (BulletLine.Match(line) is { Success: true } b)
            {
                EndParagraph();
                area ??= Open("");
                int indent = b.Groups[1].Value.Replace("\t", "    ").Length;
                if (indent >= 2 && item is not null) item.Details.Add(b.Groups[2].Value.Trim());
                else
                {
                    item = new Item { Text = b.Groups[2].Value.Trim() };
                    area.Items.Add(item);
                }
                continue;
            }
            if (paragraph.Count == 0 && item is not null && raw.StartsWith("  ", StringComparison.Ordinal))
            {
                if (item.Details.Count > 0) item.Details[^1] += " " + line.Trim();
                else item.Text += " " + line.Trim();
                continue;
            }
            paragraph.Add(line.TrimStart().TrimStart('>').Trim());
        }
        EndParagraph();
        return sections;
    }

    private static bool Relevant(Section section, AppKind app) =>
        section.Scope is not { } scope
        || scope.Contains(app)
        || app == AppKind.Cromatica && scope.Contains(AppKind.Velocita) && section.Name.StartsWith("Livery Shop", StringComparison.OrdinalIgnoreCase);

    private static List<NoteEntry> Sort(List<Section> sections)
    {
        var entries = new List<NoteEntry>();
        foreach (var section in sections)
        {
            string area = AreaMarks.Replace(section.Name, " ").Trim();
            string intro = string.Join(" ", section.Intro.Select(Inline).Where(t => t.Length > 0));
            if (Was.Match(section.Name) is { Success: true } was && area.Length > 0)
                entries.Add(new NoteEntry(ChangeKind.Important, General, null, $"**{Inline(was.Groups[1].Value.Trim())}** is now **{area}**.", Array.Empty<string>(), "Renamed"));
            if (NewOrBeta.IsMatch(section.Name))
            {
                var lines = section.Items.Select(i => Inline(i.Text)).Where(t => t.Length > 0).ToList();
                string lead = intro.Length > 0 ? intro : lines.Count > 0 ? lines[0] : "";
                if (intro.Length == 0 && lines.Count > 0) lines.RemoveAt(0);
                if (area.Length > 0 || lead.Length > 0)
                    entries.Add(new NoteEntry(ChangeKind.New, General, area.Length > 0 ? area : null, lead, lines, Beta: Beta.IsMatch(section.Name)));
                continue;
            }
            bool newHeading = NewHeading.IsMatch(section.Name), fixHeading = FixHeading.IsMatch(section.Name.Trim()), importantHeading = ImportantHeading.IsMatch(section.Name.Trim());
            string itemArea = newHeading ? Capitalized(NewHeading.Replace(area, "")) : FixHeading.IsMatch(area) || importantHeading ? General : area;
            bool first = true;
            foreach (var item in section.Items)
            {
                string text = item.Text;
                ChangeKind? kind = fixHeading ? ChangeKind.Fixed : importantHeading ? ChangeKind.Important : newHeading ? ChangeKind.New : null;
                string? change = importantHeading ? "Action needed" : null;
                if (ActionLead.IsMatch(text)) { text = ActionLead.Replace(text, ""); kind = ChangeKind.Important; change = "Action needed"; }
                else if (RemovedLead.IsMatch(text)) { text = RemovedLead.Replace(text, ""); kind = ChangeKind.Important; change = "Removed"; }
                else if (kind is null && FixedLead.IsMatch(text)) { text = FixedLead.Replace(text, ""); kind = ChangeKind.Fixed; }
                if (kind is null)
                    foreach (var (pattern, label) in Changes)
                        if (pattern.IsMatch(text)) { kind = ChangeKind.Important; change = label; break; }
                if (kind is null && NewLead.IsMatch(text)) kind = ChangeKind.New;
                text = Capitalized(text);
                var (name, rest) = kind == ChangeKind.Important ? (null, text) : SplitName(text);
                string body = Inline(Capitalized(rest));
                if (body.Length == 0 && name is null) continue;
                entries.Add(new NoteEntry(kind ?? ChangeKind.Improved, itemArea, name is null ? null : Inline(name), body,
                    item.Details.Select(Inline).Where(d => d.Length > 0).ToList(), change, first && kind != ChangeKind.Important && intro.Length > 0 ? intro : null));
                first = false;
            }
            if (section.Items.Count == 0 && intro.Length > 0)
                entries.Add(new NoteEntry(fixHeading ? ChangeKind.Fixed : ChangeKind.Improved, itemArea, null, intro, Array.Empty<string>()));
        }
        return entries;
    }

    internal static (string? Name, string Body) SplitName(string text)
    {
        if (BoldName.Match(text) is { Success: true } bold) return (bold.Groups[1].Value, bold.Groups[2].Value);
        if (PlainName.Match(text) is { Success: true } plain && plain.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 3 && !Lead.IsMatch(plain.Groups[1].Value))
            return (plain.Groups[1].Value, plain.Groups[2].Value);
        return (null, text);
    }

    private static string Capitalized(string text) =>
        text.Length > 0 && char.IsLower(text[0]) ? char.ToUpperInvariant(text[0]) + text[1..] : text;

    internal static string Inline(string text)
    {
        text = Image.Replace(text, "$1");
        text = Link.Replace(text, "$1");
        text = RefLink.Replace(text, "$1");
        text = AutoLink.Replace(text, "$1");
        text = Code.Replace(text, "$1");
        text = Tag.Replace(text, "");
        text = UnderscoreStrong.Replace(text, "**$1**");
        text = StarEmphasis.Replace(text, "$1");
        text = UnderscoreEmphasis.Replace(text, "$1");
        text = Strike.Replace(text, "$1");
        text = Escape.Replace(text, "$1");
        return Spaces.Replace(text, " ").Trim();
    }

    public static IEnumerable<(string Text, bool Bold)> Runs(string text)
    {
        var parts = text.Split("**");
        for (int i = 0; i < parts.Length; i++)
            if (parts[i].Length > 0) yield return (parts[i], i % 2 == 1 && i < parts.Length - (parts.Length % 2 == 0 ? 1 : 0));
    }
}
