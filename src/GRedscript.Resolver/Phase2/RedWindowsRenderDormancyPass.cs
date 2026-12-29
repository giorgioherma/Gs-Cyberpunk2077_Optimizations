using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GRedscript.Resolver.Phase2;

/// <summary>
/// RedWindows historical Pass 9 background-producer dormancy.
/// IsVisible retains logical open state; IsRendered mirrors actual
/// RefreshVisibility conditions. Builder, Logs and RCF panel polling may
/// sleep while overlay-only windows cannot render; pending RCF input stays live. When m_mgr is absent,
/// honor overlayOnly (historical reference erroneously returned true).
/// </summary>
internal static class RedWindowsRenderDormancyPass
{
    internal const string Rule = "REDWINDOWS_RENDER_AWARE_DORMANCY_V1";
    internal sealed record Result(string RuleId, string Status, int AppliedEdits,
        int AlreadyComplete, string[] SourcePaths, string? Reason,
        bool SourceUnchanged, bool GameplayValidated);
    private sealed record Method(int Start, int Open, int End, string Name);
    private sealed record Edit(int Start, int End, string Text);

    private const string Canonical = """
        public func IsRendered() -> Bool {
          if !this.visible { return false; }
          if !IsDefined(this.m_mgr) { return !this.overlayOnly; }
          let overlay: Bool = this.m_mgr.IsOverlay();
          let allowed: Bool = !overlay || this.m_mgr.SoloAllows(this);
          return (!this.overlayOnly || overlay) && allowed;
        }
        """;
    private const string Historical = """
        public func IsRendered() -> Bool {
          if !this.visible { return false; }
          if !IsDefined(this.m_mgr) { return true; }
          let overlay: Bool = this.m_mgr.IsOverlay();
          let allowed: Bool = !overlay || this.m_mgr.SoloAllows(this);
          return (!this.overlayOnly || overlay) && allowed;
        }
        """;
    private static string Shape(string s) =>
        string.Join("|", SourceAdmission.ReadTokens(s).Select(t => t.Value));

    private static int Close(IReadOnlyList<SourceAdmission.Token> t,
        int first, string open = "{", string close = "}")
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
    private static IReadOnlyList<Method> Methods(string source, string name)
    {
        var t = SourceAdmission.ReadTokens(source);
        var matches = new List<Method>();
        for (int i = 0; i + 2 < t.Count; i++)
        {
            if (t[i].Value != "func" || t[i + 1].Value != name ||
                t[i + 2].Value != "(") continue;
            int args = Close(t, i + 2, "(", ")");
            if (args < 0) continue;
            int open = args + 1;
            while (open < t.Count && t[open].Value is not ("{" or ";"))
                open++;
            if (open >= t.Count || t[open].Value != "{") continue;
            int end = Close(t, open);
            if (end < 0) continue;
            matches.Add(new(t[i].Start, t[open].Start, t[end].End,name));
            i = end;
        }
        return matches;
    }

    private static (string Status, string? Reason, string? Changed)
        Window(string source)
    {
        if (!Regex.IsMatch(source, @"\bclass\s+RWWindow\s*\{") ||
            Methods(source, "RefreshVisibility").Count != 1)
            return ("REFUSED", "RW_RENDER_WINDOW_OWNER_UNPROVEN", null);
        var refresh = Methods(source,"RefreshVisibility")[0];
        string refreshBody = source[(refresh.Open + 1)..(refresh.End - 1)];
        bool baseLogic = Regex.IsMatch(refreshBody,
            @"\blet\s+overlay\s*:\s*Bool\s*=\s*IsDefined\s*\(\s*this\s*\.\s*m_mgr\s*\)\s*&&\s*this\s*\.\s*m_mgr\s*\.\s*IsOverlay\s*\(\s*\)\s*;") &&
            Regex.IsMatch(refreshBody,
            @"\blet\s+allowed\s*:\s*Bool\s*=\s*!\s*overlay\s*\|\|\s*this\s*\.\s*m_mgr\s*\.\s*SoloAllows\s*\(\s*this\s*\)\s*;") &&
            Regex.IsMatch(refreshBody,
            @"this\s*\.\s*m_canvas\s*\.\s*SetVisible\s*\(\s*this\s*\.\s*visible\s*&&\s*\(\s*!\s*this\s*\.\s*overlayOnly\s*\|\|\s*overlay\s*\)\s*&&\s*allowed\s*\)");
        bool delegated = Regex.IsMatch(refreshBody,
            @"this\s*\.\s*m_canvas\s*\.\s*SetVisible\s*\(\s*this\s*\.\s*IsRendered\s*\(\s*\)\s*\)");
        if (!baseLogic && !delegated)
            return ("REFUSED", "RW_RENDER_EFFECTIVE_VISIBILITY_UNPROVEN", null);

        var visible = Methods(source,"IsVisible");
        if (visible.Count != 1 ||
            !Regex.IsMatch(source[visible[0].Start..visible[0].End],
                @"\breturn\s+this\s*\.\s*visible\s*;"))
            return ("REFUSED", "RW_RENDER_LOGICAL_VISIBILITY_UNPROVEN", null);
        var rendered = Methods(source,"IsRendered");
        if (rendered.Count > 1)
            return ("REFUSED", "RW_RENDER_DUPLICATE_HELPER", null);
        if (rendered.Count == 1)
        {
            var method=rendered[0];
            string own = source[method.Start..method.End];
            if (Shape(own) == Shape(Canonical[Canonical.IndexOf("func IsRendered", StringComparison.Ordinal)..]))
                return ("COMPLETE", null, null);
            if (Shape(own) != Shape(Historical[Historical.IndexOf("func IsRendered", StringComparison.Ordinal)..]))
                return ("REFUSED", "RW_RENDER_EXISTING_HELPER_INCOMPATIBLE", null);
            // Fix the historical no-manager overlay-only visibility edge,
            // without modifying the current UI lifecycle.
            var legacy = Regex.Match(own,
                @"\bif\s+!\s*IsDefined\s*\(\s*this\s*\.\s*m_mgr\s*\)\s*\{\s*return\s+true\s*;");
            if (!legacy.Success)
                return ("REFUSED", "RW_RENDER_MANAGER_FALLBACK_UNPROVEN", null);
            int at = own.IndexOf("return true;", legacy.Index,
                StringComparison.Ordinal);
            if (at < 0 || at >= legacy.Index + legacy.Length)
                return ("REFUSED", "RW_RENDER_MANAGER_FALLBACK_AMBIGUOUS", null);
            return ("APPLIED", null,
                source[..(method.Start + at)] +
                "return !this.overlayOnly;" +
                source[(method.Start + at + "return true;".Length)..]);
        }
        string nl = source.Contains("\r\n", StringComparison.Ordinal) ?
            "\r\n" : "\n";
        string helper = nl + nl + "  " +
            Canonical.Replace("\n", nl + "  ").TrimEnd();
        return ("APPLIED", null,
            source[..visible[0].End] + helper +
            source[visible[0].End..]);
    }

    private static (string Status, string? Reason, string? Changed)
        Builder(string source)
    {
        if (!Regex.IsMatch(source,
                @"\bclass\s+RWBuilderApp\s+extends\s+ScriptableSystem\s*\{"))
            return ("REFUSED", "RW_RENDER_BUILDER_OWNER_UNPROVEN",null);
        var methods = Methods(source,"OnTick");
        if (methods.Count != 1)
            return ("REFUSED","RW_RENDER_BUILDER_TICK_UNPROVEN",null);
        var method = methods[0];
        string body = source[(method.Open + 1)..(method.End - 1)];
        if (!body.Contains("this.UpdateBuilder(builder)",StringComparison.Ordinal) ||
            !body.Contains("this.UpdateGallery(gallery)",StringComparison.Ordinal) ||
            !body.Contains("this.ScheduleTick(0.1)",StringComparison.Ordinal) ||
            !body.Contains("this.ScheduleTick(1.0)",StringComparison.Ordinal))
            return ("REFUSED","RW_RENDER_BUILDER_CADENCE_UNPROVEN",null);
        var edits = new List<Edit>();
        foreach (string name in new[] { "builder", "gallery" })
        {
            string cap = name == "builder" ? "builderUp" : "galleryUp";
            var predicate = Regex.Matches(body,
                @"\blet\s+" + cap + @"\s*:\s*Bool\s*=\s*IsDefined\s*" +
                @"\(\s*" + name + @"\s*\)\s*&&\s*" + name +
                @"\s*\.\s*(?<method>IsVisible|IsRendered)\s*\(\s*\)\s*;");
            if (predicate.Count != 1)
                return ("REFUSED","RW_RENDER_BUILDER_GUARD_UNPROVEN:"+cap,null);
            string existing = predicate[0].Groups["method"].Value;
            if (existing == "IsVisible")
            {
                var at=predicate[0].Groups["method"];
                edits.Add(new(method.Open + 1 + at.Index,
                    method.Open + 1 + at.Index + at.Length,
                    "IsRendered"));
            }
        }
        if (edits.Count == 0) return ("COMPLETE",null,null);
        string updated=source;
        foreach (var e in edits.OrderByDescending(e=>e.Start))
            updated=updated[..e.Start]+e.Text+updated[e.End..];
        return ("APPLIED",null,updated);
    }

    private static (string Status, string? Reason, string? Changed)
        Logs(string source)
    {
        if (!Regex.IsMatch(source,
                @"\bclass\s+RWLogsApp\s+extends\s+ScriptableSystem\s*\{"))
            return ("REFUSED","RW_RENDER_LOGS_OWNER_UNPROVEN",null);
        var methods=Methods(source,"OnTick");
        if (methods.Count != 1)
            return ("REFUSED","RW_RENDER_LOGS_TICK_UNPROVEN",null);
        var method=methods[0];
        string body=source[(method.Open+1)..(method.End-1)];
        if (!body.Contains("RedLogger.Available()",StringComparison.Ordinal) ||
            !body.Contains("this.Schedule(delay)",StringComparison.Ordinal) ||
            !body.Contains("this.PollLive()",StringComparison.Ordinal))
            return ("REFUSED","RW_RENDER_LOGS_CADENCE_UNPROVEN",null);
        var guard=Regex.Matches(body,
            @"\bif\s+win\s*\.\s*(?<method>IsVisible|IsRendered)\s*\(\s*\)\s*&&\s*RedLogger\s*\.\s*Available\s*\(\s*\)\s*\{");
        if (guard.Count != 1)
            return ("REFUSED","RW_RENDER_LOGS_GUARD_UNPROVEN",null);
        var m=guard[0].Groups["method"];
        if (m.Value=="IsRendered")return ("COMPLETE",null,null);
        int at=method.Open+1+m.Index;
        return ("APPLIED",null,source[..at]+"IsRendered"+source[(at+m.Length)..]);
    }

    // RCF consumes input asynchronously in its render loop. Even if the
    // overlay closes between ticks, preserve queued actions. TabBar.changed
    // is a sticky navigation flag (its getter returns the live tab index);
    // it does not represent a pending provider setting/button action.
    private const string PendingInput = """
        public func GCO_RcfHasPendingInput() -> Bool {
          for widget in this.m_widgets {
            if IsDefined(widget) && (widget.clicked ||
                (widget.changed && !Equals(widget.kind, RWKind.TabBar))) {
              return true;
            }
          }
          return false;
        }
        """;
    private const string PanelPrefix = """
        func Update(gi: GameInstance, mgr: ref<RWManager>, modId: String, windowId: CName, title: String) -> Void {
          let win: ref<RWWindow> = mgr.Window(windowId, title);
          if !IsDefined(win) { return; }
          win.SetOverlayOnly(true);
          win.minW = 680.0;
          if win.w < win.minW {
            win.w = 800.0;
            win.ApplyGeometry();
          }
          if !win.IsVisible() { return; }
        """;
    private const string PanelGuard =
        "if !win.IsRendered() && !win.GCO_RcfHasPendingInput() { return; }";
    private const string PanelRegistry =
        "let entry: ref<DVRCF_RegistryEntry> = DVRCF_Registry.Get(gi).GetEntry(modId);";

    // RedWindows 3.x adds a schema-signature driven layout rebuild. It is
    // UI-local but must execute unchanged on every admitted panel refresh.
    private const string RcfLayoutRebuild = """
        if !Equals(sig, win.layoutSig) {
          if StrLen(win.layoutSig) > 0 {
            let scroll: Int32 = win.scrollRow;
            win.Reset();
            win.scrollRow = scroll;
            mgr.EnsureBuilt(win);
          }
          win.layoutSig = sig;
        }
        """;
    private static bool RcfCallsProven(string body, bool row)
    {
        // Only the observed/known UI and schema operations are admitted.
        // Unknown new/custom calls may have non-render side effects.
        var calls = new HashSet<string>(StringComparer.Ordinal)
        {
            "if","while","for","switch","IsDefined","Equals","ArraySize",
            "ArrayPush","StrLen","StringToName","NameToString","ToString",
            "Get","GetEntry","BuildSchema","Text","TabBar","Header",
            "SectionEnd","Loc","RenderRow","Window","SetOverlayOnly",
            "ApplyGeometry","IsVisible","IsRendered","GCO_RcfHasPendingInput","EnumInt"
        };
        if (row)
            calls.UnionWith(new[] { "GetBool","GetInt","GetFloat","SetBool",
                "SetInt","SetFloat","OnButton","Checkbox","Changed",
                "SetBoolValue","SliderI","SliderF","SetValueF","Combo",
                "SetComboIndex","KeyBind","Button","SameLine","Separator","Tip",
                "RoundMath","Clamp","AbsF","GCO_RcfSyncRenderedSlider" });
        var tokens=SourceAdmission.ReadTokens(body);
        if (!row && (tokens.Any(t=>t.Value=="Reset") || tokens.Any(t=>t.Value=="EnsureBuilt")))
        {
            if (tokens.Count(t=>t.Value=="Reset")!=1 ||
                tokens.Count(t=>t.Value=="EnsureBuilt")!=1 ||
                !Shape(body).Contains(Shape(RcfLayoutRebuild), StringComparison.Ordinal))
                return false;
            calls.Add("Reset");
            calls.Add("EnsureBuilt");
        }
        var inputBlocks=new List<(int Start,int End)>();
        if (row)
            for (int i=0;i+4<tokens.Count;i++)
            {
                if (tokens[i].Value!="if" || tokens[i+1].Value!="win" ||
                    tokens[i+2].Value!="." || tokens[i+3].Value is not ("Changed" or "Button") ||
                    tokens[i+4].Value!="(") continue;
                int close=Close(tokens,i+4,"(",")");
                if (close<0 || close+1>=tokens.Count || tokens[close+1].Value!="{") continue;
                int end=Close(tokens,close+1);
                if (end>=0) inputBlocks.Add((close+1,end));
            }
        for (int i=0;i+1<tokens.Count;i++)
        {
            string name=tokens[i].Value;
            if (tokens[i+1].Value!="(" || name.Length==0 ||
                !(char.IsLetter(name[0]) || name[0]=='_')) continue;
            if (!calls.Contains(name)) return false;
            if (row && name is ("SetBool" or "SetInt" or "SetFloat" or "OnButton") &&
                !inputBlocks.Any(x=>i>x.Start && i<x.End))
                return false;
        }
        return true;
    }

    private static (string Status, string? Reason, string? Changed)
        RcfPanel(string source)
    {
        if (!Regex.IsMatch(source, @"\bclass\s+RWRcfPanel\s*\{"))
            return ("REFUSED", "RW_RENDER_RCF_OWNER_UNPROVEN", null);
        var methods = Methods(source, "Update");
        var rows = Methods(source, "RenderRow");
        if (methods.Count != 1 || rows.Count != 1)
            return ("REFUSED", "RW_RENDER_RCF_METHOD_UNPROVEN", null);
        var method = methods[0];
        string own = source[method.Start..method.End];
        string shape = Shape(own);
        string prefix = Shape(PanelPrefix);
        string registry = Shape(PanelRegistry);
        string guard = Shape(PanelGuard);
        bool applied = shape.StartsWith(prefix + "|" + guard + "|" + registry + "|",
            StringComparison.Ordinal);
        bool stock = shape.StartsWith(prefix + "|" + registry + "|",
            StringComparison.Ordinal);
        // Keep creation, overlay-only mode, geometry and logical close
        // gate BEFORE the new guard, and schema acquisition AFTER it.
        // Tab selection is UI-local; do not admit a panel with a custom
        // direct change/button consumer in Update or TabBar in RenderRow.
        string rowShape = Shape(source[rows[0].Start..rows[0].End]);
        if ((!stock && !applied) ||
            !shape.Contains(Shape("entry.provider.BuildSchema()"), StringComparison.Ordinal) ||
            !shape.Contains(Shape("RWRcfPanel.RenderRow("), StringComparison.Ordinal) ||
            !shape.Contains(Shape("win.SectionEnd();"), StringComparison.Ordinal) ||
            shape.Contains(Shape("win.Changed("), StringComparison.Ordinal) ||
            shape.Contains(Shape("win.Button("), StringComparison.Ordinal) ||
            rowShape.Contains(Shape("win.TabBar("), StringComparison.Ordinal) ||
            rowShape.Contains(Shape("win.Changed(n"), StringComparison.Ordinal) ||
            !RcfCallsProven(source[(method.Open+1)..(method.End-1)], false) ||
            !RcfCallsProven(source[(rows[0].Open+1)..(rows[0].End-1)], true))
            return ("REFUSED", "RW_RENDER_RCF_UPDATE_CONTRACT_UNPROVEN", null);
        if (applied) return ("COMPLETE", null, null);
        if (shape.Contains(Shape("win.GCO_RcfHasPendingInput()"), StringComparison.Ordinal))
            return ("REFUSED", "RW_RENDER_RCF_EXISTING_GUARD_INCOMPATIBLE", null);
        var tokens = SourceAdmission.ReadTokens(own);
        int prefixCount = SourceAdmission.ReadTokens(PanelPrefix).Count;
        int at = method.Start + tokens[prefixCount - 1].End;
        string nl = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        return ("APPLIED", null, source[..at] + nl + "    " + PanelGuard + source[at..]);
    }

    private static (string Status, string? Reason, string? Changed)
        RcfPendingInput(string source)
    {
        var rendered = Methods(source, "IsRendered");
        var changed = Methods(source, "Changed");
        var button = Methods(source, "Button");
        var tab = Methods(source, "TabBar");
        if (rendered.Count != 1 || changed.Count != 1 || button.Count != 1 ||
            tab.Count != 1 ||
            !Shape(source).Contains(Shape("private let m_widgets: array<ref<RWWidget>>;"),
                StringComparison.Ordinal))
            return ("REFUSED", "RW_RENDER_RCF_WIDGET_INPUT_UNPROVEN", null);
        string changedShape = Shape(source[changed[0].Start..changed[0].End]);
        string buttonShape = Shape(source[button[0].Start..button[0].End]);
        string tabShape = Shape(source[tab[0].Start..tab[0].End]);
        if (!changedShape.Contains(Shape("let was: Bool = widget.changed; widget.changed = false; return was;"),
                StringComparison.Ordinal) ||
            !buttonShape.Contains(Shape("let was: Bool = widget.clicked; widget.clicked = false; return was;"),
                StringComparison.Ordinal) ||
            !tabShape.Contains(Shape("return widget.intValue;"), StringComparison.Ordinal) ||
            tabShape.Contains(Shape("widget.changed"), StringComparison.Ordinal))
            return ("REFUSED", "RW_RENDER_RCF_WIDGET_CONSUMPTION_UNPROVEN", null);
        var helpers = Methods(source, "GCO_RcfHasPendingInput");
        if (helpers.Count > 1)
            return ("REFUSED", "RW_RENDER_RCF_DUPLICATE_PENDING_HELPER", null);
        if (helpers.Count == 1)
            return Shape(source[helpers[0].Start..helpers[0].End]) ==
                Shape(PendingInput[PendingInput.IndexOf("func GCO_RcfHasPendingInput", StringComparison.Ordinal)..])
                ? ("COMPLETE", null, null)
                : ("REFUSED", "RW_RENDER_RCF_PENDING_HELPER_INCOMPATIBLE", null);
        string nl = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        int at = rendered[0].End;
        return ("APPLIED", null, source[..at] + nl + nl + "  " +
            PendingInput.Replace("\n", nl + "  ").TrimEnd() + source[at..]);
    }

    // SliderF/SliderI already draw the slider before returning. Within
    // RCF's proven read -> Changed -> sync sequence a second draw is
    // redundant when the *snapped* value is unchanged. Do NOT change
    // SetValueF globally: RWManager.DragSlider assigns widget.floatValue
    // before calling that setter, and relies on its unconditional draw.
    private const string RcfSliderInt = """
        let curI: Int32 = DVRCF.GetInt(gi, modId, row.key);
        let vi: Int32 = win.SliderI(id, row.label, Cast<Int32>(row.minValue),
          Cast<Int32>(row.maxValue), curI, Cast<Int32>(row.stepValue));
        if win.Changed(id) {
          DVRCF.SetInt(gi, modId, row.key, vi);
        } else {
          win.SetValueF(id, Cast<Float>(curI));
        }
        """;
    private const string RcfSliderFloat = """
        let curF: Float = DVRCF.GetFloat(gi, modId, row.key);
        let vf: Float = win.SliderF(id, row.label, row.minValue, row.maxValue, curF, row.stepValue);
        if win.Changed(id) {
          DVRCF.SetFloat(gi, modId, row.key, vf);
        } else {
          win.SetValueF(id, curF);
        }
        """;
    private const string RcfSyncName="GCO_RcfSyncRenderedSlider";
    private const string RcfSyncHelper = """
        public func GCO_RcfSyncRenderedSlider(id: CName, value: Float) -> Void {
          let widget: ref<RWWidget> = this.Find(id);
          if IsDefined(widget) {
            let previous: Float = widget.floatValue;
            widget.floatValue = widget.Snap(value);
            if previous != widget.floatValue || widget.floatValue == 0.0 {
              this.UpdateSliderVisual(widget);
            }
          }
        }
        """;
    private const string SetterBody = """
        let widget: ref<RWWidget> = this.Find(id);
        if IsDefined(widget) {
          widget.floatValue = widget.Snap(value);
          this.UpdateSliderVisual(widget);
        }
        """;

    private static (string Status, string? Reason, string? Changed)
        RcfSliderPanel(string source)
    {
        var methods=Methods(source,"RenderRow");
        if (methods.Count!=1) return ("REFUSED","RW_RCF_SLIDER_ROW_UNPROVEN",null);
        var method=methods[0];
        string body=source[(method.Open+1)..(method.End-1)];
        var t=SourceAdmission.ReadTokens(body);
        if (!t.Any(x=>x.Value is "SliderF" or "SliderI" or "SetValueF" or RcfSyncName))
            return ("NOT_APPLICABLE",null,null);
        var edits=new List<Edit>();
        foreach (string stock in new[]{RcfSliderInt,RcfSliderFloat})
        {
            var stockTokens=SourceAdmission.ReadTokens(stock).Select(x=>x.Value).ToArray();
            int setter=Array.IndexOf(stockTokens,"SetValueF");
            if (setter<0) throw new InvalidDataException("RW_RCF_SLIDER_STOCK_INTERNAL");
            var matches=new List<int>();
            for (int i=0;i+stockTokens.Length<=t.Count;i++)
            {
                bool match=true;
                for (int j=0;j<stockTokens.Length;j++)
                {
                    if (j==setter && t[i+j].Value==RcfSyncName) continue;
                    if (t[i+j].Value!=stockTokens[j]) { match=false; break; }
                }
                if (match) matches.Add(i+setter);
            }
            if (matches.Count!=1)
                return ("REFUSED","RW_RCF_SLIDER_PAIR_UNPROVEN",null);
            var token=t[matches[0]];
            if (token.Value=="SetValueF")
                edits.Add(new(method.Open+1+token.Start,method.Open+1+token.End,RcfSyncName));
        }
        if (t.Count(x=>x.Value==RcfSyncName)>2 ||
            t.Count(x=>x.Value=="SetValueF" || x.Value==RcfSyncName)!=2)
            return ("REFUSED","RW_RCF_SLIDER_CUSTOM_SETTER_UNPROVEN",null);
        if (edits.Count==0) return ("COMPLETE",null,null);
        string changed=source;
        foreach (var e in edits.OrderByDescending(x=>x.Start))
            changed=changed[..e.Start]+e.Text+changed[e.End..];
        return ("APPLIED",null,changed);
    }

    private const string SliderVisualBody = """
        if !Equals(widget.kind, RWKind.SliderF) && !Equals(widget.kind, RWKind.SliderI) { return; }
        let cw: Float = widget.cellW > 0.0 ? widget.cellW : this.w - 2.0 * this.Pad();
        let trackX: Float = cw * 0.5;
        let trackW: Float = cw * 0.5 - 10.0;
        if IsDefined(widget.text) {
          let maxChars: Int32 = Cast<Int32>((trackX - 100.0 * this.UIScale()) / (11.0 * this.UIScale()));
          if maxChars > 4 && StrLen(widget.label) > maxChars {
            widget.text.SetText(StrLeft(widget.label, maxChars - 2) + "...");
          } else {
            widget.text.SetText(widget.label);
          }
        }
        if ArraySize(widget.extraTexts) > 0 && IsDefined(widget.extraTexts[0]) {
          widget.extraTexts[0].SetText(Equals(widget.kind, RWKind.SliderI) || widget.stepValue >= 1.0
            ? s"\(RoundMath(widget.floatValue))" : FloatToStringPrec(widget.floatValue, widget.Decimals()));
          widget.extraTexts[0].SetMargin(inkMargin(trackX - 8.0, 0.0, 0.0, 0.0));
        }
        if IsDefined(widget.fill) {
          widget.fill.SetMargin(inkMargin(trackX, 0.0, 0.0, 0.0));
          widget.fill.SetSize(trackW, 8.0 * this.UIScale());
        }
        if IsDefined(widget.knob) {
          widget.knob.SetMargin(inkMargin(trackX + widget.SliderT() * trackW, 0.0, 0.0, 0.0));
        }
        """;
    private const string ChangedBody = """
        let widget: ref<RWWidget> = this.Find(id);
        if !IsDefined(widget) { return false; }
        let was: Bool = widget.changed;
        widget.changed = false;
        return was;
        """;

    private static (string Status, string? Reason, string? Changed)
        RcfSliderWindow(string source)
    {
        var setter=Methods(source,"SetValueF");
        var visual=Methods(source,"UpdateSliderVisual");
        var changed=Methods(source,"Changed");
        if (setter.Count!=1 || visual.Count!=1 || changed.Count!=1 ||
            Shape(source[(setter[0].Open+1)..(setter[0].End-1)])!=Shape(SetterBody) ||
            Shape(source[(visual[0].Open+1)..(visual[0].End-1)])!=Shape(SliderVisualBody) ||
            Shape(source[(changed[0].Open+1)..(changed[0].End-1)])!=Shape(ChangedBody))
            return ("REFUSED","RW_RCF_SLIDER_SETTER_FLOW_UNPROVEN",null);
        foreach (string name in new[]{"SliderI","SliderF"})
        {
            var m=Methods(source,name);
            if (m.Count!=1) return ("REFUSED","RW_RCF_SLIDER_GETTER_UNPROVEN:"+name,null);
            string body=Shape(source[(m[0].Open+1)..(m[0].End-1)]);
            string tail=name=="SliderI" ?
                "this.UpdateSliderVisual(widget); return RoundMath(widget.floatValue);" :
                "this.UpdateSliderVisual(widget); return widget.floatValue;";
            if (!body.StartsWith(Shape("let widget: ref<RWWidget> = this.Find(id);")+"|",
                    StringComparison.Ordinal) ||
                !body.Contains(Shape("this.Ensure(id, RWKind."+name+")"),StringComparison.Ordinal) ||
                !body.EndsWith(Shape(tail),StringComparison.Ordinal))
                return ("REFUSED","RW_RCF_SLIDER_GETTER_DRAW_UNPROVEN:"+name,null);
        }
        var helpers=Methods(source,RcfSyncName);
        if (helpers.Count>1) return ("REFUSED","RW_RCF_SLIDER_HELPER_DUPLICATE",null);
        if (helpers.Count==1)
            return Shape(source[helpers[0].Start..helpers[0].End])==
                Shape(RcfSyncHelper[RcfSyncHelper.IndexOf("func "+RcfSyncName,StringComparison.Ordinal)..])
                ? ("COMPLETE",null,null)
                : ("REFUSED","RW_RCF_SLIDER_HELPER_CONFLICT",null);
        string nl=source.Contains("\r\n",StringComparison.Ordinal)?"\r\n":"\n";
        int at=setter[0].End;
        return ("APPLIED",null,source[..at]+nl+nl+"  "+
            RcfSyncHelper.Replace("\n",nl+"  ").TrimEnd()+source[at..]);
    }

    internal static Result Generate(string gameRoot,string outputRoot,
        string? basePreviewRoot=null)
    {
        string game=Path.GetFullPath(gameRoot);
        string output=Path.GetFullPath(outputRoot);
        string scripts=Path.Combine(game,"r6","scripts");
        if (!Directory.Exists(scripts) || Directory.Exists(output) ||
            File.Exists(output) || Inside(output,game))
            throw new InvalidDataException("RW_RENDER_OUTPUT_UNSAFE");
        if (basePreviewRoot is not null && (!Directory.Exists(basePreviewRoot) ||
            Inside(basePreviewRoot,game) || Inside(output,basePreviewRoot) ||
            Inside(basePreviewRoot,output)))
            throw new InvalidDataException("RW_RENDER_OVERLAY_UNSAFE");
        var admission=new SourceAdmission(game);
        _=admission.AuditAll();
        string hash=admission.SourceStackSha256 ??
            throw new InvalidDataException("RW_RENDER_SOURCE_HASH_MISSING");
        string owner=Path.Combine(scripts,"RedWindows");
        var changed=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var refusals=new List<string>();
        string status="NOT_APPLICABLE";
        if (Directory.Exists(owner))
        {
            var definitions=new[]
            {
                (Kind:"Window", Class:"RWWindow",
                    Pattern:@"\bclass\s+RWWindow\s*\{"),
                (Kind:"Builder", Class:"RWBuilderApp",
                    Pattern:@"\bclass\s+RWBuilderApp\s+extends\s+ScriptableSystem\s*\{"),
                (Kind:"Logs", Class:"RWLogsApp",
                    Pattern:@"\bclass\s+RWLogsApp\s+extends\s+ScriptableSystem\s*\{"),
                (Kind:"RcfPanel", Class:"RWRcfPanel",
                    Pattern:@"\bclass\s+RWRcfPanel\s*\{")
            };
            var candidates=new Dictionary<string,string>(
                StringComparer.Ordinal);
            var sourcePaths=Directory.EnumerateFiles(owner,"*.reds",
                SearchOption.AllDirectories).ToArray();
            foreach (var item in definitions)
            {
                string[] matching=sourcePaths.Where(f=>Regex.IsMatch(
                    File.ReadAllText(f,Encoding.UTF8),item.Pattern)).ToArray();
                if (matching.Length==0 && item.Kind=="RcfPanel")
                    continue; // Older RedWindows releases may lack RCF support.
                if (matching.Length!=1)
                    refusals.Add("RW_RENDER_OWNER_NOT_UNIQUE:"+item.Kind);
                else candidates.Add(item.Kind,matching[0]);
            }
            if (candidates.TryGetValue("Window",out var windowFile))
            {
                string Effective(string full)
                {
                    string rel="r6/scripts/"+Path.GetRelativePath(scripts,full)
                        .Replace('\\','/');
                    string current=File.ReadAllText(full,Encoding.UTF8);
                    if (basePreviewRoot is not null)
                    {
                        string previous=Path.GetFullPath(Path.Combine(
                            basePreviewRoot,
                            rel.Replace('/',Path.DirectorySeparatorChar)));
                        if (!Inside(previous,basePreviewRoot))
                            throw new InvalidDataException(
                                "RW_RENDER_PREVIEW_PATH_ESCAPE");
                        if (File.Exists(previous))
                            current=File.ReadAllText(previous,Encoding.UTF8);
                    }
                    return current;
                }
                string windowSource=Effective(windowFile);
                var windowState=Window(windowSource);
                if (windowState.Status=="REFUSED")
                {
                    refusals.Add(windowState.Reason ?? "RW_RENDER_WINDOW_UNPROVEN");
                    status="REFUSED";
                }
                else
                {
                    var accepted=new List<(string Full,string Content)>();
                    if (windowState.Changed is not null)
                        accepted.Add((windowFile,windowState.Changed));
                    foreach (string consumer in new[] { "Builder","Logs" })
                    {
                        if (!candidates.TryGetValue(consumer,out string? file))
                            continue;
                        string current=Effective(file);
                        var result=consumer=="Builder" ?
                            Builder(current): Logs(current);
                        if (result.Status=="REFUSED")
                            refusals.Add(result.Reason ??
                                "RW_RENDER_CONSUMER_UNPROVEN:"+consumer);
                        else if (result.Changed is not null)
                            accepted.Add((file,result.Changed));
                    }
                    // RCF is an optional additional consumer. Admit the guard
                    // and its pending-input dependency atomically.
                    if (candidates.TryGetValue("RcfPanel", out var panelFile))
                    {
                        var panelState=RcfPanel(Effective(panelFile));
                        if (panelState.Status=="REFUSED")
                            refusals.Add(panelState.Reason ?? "RW_RENDER_RCF_SOURCE_UNPROVEN");
                        else
                        {
                            var pending=RcfPendingInput(windowState.Changed ?? windowSource);
                            if (pending.Status=="REFUSED")
                                refusals.Add(pending.Reason ?? "RW_RENDER_RCF_INPUT_UNPROVEN");
                            else
                            {
                                string currentWindow=pending.Changed ?? windowState.Changed ?? windowSource;
                                string originalPanel=Effective(panelFile);
                                string currentPanel=panelState.Changed ?? originalPanel;
                                var slider=RcfSliderPanel(currentPanel);
                                if (slider.Status=="REFUSED")
                                    refusals.Add(slider.Reason ?? "RW_RCF_SLIDER_PANEL_UNPROVEN");
                                else if (slider.Status!="NOT_APPLICABLE")
                                {
                                    var helper=RcfSliderWindow(currentWindow);
                                    if (helper.Status=="REFUSED")
                                        refusals.Add(helper.Reason ?? "RW_RCF_SLIDER_WINDOW_UNPROVEN");
                                    else
                                    {
                                        currentPanel=slider.Changed ?? currentPanel;
                                        currentWindow=helper.Changed ?? currentWindow;
                                    }
                                }
                                if (!string.Equals(currentWindow,windowSource,StringComparison.Ordinal))
                                {
                                    accepted.RemoveAll(x=>x.Full==windowFile);
                                    accepted.Add((windowFile,currentWindow));
                                }
                                if (!string.Equals(currentPanel,originalPanel,StringComparison.Ordinal))
                                    accepted.Add((panelFile,currentPanel));
                            }
                        }
                    }
                    // Do not insert a helper with no provable caller.
                    if (accepted.Count>0 && candidates.Count>=2)
                    {
                        foreach (var item in accepted)
                        {
                            string rel="r6/scripts/"+
                                Path.GetRelativePath(scripts,item.Full)
                                    .Replace('\\','/');
                            if (!rel.StartsWith("r6/scripts/RedWindows/",
                                    StringComparison.Ordinal) ||
                                changed.ContainsKey(rel))
                                throw new InvalidDataException(
                                    "RW_RENDER_DUPLICATE_OWNER_OUTPUT");
                            changed.Add(rel,item.Content);
                        }
                    }
                    status=changed.Count>0?"APPLIED":
                        refusals.Count>0?"REFUSED":"COMPLETE";
                }
            }
            else status="REFUSED";
        }
        if (!string.Equals(hash,admission.FingerprintCurrentSources(),
            StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("RW_RENDER_SOURCE_CHANGED");
        Directory.CreateDirectory(output);
        foreach (var pair in changed)
        {
            string path=Path.GetFullPath(Path.Combine(output,
                pair.Key.Replace('/',Path.DirectorySeparatorChar)));
            if (!Inside(path,output) ||
                !path.EndsWith(".reds",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("RW_RENDER_OUTPUT_PATH_UNSAFE");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path,pair.Value,new UTF8Encoding(false));
        }
        var report=new Result(Rule,status,
            status=="APPLIED"?1:0,status=="COMPLETE"?1:0,
            changed.Keys.Order(StringComparer.Ordinal).ToArray(),
            refusals.Count>0?string.Join(";",refusals):null,true,false);
        File.WriteAllText(Path.Combine(output,"phase2-result.json"),
            JsonSerializer.Serialize(report,new JsonSerializerOptions{
                PropertyNamingPolicy=JsonNamingPolicy.CamelCase,
                WriteIndented=true
            }),new UTF8Encoding(false));
        return report;
    }
    private static bool Inside(string path,string root) =>
        Path.GetFullPath(path).StartsWith(
            Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+
            Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
}
