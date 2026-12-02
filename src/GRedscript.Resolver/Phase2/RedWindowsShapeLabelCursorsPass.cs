using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GRedscript.Resolver.Phase2;

/// <summary>
/// RedWindows historical Pass 8 shape/label retained-index cursors.
/// These are search-start hints, not cached object references. Both searches
/// still scan every current array entry, so clearing or changing publicly
/// exposed widget arrays cannot return an obsolete shape/label reference.
/// </summary>
internal static class RedWindowsShapeLabelCursorsPass
{
    internal const string Rule = "REDWINDOWS_SHAPE_LABEL_CURSORS_V1";
    internal sealed record Result(string RuleId, string Status,
        int AppliedEdits, int AlreadyComplete, string? SourcePath,
        string? Reason, bool SourceUnchanged, bool GameplayValidated);
    private sealed record Span(string Name, int Open, int End);
    private sealed record Edit(int Start, int End, string Replacement);

    private const string ShapeStock = """
        for shape in this.shapes {
          if Equals(shape.id, shapeId) { return shape; }
        }
        return null;
        """;
    private const string LabelStock = """
        for label in this.labels {
          if Equals(label.id, labelId) { return label; }
        }
        return null;
        """;
    private const string ShapeFinal = """
        let count: Int32 = ArraySize(this.shapes);
        if count <= 0 { return null; }
        let start: Int32 = this.m_shapeFindCursor;
        if start < 0 || start >= count { start = 0; }
        let offset: Int32 = 0;
        while offset < count {
          let idx: Int32 = start + offset;
          if idx >= count { idx -= count; }
          let shape: ref<RWShape> = this.shapes[idx];
          if IsDefined(shape) && Equals(shape.id, shapeId) {
            this.m_shapeFindCursor = idx;
            return shape;
          }
          offset += 1;
        }
        return null;
        """;
    private const string LabelFinal = """
        let count: Int32 = ArraySize(this.labels);
        if count <= 0 { return null; }
        let start: Int32 = this.m_labelFindCursor;
        if start < 0 || start >= count { start = 0; }
        let offset: Int32 = 0;
        while offset < count {
          let idx: Int32 = start + offset;
          if idx >= count { idx -= count; }
          let label: ref<RWShapeLabel> = this.labels[idx];
          if IsDefined(label) && Equals(label.id, labelId) {
            this.m_labelFindCursor = idx;
            return label;
          }
          offset += 1;
        }
        return null;
        """;
    private static string Shape(string text) =>
        string.Join("|", SourceAdmission.ReadTokens(text).Select(x => x.Value));

    private static int Close(IReadOnlyList<SourceAdmission.Token> t,
        int first, string open, string close)
    {
        if (first < 0 || first >= t.Count || t[first].Value != open)
            return -1;
        int depth = 0;
        for (int i = first; i < t.Count; i++)
        {
            if (t[i].Value == open) depth++;
            else if (t[i].Value == close && --depth == 0) return i;
        }
        return -1;
    }

    private static (int Open, int End)? WidgetScope(string source)
    {
        var t = SourceAdmission.ReadTokens(source);
        (int Open, int End)? found = null;
        for (int i = 0; i + 2 < t.Count; i++)
        {
            if (t[i].Value != "class" || t[i+1].Value != "RWWidget") continue;
            if (found is not null || t[i+2].Value != "{") return null;
            int end = Close(t, i+2, "{", "}");
            if (end < 0) return null;
            found = (t[i+2].Start, t[end].End);
            i = end;
        }
        return found;
    }

    private static bool Identifier(string s) => s.Length > 0 &&
        (char.IsLetter(s[0]) || s[0] == '_') &&
        s.All(c => char.IsLetterOrDigit(c) || c == '_');

    // A newer author performs an ordered indexed scan instead of foreach.
    // The arrays and ids are publicly mutable. Do NOT rotate that search or
    // retain pointers: duplicates must still select the first current entry.
    // In the exact synchronous read-only loop the count is invariant; reuse
    // it for this invocation only. No added persistent state or callbacks.
    // An existing author/manual hoisted bound is complete for this variant.
    private static (bool Recognized, string? Changed) IndexedBound(
        string body, string method, string source)
    {
        var t = SourceAdmission.ReadTokens(body);
        var names = t.Select((token,i) => (token,i))
            .Where(x => x.token.Value == "let" && x.i+1 < t.Count &&
                Identifier(t[x.i+1].Value))
            .Select(x => t[x.i+1].Value).Distinct(StringComparer.Ordinal).ToArray();
        if (names.Length is < 2 or > 3) return (false,null);
        var array = method == "FindShape" ? "shapes" : "labels";
        var type = method == "FindShape" ? "RWShape" : "RWShapeLabel";
        var id = method == "FindShape" ? "shapeId" : "labelId";
        var shape = Shape(body);
        foreach (var idx in names)
        foreach (var item in names.Where(x => x != idx))
        {
            if (idx == id || item == id) continue;
            string initial = $"let {idx}: Int32 = 0;";
            string Loop(string bound) => $"while {idx} < {bound} {{ " +
                $"let {item}: ref<{type}> = this.{array}[{idx}]; " +
                $"if Equals({item}.id, {id}) {{ return {item}; }} " +
                $"{idx} += 1; }} return null;";
            string read = $"ArraySize(this.{array})";
            foreach (var bound in names.Where(x => x != idx && x != item && x != id))
            foreach (var declaration in new[] {
                $"let {bound}: Int32 = {read};", $"let {bound} = {read};" })
            {
                if (shape == Shape(initial + declaration + Loop(bound)) ||
                    shape == Shape(declaration + initial + Loop(bound)))
                    return (true,null);
            }
            if (shape != Shape(initial + Loop(read))) continue;
            string alias = method == "FindShape" ? "__gcoShapeFindCount" : "__gcoLabelFindCount";
            // Avoid even a manual name collision. The whole scoped method
            // was matched, so a new local can only change its length reads.
            var occupied = SourceAdmission.ReadTokens(source)
                .Select(x=>x.Value).ToHashSet(StringComparer.Ordinal);
            for (int suffix=2; occupied.Contains(alias); suffix++)
                alias = (method == "FindShape" ? "__gcoShapeFindCount" : "__gcoLabelFindCount") + suffix;
            int at = -1;
            for (int i=0;i<t.Count;i++) if(t[i].Value=="while"){at=i;break;}
            if(at<0 || at+8>=t.Count) throw new InvalidDataException("RW_CURSOR_INDEXED_BOUND_UNPROVEN");
            int start=t[at].Start, readStart=t[at+3].Start, readEnd=t[at+8].End;
            // Keep comments and all other original method bytes. Only add
            // the local declaration and replace the length expression.
            int line = body.LastIndexOf('\n',Math.Max(0,start-1))+1;
            string indent=body[line..start];
            string nl=body.Contains("\r\n",StringComparison.Ordinal)?"\r\n":"\n";
            string separator=indent.All(ch=>ch is ' ' or '\t')?nl+indent:" ";
            string next=body[..start]+$"let {alias}: Int32 = {read};"+separator+
                body[start..readStart]+alias+body[readEnd..];
            if(Shape(next)!=Shape(initial+$"let {alias}: Int32 = {read};"+Loop(alias)))
                throw new InvalidDataException("RW_CURSOR_INDEXED_BOUND_POSTCONDITION");
            return (true,next);
        }
        return (false,null);
    }

    private static IReadOnlyList<Span> Methods(string source)
    {
        var scope = WidgetScope(source);
        if (scope is null) return [];
        var t = SourceAdmission.ReadTokens(source);
        var result = new List<Span>();
        for (int i = 0; i + 2 < t.Count; i++)
        {
            if (t[i].Start <= scope.Value.Open || t[i].End >= scope.Value.End ||
                t[i].Value != "func" ||
                t[i + 1].Value is not ("FindShape" or "FindLabel") ||
                t[i + 2].Value != "(") continue;
            int args = Close(t, i + 2, "(", ")");
            if (args < 0) continue;
            int open = args + 1;
            while (open < t.Count && t[open].Value is not ("{" or ";"))
                open++;
            if (open >= t.Count || t[open].Value != "{") continue;
            int end = Close(t, open, "{", "}");
            if (end < 0 || t[end].End >= scope.Value.End) continue;
            string header = source[t[i].Start..t[open].Start];
            string expected = t[i + 1].Value == "FindShape" ?
                @"\bshapeId\s*:\s*CName\b" :
                @"\blabelId\s*:\s*CName\b";
            if (Regex.IsMatch(header, expected))
                result.Add(new(t[i + 1].Value, t[open].Start, t[end].End));
            i = end;
        }
        return result;
    }

    private static (string Status, string? Reason, string? Changed)
        Rewrite(string source)
    {
        var scope = WidgetScope(source);
        if (scope is null)
            return ("REFUSED", "RW_CURSOR_WIDGET_OWNER_UNPROVEN", null);
        string classText = source[scope.Value.Open..scope.Value.End];
        var methods = Methods(source);
        var edits = new List<Edit>();
        var refusals = new List<string>();
        var verified = new HashSet<string>(StringComparer.Ordinal);
        var indexed = new HashSet<string>(StringComparer.Ordinal);
        var requiredFields = new List<string>();
        var missing = new List<string>();
        string nl = source.Contains("\r\n", StringComparison.Ordinal) ?
            "\r\n" : "\n";
        foreach (string name in new[] { "FindShape", "FindLabel" })
        {
            bool isShape = name == "FindShape";
            string array = isShape ? "shapes" : "labels";
            string type = isShape ? "RWShape" : "RWShapeLabel";
            string field = isShape ? "m_shapeFindCursor" : "m_labelFindCursor";
            var anchor = Regex.Matches(classText,
                @"\bpublic\s+let\s+"+array+@"\s*:\s*array\s*<\s*ref\s*<\s*"+type+@"\s*>\s*>\s*;");
            var matches = methods.Where(x=>x.Name==name).ToArray();
            if(anchor.Count!=1 || matches.Length!=1)
            {
                refusals.Add(name+":RW_CURSOR_TARGET_OR_ARRAY_UNPROVEN");
                continue;
            }
            var method = matches[0];
            string old = source[(method.Open + 1)..(method.End - 1)];
            string target = isShape ? ShapeFinal : LabelFinal;
            string stock = isShape ? ShapeStock : LabelStock;

            // Prefer a behavior-preserving current ordered lookup over a
            // historical circular hint when the author exposes mutable IDs.
            var current = IndexedBound(old,name,source);
            if(current.Recognized)
            {
                indexed.Add(name);
                verified.Add(name);
                if(current.Changed is not null)
                    edits.Add(new(method.Open+1,method.End-1,current.Changed));
                continue;
            }
            bool complete = Shape(old)==Shape(target);
            if(!complete && Shape(old)!=Shape(stock))
            {
                refusals.Add(name+":RW_CURSOR_CUSTOM_SEARCH_UNPROVEN");
                continue;
            }
            // Field ownership is scoped to THIS independently admitted
            // operation. A failed sibling cannot introduce an orphan field.
            var declarations = Regex.Matches(classText,
                @"\b(?:private|protected|public)\s+let\s+"+
                field+@"\s*:\s*(?<type>\w+)\s*;");
            int fieldUses = SourceAdmission.ReadTokens(classText).Count(t=>t.Value==field);
            int ownedUses = SourceAdmission.ReadTokens(old).Count(t=>t.Value==field);
            if(declarations.Count>1 ||
                (declarations.Count==1 && declarations[0].Groups["type"].Value!="Int32") ||
                fieldUses != ownedUses+declarations.Count)
            {
                refusals.Add(name+":RW_CURSOR_FIELD_CONFLICT:"+field);
                continue;
            }
            if(declarations.Count==0) missing.Add(field);
            requiredFields.Add(field);
            verified.Add(name);
            if(complete) continue;
            var comments = Regex.Matches(old,@"//[^\r\n]*|/\*[\s\S]*?\*/")
                .Select(m=>m.Value).ToArray();
            string prefix = comments.Length==0?"":string.Join(nl+"    ",comments)+nl+"    ";
            string formatted = nl+"    "+prefix+
                target.Replace("\n",nl+"    ").TrimEnd()+nl+"  ";
            edits.Add(new(method.Open+1,method.End-1,formatted));
        }
        if(missing.Count>0)
        {
            // Anchor insertion to a proven array declaration in this class.
            // Every inserted field belongs to an admitted method above.
            var anchor = Regex.Match(classText,
                @"\bpublic\s+let\s+(?:shapes|labels)\s*:\s*array\s*<\s*ref\s*<\s*(?:RWShape|RWShapeLabel)\s*>\s*>\s*;");
            if(!anchor.Success) throw new InvalidDataException("RW_CURSOR_FIELD_ANCHOR");
            int at=scope.Value.Open+anchor.Index+anchor.Length;
            edits.Add(new(at,at,string.Concat(missing.Select(x=>nl+"  private let "+x+": Int32;"))));
        }
        if(edits.Count==0)
            return (refusals.Count>0?"REFUSED":"COMPLETE",
                refusals.Count>0?string.Join("; ",refusals):null,null);
        string updated=source;
        foreach(var e in edits.OrderByDescending(x=>x.Start))
            updated=updated[..e.Start]+e.Replacement+updated[e.End..];
        var after=Methods(updated);
        foreach(string name in verified)
        {
            var method=after.Single(x=>x.Name==name);
            string body=updated[(method.Open+1)..(method.End-1)];
            if(indexed.Contains(name))
            {
                var proof=IndexedBound(body,name,updated);
                if(!proof.Recognized || proof.Changed is not null)
                    throw new InvalidDataException("RW_CURSOR_INDEXED_POSTCONDITION:"+name);
            }
            else if(Shape(body)!=Shape(name=="FindShape"?ShapeFinal:LabelFinal))
                throw new InvalidDataException("RW_CURSOR_POSTCONDITION:"+name);
        }
        var postScope=WidgetScope(updated)??throw new InvalidDataException("RW_CURSOR_CLASS_POSTCONDITION");
        string postClass=updated[postScope.Open..postScope.End];
        foreach(string field in requiredFields)
            if(Regex.Matches(postClass,@"\b(?:private|protected|public)\s+let\s+"+
                field+@"\s*:\s*Int32\s*;").Count!=1)
                throw new InvalidDataException("RW_CURSOR_FIELD_POSTCONDITION:"+field);
        return ("APPLIED",refusals.Count>0?string.Join("; ",refusals):null,updated);
    }

    internal static Result Generate(string gameRoot, string outputRoot,
        string? basePreviewRoot = null)
    {
        string game = Path.GetFullPath(gameRoot);
        string output = Path.GetFullPath(outputRoot);
        string scripts = Path.Combine(game, "r6", "scripts");
        if (!Directory.Exists(scripts) || Directory.Exists(output) ||
            File.Exists(output) || Inside(output,game))
            throw new InvalidDataException("RW_CURSOR_OUTPUT_UNSAFE");
        if (basePreviewRoot is not null && (!Directory.Exists(basePreviewRoot) ||
            Inside(basePreviewRoot,game) || Inside(output,basePreviewRoot) ||
            Inside(basePreviewRoot,output)))
            throw new InvalidDataException("RW_CURSOR_OVERLAY_UNSAFE");
        var admission = new SourceAdmission(game);
        _ = admission.AuditAll();
        string sourceHash = admission.SourceStackSha256 ??
            throw new InvalidDataException("RW_CURSOR_SOURCE_HASH_MISSING");
        string owner = Path.Combine(scripts,"RedWindows");
        string status = "NOT_APPLICABLE";
        string? rel = null,changed = null, reason = null;
        if (Directory.Exists(owner))
        {
            var files = Directory.EnumerateFiles(owner,"*.reds",
                SearchOption.AllDirectories).Where(f =>
                    File.ReadAllText(f,Encoding.UTF8).Contains(
                        "class RWWidget",StringComparison.Ordinal)).ToArray();
            if (files.Length != 1)
            {
                status = "REFUSED";
                reason = "RW_CURSOR_WIDGET_OWNER_NOT_UNIQUE";
            }
            else
            {
                string file = files[0];
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint)!=0)
                    throw new InvalidDataException("RW_CURSOR_OWNER_LINK");
                rel = "r6/scripts/" +
                    Path.GetRelativePath(scripts,file).Replace('\\','/');
                string effective = File.ReadAllText(file,Encoding.UTF8);
                if (basePreviewRoot is not null)
                {
                    string previous = Path.GetFullPath(Path.Combine(
                        basePreviewRoot,
                        rel.Replace('/',Path.DirectorySeparatorChar)));
                    if (!Inside(previous,basePreviewRoot))
                        throw new InvalidDataException("RW_CURSOR_OVERLAY_ESCAPE");
                    if (File.Exists(previous))
                        effective = File.ReadAllText(previous,Encoding.UTF8);
                }
                var state = Rewrite(effective);
                status = state.Status; reason = state.Reason;
                changed = state.Changed;
            }
        }
        if (!string.Equals(sourceHash,admission.FingerprintCurrentSources(),
            StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("RW_CURSOR_SOURCE_CHANGED");
        Directory.CreateDirectory(output);
        if (changed is not null && rel is not null)
        {
            string file = Path.GetFullPath(Path.Combine(output,
                rel.Replace('/',Path.DirectorySeparatorChar)));
            if (!Inside(file,output) ||
                !file.EndsWith(".reds",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("RW_CURSOR_STAGE_PATH_UNSAFE");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file,changed,new UTF8Encoding(false));
        }
        var report = new Result(Rule,status,status=="APPLIED"?1:0,
            status=="COMPLETE"?1:0,rel,reason,true,false);
        File.WriteAllText(Path.Combine(output,"phase2-result.json"),
            JsonSerializer.Serialize(report,new JsonSerializerOptions{
                PropertyNamingPolicy=JsonNamingPolicy.CamelCase,
                WriteIndented=true
            }),new UTF8Encoding(false));
        return report;
    }
    private static bool Inside(string path,string root) =>
        Path.GetFullPath(path).StartsWith(
            Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) +
            Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
}
