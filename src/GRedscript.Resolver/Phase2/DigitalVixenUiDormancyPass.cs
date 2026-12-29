using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GRedscript.Resolver.Phase2;

/// <summary>
/// Port the game-tested historical DigitalVixenCore Pass 9 UI dormancy from
/// current post-generic source. BodyMap, ItemEditor and StatusWindow are
/// independently eligible and preserve original RedWindows callbacks.
/// StatusWindow retains pinned updates with the overlay closed.
/// </summary>
internal static class DigitalVixenUiDormancyPass
{
    internal const string Rule="DIGITAL_VIXEN_HISTORICAL_UI_DORMANCY_V1";
    internal sealed record Result(string RuleId,string Status,int AppliedEdits,
        int AlreadyComplete,string[] SourcePaths,string? Reason,
        bool SourceUnchanged,bool GameplayValidated);
    private sealed record Method(int Open,int Close);
    private sealed record Edit(int Start,int End,string Text);
    private sealed record Decision(string Status,string? Reason,string? Updated,
        int Applied,int Complete);

    private const string EditorPrelude = """
        let shouldUpdate: Bool = !this.initialized;
        let delay: Float = 2.0;
        let mgr: ref<RWManager> = RWManager.Get(this.gi);
        if this.initialized && IsDefined(mgr) && mgr.IsOverlay() {
          delay = 0.5;
          let win: ref<RWWindow> = mgr.FindWindow(n"DigitalVixenCore.ItemEditor");
          shouldUpdate = IsDefined(win) && win.IsRendered();
          if shouldUpdate { delay = 0.25; }
        }
        """;

    // Unlike the historical status loop, this preserves status updates
    // for a PINNED window while the overlay is closed. A normal hidden
    // status window still polls every two seconds.
    private const string StatusPrelude = """
        let shouldUpdate: Bool = !this.initialized;
        let delay: Float = 2.0;
        let mgr: ref<RWManager> = RWManager.Get(this.gi);
        if this.initialized && IsDefined(mgr) {
          if mgr.IsOverlay() { delay = 0.5; }
          let win: ref<RWWindow> = mgr.FindWindow(n"DigitalVixenCore.Status");
          shouldUpdate = IsDefined(win) && win.IsRendered();
          if shouldUpdate { delay = 0.25; }
        }
        """;

    // The older handwritten Pass 9 used overlay state alone. Recognize it
    // structurally, then upgrade only that guard to honor pinned status.
    private const string LegacyStatusPrelude = """
        let shouldUpdate: Bool = !this.initialized;
        let delay: Float = 2.0;
        let mgr: ref<RWManager> = RWManager.Get(this.gi);
        if this.initialized && IsDefined(mgr) && mgr.IsOverlay() {
          delay = 0.5;
          let win: ref<RWWindow> = mgr.FindWindow(n"DigitalVixenCore.Status");
          shouldUpdate = IsDefined(win) && win.IsRendered();
          if shouldUpdate { delay = 0.25; }
        }
        """;

    private const string BodyGate = """
        if !overlay && !cfgPinned {
          win.SetOverlayOnly(true);
          return false;
        }
        """;

    private static int Close(IReadOnlyList<SourceAdmission.Token> t,
        int start,string opening,string closing)
    {
        if(start<0 || start>=t.Count || t[start].Value!=opening)return -1;
        int depth=0;
        for(int i=start;i<t.Count;i++){
            if(t[i].Value==opening)depth++;
            else if(t[i].Value==closing && --depth==0)return i;
        }
        return -1;
    }

    private static Method? FindMethod(string source,string className,string name)
    {
        var t=SourceAdmission.ReadTokens(source);
        var classes=new List<(int Start,int End)>();
        for(int i=0;i+2<t.Count;i++){
            if(t[i].Value!="class" || t[i+1].Value!=className)continue;
            int open=i+2;
            while(open<t.Count && t[open].Value is not ("{" or ";"))open++;
            if(open>=t.Count || t[open].Value!="{")return null;
            int end=Close(t,open,"{","}");
            if(end<0)return null;
            classes.Add((t[open].End,t[end].Start));
        }
        if(classes.Count!=1)return null;
        Method? result=null;
        for(int i=0;i+2<t.Count;i++){
            if(t[i].Value!="func" || t[i+1].Value!=name ||
               t[i+2].Value!="(" ||
               t[i].Start<classes[0].Start ||
               t[i].Start>=classes[0].End)continue;
            int args=Close(t,i+2,"(",")");
            if(args<0)return null;
            int open=args+1;
            while(open<t.Count && t[open].Value is not ("{" or ";"))open++;
            if(open>=t.Count || t[open].Value!="{")return null;
            int end=Close(t,open,"{","}");
            if(end<0 || t[end].Start>classes[0].End || result is not null)
                return null;
            result=new(t[open].End,t[end].Start);
            i=end;
        }
        return result;
    }

    private static string Shape(string s)=>string.Join("\u001f",
        SourceAdmission.ReadTokens(s).Select(x=>x.Value));

    private static bool ContainsSequence(string body,string statement)
    {
        var ts=SourceAdmission.ReadTokens(body);
        var pattern=SourceAdmission.ReadTokens(statement);
        if(pattern.Count==0)return false;
        for(int i=0;i+pattern.Count<=ts.Count;i++){
            bool all=true;
            for(int j=0;j<pattern.Count;j++)
                if(ts[i+j].Value!=pattern[j].Value){all=false;break;}
            if(all)return true;
        }
        return false;
    }

    private static (int Start,int End)? FindTokenSpan(
        string body,string probe)
    {
        var tokens=SourceAdmission.ReadTokens(body);
        var pattern=SourceAdmission.ReadTokens(probe);
        for(int i=0;i+pattern.Count<=tokens.Count;i++)
        {
            bool same=true;
            for(int j=0;j<pattern.Count;j++)
                if(tokens[i+j].Value!=pattern[j].Value)
                {same=false;break;}
            if(same)return (tokens[i].Start,
                tokens[i+pattern.Count-1].End);
        }
        return null;
    }

    private static string Apply(string text,IEnumerable<Edit> edits)
    {
        foreach(var e in edits.OrderByDescending(x=>x.Start))
            text=text[..e.Start]+e.Text+text[e.End..];
        return text;
    }

    private static Decision Loop(string text,bool status)
    {
        string className=status?"DVCStatusWindowLoop":"DVCItemEditorLoop";
        string update=status?"DVCStatusWindow":"DVCItemEditor";
        var call=FindMethod(text,className,"Call");
        if(call is null || !Regex.IsMatch(text,
            @"\bclass\s+"+className+@"\s+extends\s+DelayCallback\b"))
            return new("REFUSED","DVC_UI_LOOP_OWNER_UNPROVEN",null,0,0);
        var cl=Regex.Match(text,@"\bclass\s+"+className+
            @"\s+extends\s+DelayCallback\s*\{");
        if(!cl.Success)return new("REFUSED","DVC_UI_LOOP_CLASS_UNPROVEN",
            null,0,0);
        string body=text[call.Open..call.Close];
        string newline=text.Contains("\r\n",StringComparison.Ordinal)?"\r\n":"\n";
        string prelude=status?StatusPrelude:EditorPrelude;
        var updates=Regex.Matches(body,@"\b"+update+
            @"\s*\.\s*Update\s*\(\s*this\s*\.\s*gi\s*\)\s*;");
        var conditional=Regex.Matches(body,
            @"\bif\s+shouldUpdate\s*\{\s*"+update+
            @"\s*\.\s*Update\s*\(\s*this\s*\.\s*gi\s*\)\s*;\s*\}");
        var schedule=Regex.Matches(body,
            @"\bGameInstance\s*\.\s*GetDelaySystem\s*\(\s*this\s*\.\s*gi\s*\)"+
            @"\s*\.\s*DelayCallback\s*\(\s*cb\s*,\s*(?<delay>0\.5|delay)\s*,\s*false\s*\)\s*;");
        var constructor=Regex.Matches(body,
            @"\blet\s+cb\s*:\s*ref\s*<\s*"+className+@"\s*>\s*=\s*new\s+"+
            className+@"\s*\(\s*\)\s*;");
        var carry=Regex.Matches(body,
            @"\bcb\s*\.\s*gi\s*=\s*this\s*\.\s*gi\s*;");
        var initialized=Regex.Matches(body,
            @"\bcb\s*\.\s*initialized\s*=\s*true\s*;");
        if(updates.Count!=1 || schedule.Count!=1 ||
            constructor.Count!=1 || carry.Count!=1 || initialized.Count>1 ||
            updates[0].Index>=constructor[0].Index ||
            constructor[0].Index>=carry[0].Index ||
            carry[0].Index>=schedule[0].Index)
            return new("REFUSED","DVC_UI_LOOP_CALLBACK_LIFECYCLE_CHANGED",
                null,0,0);
        string fieldPattern=@"\b(?:public|private|protected)\s+let\s+initialized\s*:\s*(?<type>\w+)\s*;";
        var field=Regex.Matches(text,fieldPattern);
        if(field.Count>1 ||
            (field.Count==1 && field[0].Groups["type"].Value!="Bool"))
            return new("REFUSED","DVC_UI_LOOP_INIT_FIELD_CONFLICT",null,0,0);
        bool hasPrelude=ContainsSequence(body,prelude);
        var legacy=status && !hasPrelude
            ? FindTokenSpan(body,LegacyStatusPrelude) : null;
        bool knownPrelude=hasPrelude || legacy is not null;
        bool preludeReference=Regex.IsMatch(body,
            @"\blet\s+shouldUpdate\s*:\s*Bool") ||
            Regex.IsMatch(body,@"\blet\s+delay\s*:\s*Float") ||
            Regex.IsMatch(body,@"\bshouldUpdate\s*=\s*IsDefined\s*\(\s*win");
        if(preludeReference && !knownPrelude)
            return new("REFUSED","DVC_UI_PARTIAL_CADENCE_CONTROL_FLOW_UNPROVEN",
                null,0,0);
        bool isConditional=conditional.Count==1;
        if(!isConditional && hasPrelude && Regex.IsMatch(body,
            @"\bif\s+shouldUpdate\s*\{"))
            return new("REFUSED","DVC_UI_UPDATE_BRANCH_CHANGED",null,0,0);
        if(schedule[0].Groups["delay"].Value=="delay" && !knownPrelude)
            return new("REFUSED","DVC_UI_DELAY_VARIABLE_UNPROVEN",null,0,0);
        if(initialized.Count==1 && 
           initialized[0].Index<carry[0].Index)
            return new("REFUSED","DVC_UI_INITIALIZED_BEFORE_GI",null,0,0);
        if(field.Count==0 &&
            SourceAdmission.ReadTokens(text).Any(t=>t.Value=="initialized"))
        {
            // Existing callbacks may already carry initialized uses.
            // An otherwise eligible known partial implementation is still
            // repairable when the only uses are inside the owned Call.
            string outside=text[..call.Open]+text[call.Close..];
            if(Regex.IsMatch(outside,@"\binitialized\b"))
                return new("REFUSED","DVC_UI_UNOWNED_INIT_STATE",null,0,0);
        }
        var edits=new List<Edit>();
        if(legacy is not null)
        {
            var span=legacy.Value;
            string replacement=newline+"    "+
                StatusPrelude.Replace("\n",newline+"    ").TrimEnd();
            edits.Add(new(call.Open+span.Start,call.Open+span.End,
                replacement));
        }
        if(field.Count==0){
            var gi=Regex.Match(text,@"\bpublic\s+let\s+gi\s*:\s*GameInstance\s*;");
            if(!gi.Success || gi.Index<cl.Index || gi.Index>call.Open)
                return new("REFUSED","DVC_UI_INIT_FIELD_ANCHOR_UNPROVEN",
                    null,0,0);
            edits.Add(new(gi.Index+gi.Length,gi.Index+gi.Length,
                newline+"  public let initialized: Bool;"));
        }
        if(!knownPrelude){
            string prefix=newline+"    "+
                prelude.Replace("\n",newline+"    ").TrimEnd()+newline+"    ";
            edits.Add(new(call.Open+updates[0].Index,
                call.Open+updates[0].Index,prefix));
        }
        if(!isConditional){
            string old=updates[0].Value;
            edits.Add(new(call.Open+updates[0].Index,
                call.Open+updates[0].Index+updates[0].Length,
                "if shouldUpdate {"+newline+"      "+old+newline+"    }"));
        }
        if(initialized.Count==0)
            edits.Add(new(call.Open+schedule[0].Index,
                call.Open+schedule[0].Index,
                "cb.initialized = true;"+newline+"    "));
        if(schedule[0].Groups["delay"].Value=="0.5"){
            var p=schedule[0].Groups["delay"];
            edits.Add(new(call.Open+p.Index,call.Open+p.Index+p.Length,
                "delay"));
        }
        if(edits.Count==0)return new("COMPLETE",null,null,0,1);
        // Multiple insertions at the same source index are composed
        // explicitly, so a fresh prelude never nests inside its new guard.
        if(!knownPrelude && !isConditional){
            edits.RemoveAll(x=>x.Start==call.Open+updates[0].Index &&
                x.End==x.Start);
            string old=updates[0].Value;
            string prefix=newline+"    "+
                prelude.Replace("\n",newline+"    ").TrimEnd()+newline+"    ";
            edits.RemoveAll(x=>x.Start==call.Open+updates[0].Index &&
                x.End==call.Open+updates[0].Index+updates[0].Length);
            edits.Add(new(call.Open+updates[0].Index,
                call.Open+updates[0].Index+updates[0].Length,
                prefix+"if shouldUpdate {"+newline+"      "+old+newline+"    }"));
        }
        string updated=Apply(text,edits);
        var next=LoopComplete(updated,status);
        if(!next)
            throw new InvalidDataException("DVC_UI_LOOP_POSTCONDITION:"+className);
        return new("APPLIED",null,updated,1,0);
    }

    private static bool LoopComplete(string source,bool status)
    {
        string cls=status?"DVCStatusWindowLoop":"DVCItemEditorLoop";
        string callee=status?"DVCStatusWindow":"DVCItemEditor";
        var m=FindMethod(source,cls,"Call");
        if(m is null)return false;
        string body=source[m.Open..m.Close];
        return Regex.IsMatch(source,@"\bpublic\s+let\s+initialized\s*:\s*Bool\s*;")
            && ContainsSequence(body,status?StatusPrelude:EditorPrelude)
            && Regex.IsMatch(body,@"\bif\s+shouldUpdate\s*\{\s*"+
                callee+@"\s*\.\s*Update\s*\(\s*this\s*\.\s*gi\s*\)\s*;\s*\}")
            && Regex.IsMatch(body,@"\bcb\s*\.\s*initialized\s*=\s*true\s*;")
            && Regex.IsMatch(body,@"\bDelayCallback\s*\(\s*cb\s*,\s*delay\s*,\s*false\s*\)");
    }

    private static Decision UpdateVisibility(string source,bool status)
    {
        string cls=status?"DVCStatusWindow":"DVCItemEditor";
        var m=FindMethod(source,cls,"Update");
        if(m is null)return new("REFUSED","DVC_UI_UPDATE_OWNER_UNPROVEN",null,0,0);
        string body=source[m.Open..m.Close];
        if(!Regex.IsMatch(body,
            @"\bRedWindowsAPI\s*\.\s*Window\s*\(\s*gi\s*,\s*n\s*""DigitalVixenCore\."+
            (status?"Status":"ItemEditor")+@"""") ||
            !Regex.IsMatch(body,@"\blet\s+win\s*:\s*ref\s*<\s*RWWindow\s*>") ||
            !body.Contains("win.SetOverlayOnly(",StringComparison.Ordinal))
            return new("REFUSED","DVC_UI_WINDOW_LIFECYCLE_UNPROVEN",null,0,0);
        var old=Regex.Matches(body,
            @"\bif\s*!\s*win\s*\.\s*IsVisible\s*\(\s*\)\s*\{\s*return\s*;\s*\}");
        var newer=Regex.Matches(body,
            @"\bif\s*!\s*win\s*\.\s*IsRendered\s*\(\s*\)\s*\{\s*return\s*;\s*\}");
        if(newer.Count==1 && old.Count==0)
            return new("COMPLETE",null,null,0,1);
        if(old.Count!=1 || newer.Count!=0)
            return new("REFUSED","DVC_UI_VISIBILITY_BRANCH_AMBIGUOUS",null,0,0);
        string edited=source[..(m.Open+old[0].Index)] +
            old[0].Value.Replace("IsVisible","IsRendered",StringComparison.Ordinal) +
            source[(m.Open+old[0].Index+old[0].Length)..];
        return new("APPLIED",null,edited,1,0);
    }

    // The shared lexer anonymizes literal values for generic scopes.
    // These UI identities and interpolation expressions are semantic proof,
    // so preserve their exact original token text here.
    private static string ExactToken(string source,SourceAdmission.Token token)=>
        token.Value=="<literal>"?source[token.Start..token.End]:token.Value;

    private static string ExactShape(string source)=>string.Join("\u001f",
        SourceAdmission.ReadTokens(source).Select(t=>ExactToken(source,t)));

    private static (int Start,int End)? ExactSpan(string body,string probe)
    {
        var tokens=SourceAdmission.ReadTokens(body);
        var pattern=SourceAdmission.ReadTokens(probe);
        (int Start,int End)? found=null;
        if(pattern.Count==0)return null;
        for(int i=0;i+pattern.Count<=tokens.Count;i++)
        {
            bool same=true;
            for(int j=0;j<pattern.Count;j++)
                if(ExactToken(body,tokens[i+j])!=ExactToken(probe,pattern[j]))
                {same=false;break;}
            if(!same)continue;
            if(found is not null)return null;
            found=(tokens[i].Start,tokens[i+pattern.Count-1].End);
        }
        return found;
    }
    private static bool ExactContains(string body,string probe)=>ExactSpan(body,probe) is not null;

    // Current BodyMap uses two distinct windows. Logical visibility of
    // HitIndicator owns HitFigure visibility, even with the overlay closed.
    // Never apply the historical single-window IsRendered/early-pin guard.
    private const string FigureLifecycle = """
        if !win.IsVisible() {
          fig.Hide();
          return false;
        }
        fig.Show();
        fig.SetOverlayOnly(!pinned || suppressed);
        if suppressed { return true; }
        """;
    private const string FigureDormant = """
        if !overlay && !pinned && !editing && !devToolsOff && !win.GCO_RcfHasPendingInput() {
          return false;
        }
        """;
    private const string CounterGate = "if overlay || win.GCO_RcfHasPendingInput() {";

    private static bool PendingInputAvailable(string path,string? preview)
    {
        if(!Directory.Exists(path))return false;
        foreach(var file in Directory.EnumerateFiles(path,"*.reds",SearchOption.AllDirectories))
        {
            string effective=preview is null?file:Path.Combine(preview,Path.GetRelativePath(path,file));
            string source=File.ReadAllText(File.Exists(effective)?effective:file,Encoding.UTF8);
            var method=FindMethod(source,"RWWindow","GCO_RcfHasPendingInput");
            if(method is not null && Shape(source[method.Open..method.Close])==Shape("""
                for widget in this.m_widgets {
                  if IsDefined(widget) && (widget.clicked ||
                      (widget.changed && !Equals(widget.kind, RWKind.TabBar))) {
                    return true;
                  }
                }
                return false;
                """))return true;
        }
        return false;
    }

    private static Decision CurrentBodyMap(string source,Method m,string body,bool pendingAvailable)
    {
        if(!pendingAvailable)
            return new("REFUSED","DVC_BODYMAP_REQUIRES_PROVEN_PENDING_INPUT",null,0,0);
        // Positive structural evidence for both windows and all state
        // predicates consumed by the new guard, not a version/hash match.
        string[] required = {
            "win.SetOverlayOnly(true);",
            "let fig: ref<RWWindow> = RedWindowsAPI.Window(gi, n\"DigitalVixenCore.HitFigure\",",
            "DVBodyMapWindow.SetupFigure(fig);",
            "let overlay: Bool = RedWindowsAPI.IsOverlay(gi);",
            "let cfgPinned: Bool = IsDefined(cfg) ? cfg.hitIndicatorPinned : false;",
            "let pinned: Bool = win.Checkbox(n\"hiPin\",",
            "let suppressed: Bool = !overlay && DVBodyMapWindow.HideRuleActive(gi, cfg, trk, layers, now);",
            "let devToolsOff: Bool = IsDefined(sys) && sys.DevToolsChanged(devTools) && !devTools;",
            "let editing: Bool = false;",
            "if devTools { editing = win.Checkbox(n\"hiEdit\",",
            "let artChanged: Bool = win.Changed(n\"hiArt\");",
            "if editing { DVBodyMapWindow.PlacePieces(fig, pieces, DVBodyMapWindow.UpdateEditor(gi, pieces, scale, female)); }",
            "else if win.Changed(n\"hiEdit\") || devToolsOff { DVBodyMapWindow.CloseEditor(gi); DVBodyMapWindow.PlacePieces(fig, pieces, scale); }",
            "DVBodyMapWindow.PaintPiece(fig, pieces[n].part, pieces[n].region,"
        };
        if(required.Any(x=>!ExactContains(body,x)))
            return new("REFUSED","DVC_BODYMAP_DUAL_WINDOW_FLOW_UNPROVEN",null,0,0);
        var lifecycle=ExactSpan(body,FigureLifecycle);
        if(lifecycle is null)
            return new("REFUSED","DVC_BODYMAP_FIGURE_LIFECYCLE_UNPROVEN",null,0,0);
        var edits=new List<Edit>();
        int complete=0;
        var refusals=new List<string>();
        string nl=source.Contains("\r\n",StringComparison.Ordinal)?"\r\n":"\n";
        // Keep the author's logical close, Show/overlay-only updates,
        // hide-rule polling and visible editor, including last-click input.
        // Dormant unpinned figure can skip all expensive layout/paint work.
        if(ExactContains(body,FigureDormant))
        {
            if(!ExactContains(body,FigureLifecycle+"\n"+FigureDormant))
                return new("REFUSED","DVC_BODYMAP_EXISTING_FIGURE_GATE_ORDER",null,0,0);
            complete++;
        }
        else if(ExactContains(body,"win.GCO_RcfHasPendingInput()") &&
                !ExactContains(body,CounterGate))
            return new("REFUSED","DVC_BODYMAP_UNKNOWN_PENDING_INPUT_FLOW",null,0,0);
        else
        {
            // The new gate must be directly before the original figure layout.
            if(!ExactContains(body,FigureLifecycle+"\nlet rows: Int32 = DVBodyMapWindow.FigureRowsAt(figScale);"))
                return new("REFUSED","DVC_BODYMAP_FIGURE_LAYOUT_ANCHOR_UNPROVEN",null,0,0);
            int at=lifecycle.Value.End;
            string tail=body[at..];
            var calls=new HashSet<string>(StringComparer.Ordinal)
            {
                "FigureRowsAt","PlaceFigure","IsFemale","LayoutFor","BaseScale",
                "Shapes","SetSpan","Changed","IsDefined","GenderChanged",
                "ClearShapes","ShapeCount","ArraySize","SetShapeImage","AtlasRef",
                "SetShapeBorder","HDRColor","PlacePieces","UpdateEditor","CloseEditor",
                "PaintPiece","MarkFor","Heat","if","while"
            };
            var locals=new HashSet<string>(StringComparer.Ordinal)
            {
                "rows","female","pieces","scale","artChanged","genderChanged",
                "firstBuild","b","n"
            };
            var tokens=SourceAdmission.ReadTokens(tail);
            bool unsafeTail=false;
            for(int i=0;i<tokens.Count-1;i++)
            {
                if(tokens[i+1].Value=="(" && Regex.IsMatch(tokens[i].Value,@"^\w+$") &&
                    !calls.Contains(tokens[i].Value))unsafeTail=true;
                if(tokens[i].Value=="return" && tokens[i+1].Value!="true")unsafeTail=true;
                // All writes in the proven tail are declarations and the
                // two loop counters. Reject external/custom field writes.
                if(tokens[i].Value=="=" &&
                    (i+1>=tokens.Count || tokens[i+1].Value!="=") &&
                    (i==0 || tokens[i-1].Value is not ("=" or "!" or "<" or ">")))
                {
                    bool declaration=false;
                    for(int j=i-1;j>=0 && tokens[j].Value is not (";" or "{" or "}");j--)
                        if(tokens[j].Value=="let"){declaration=true;break;}
                    if(!declaration && !(i>=2 && tokens[i-1].Value=="+" &&
                        tokens[i-2].Value is "b" or "n"))unsafeTail=true;
                }
                if(tokens[i].Value=="let" && !locals.Contains(tokens[i+1].Value))unsafeTail=true;
            }
            if(unsafeTail)refusals.Add("DVC_BODYMAP_FIGURE_CUSTOM_WORK_UNPROVEN");
            else edits.Add(new(at,at,nl+"    "+FigureDormant.Replace("\n",nl+"    ").TrimEnd()));
        }

        // The entire counter section is UI-only apart from ResetCounters.
        // Keep reset consumption even if the overlay closes just before the
        // next delayed callback. Never skip newly introduced custom work.
        var start=ExactSpan(body,"win.Separator(n\"hiSep\");");
        var end=ExactSpan(body,"if win.Button(n\"hiReset\", \"Reset hit counters\") { if IsDefined(trk) { trk.ResetCounters(); } }");
        if(start is null || end is null || start.Value.Start>=end.Value.End ||
            end.Value.End>=lifecycle.Value.Start)
            refusals.Add("DVC_BODYMAP_COUNTER_SECTION_UNPROVEN");
        else
        {
            string counter=body[start.Value.Start..end.Value.End];
            // Only admit the six known display rows, their colour updates,
            // the two totals and the author's reset handler. Build the
            // token contract without embedding whole mod source.
            var expected=new StringBuilder("win.Separator(n\"hiSep\");");
            var ids=new[]{"Head","Torso","ArmL","ArmR","LegL","LegR"};
            var labels=new[]{"Head   ","Torso  ","Arm L  ","Arm R  ","Leg L  ","Leg R  "};
            for(int i=0;i<ids.Length;i++)
            {
                if(i==1 || i==3 || i==5)expected.Append("win.SameLine();");
                expected.Append("win.Text(n\"hi"+ids[i]+"\", s\""+labels[i]+
                    "x\\(DVBodyMapWindow.HitCount(trk, "+i+"))\");");
            }
            for(int i=0;i<ids.Length;i++)
                expected.Append("win.SetWidgetColor(n\"hi"+ids[i]+
                    "\", RWPart.Text, DVBodyMapWindow.CountColor(trk, "+i+", now));");
            expected.Append("win.Separator(n\"hiSep2\");let shots: Int32 = 0;"+
                "if IsDefined(trk) { shots = trk.GetShots(); }let landed: Int32 = "+
                string.Join(" + ",Enumerable.Range(0,6).Select(i=>"DVBodyMapWindow.HitCount(trk, "+i+")"))+
                ";win.Text(n\"hiShots\", s\"Shots at you:  \\(shots)\");"+
                "win.Text(n\"hiLanded\", s\"Hits landed:   \\(landed)\");"+
                "if win.Button(n\"hiReset\", \"Reset hit counters\") { if IsDefined(trk) { trk.ResetCounters(); } }");
            if(ExactShape(counter)!=ExactShape(expected.ToString()))
                refusals.Add("DVC_BODYMAP_COUNTER_CONTENT_CHANGED");
            else if(ExactContains(body,CounterGate))
            {
                if(!ExactContains(body,CounterGate+counter+"}"+FigureLifecycle))
                    refusals.Add("DVC_BODYMAP_COUNTER_GATE_ORDER_UNPROVEN");
                else complete++;
            }
            else if(!ExactContains(body,counter+FigureLifecycle))
                refusals.Add("DVC_BODYMAP_COUNTER_LAYOUT_ANCHOR_UNPROVEN");
            else
            {
                edits.Add(new(start.Value.Start,start.Value.Start,CounterGate+nl+"    "));
                edits.Add(new(end.Value.End,end.Value.End,nl+"    }"));
            }
        }
        if(edits.Count==0)
            return new(refusals.Count==0?"COMPLETE":"REFUSED",
                refusals.Count==0?null:string.Join(";",refusals),null,0,complete);
        var updated=source[..m.Open]+Apply(body,edits)+source[m.Close..];
        return new("APPLIED",refusals.Count==0?null:string.Join(";",refusals),
            updated,edits.Count==3?2:1,complete);
    }

    private static Decision BodyMap(string source,bool pendingAvailable)
    {
        var m=FindMethod(source,"DVBodyMapWindow","Update");
        if(m is null)return new("REFUSED","DVC_BODYMAP_UPDATE_MISSING",null,0,0);
        string body=source[m.Open..m.Close];
        if(body.Contains("DigitalVixenCore.HitFigure",StringComparison.Ordinal))
            return CurrentBodyMap(source,m,body,pendingAvailable);
        if(!Regex.IsMatch(body,
            @"\bRedWindowsAPI\s*\.\s*Window\s*\(\s*gi\s*,\s*n\s*""DigitalVixenCore\.HitIndicator""") ||
            !body.Contains("HideRuleActive(",StringComparison.Ordinal) ||
            !body.Contains("hitIndicatorPinned",StringComparison.Ordinal) ||
            !body.Contains("win.SetOverlayOnly(",StringComparison.Ordinal))
            return new("REFUSED","DVC_BODYMAP_HIT_LIFECYCLE_UNPROVEN",null,0,0);
        int applied=0,complete=0;
        var refusals=new List<string>();
        string nl=source.Contains("\r\n",StringComparison.Ordinal)?"\r\n":"\n";
        var overlay=Regex.Match(body,
            @"\blet\s+overlay\s*:\s*Bool\s*=\s*RedWindowsAPI\s*\.\s*IsOverlay\s*\(\s*gi\s*\)\s*;");
        var pin=Regex.Matches(body,
            @"\blet\s+cfgPinned\s*:\s*Bool\s*=\s*IsDefined\s*\(\s*cfg\s*\)\s*\?\s*cfg\s*\.\s*hitIndicatorPinned\s*:\s*false\s*;");
        var gate=Regex.Match(body,
            @"\bif\s*!\s*overlay\s*&&\s*!\s*cfgPinned\s*\{\s*win\s*\.\s*SetOverlayOnly\s*\(\s*true\s*\)\s*;\s*return\s+false\s*;\s*\}");
        var style=Regex.Match(body,
            @"\blet\s+clean\s*:\s*Bool\s*=");
        var checks=Regex.Match(body,
            @"\bwin\s*\.\s*Checkbox\s*\(\s*n\s*""hiPin""");
        if(!overlay.Success || pin.Count!=1 || !style.Success ||
            !checks.Success || overlay.Index>=checks.Index)
            return new("REFUSED","DVC_BODYMAP_PIN_FLOW_UNPROVEN",null,0,0);
        if(!gate.Success){
            if(pin[0].Index>=checks.Index ||
                gate.Success || body.Contains("if !overlay && !cfgPinned",
                    StringComparison.Ordinal))
                refusals.Add("DVC_BODYMAP_GATE_CUSTOM_FLOW_UNPROVEN");
            else{
                // Relocate the existing pin read ahead of style changes,
                // then insert the tested early exit before widget work.
                int at=overlay.Index+overlay.Length;
                string prefix=nl+"    "+pin[0].Value+nl+"    "+
                    BodyGate.Replace("\n",nl+"    ").TrimEnd();
                if(pin[0].Index>at){
                    body=body[..pin[0].Index]+body[(pin[0].Index+pin[0].Length)..];
                    body=body[..at]+prefix+body[at..];
                }else{
                    body=body[..(pin[0].Index+pin[0].Length)]+
                        nl+"    "+BodyGate.Replace("\n",nl+"    ").TrimEnd()+
                        body[(pin[0].Index+pin[0].Length)..];
                }
                applied++;
            }
        }else{
            if(pin[0].Index>gate.Index || gate.Index>style.Index)
                refusals.Add("DVC_BODYMAP_EXISTING_GATE_ORDER_UNPROVEN");
            else complete++;
        }
        var supOld=Regex.Matches(body,
            @"\bif\s+suppressed\s*\{\s*return\s+win\s*\.\s*IsVisible\s*\(\s*\)\s*;\s*\}");
        var supNew=Regex.Matches(body,
            @"\bif\s+suppressed\s*\{\s*return\s+win\s*\.\s*IsRendered\s*\(\s*\)\s*;\s*\}");
        if(supOld.Count==1 && supNew.Count==0){
            var old=supOld[0];body=body[..old.Index]+
                old.Value.Replace("IsVisible","IsRendered",StringComparison.Ordinal)+
                body[(old.Index+old.Length)..];
            applied++;
        }else if(supNew.Count==1 && supOld.Count==0)complete++;
        else refusals.Add("DVC_BODYMAP_SUPPRESSED_RETURN_UNPROVEN");

        var visOld=Regex.Matches(body,
            @"\bif\s*!\s*win\s*\.\s*IsVisible\s*\(\s*\)\s*\{\s*return\s+false\s*;\s*\}");
        var visNew=Regex.Matches(body,
            @"\bif\s*!\s*win\s*\.\s*IsRendered\s*\(\s*\)\s*\{\s*return\s+false\s*;\s*\}");
        if(visOld.Count==1 && visNew.Count==0){
            var old=visOld[0];body=body[..old.Index]+
                old.Value.Replace("IsVisible","IsRendered",StringComparison.Ordinal)+
                body[(old.Index+old.Length)..];
            applied++;
        }else if(visNew.Count==1 && visOld.Count==0)complete++;
        else refusals.Add("DVC_BODYMAP_RENDER_VISIBILITY_UNPROVEN");
        if(applied==0)
            return new(refusals.Count>0?"REFUSED":"COMPLETE",
                refusals.Count>0?string.Join(";",refusals):null,null,0,complete);
        string rewritten=source[..m.Open]+body+source[m.Close..];
        return new("APPLIED",refusals.Count>0?string.Join(";",refusals):null,
            rewritten,applied,complete);
    }

    private static Decision TransformFile(string source,string kind,bool pendingAvailable)
    {
        if(kind=="BodyMap")return BodyMap(source,pendingAvailable);
        bool status=kind=="Status";
        var loop=Loop(source,status);
        string next=loop.Updated??source;
        var visibility=UpdateVisibility(next,status);
        var refusals=new List<string>();
        if(loop.Reason is not null)refusals.Add("loop:"+loop.Reason);
        if(visibility.Reason is not null)refusals.Add("visibility:"+visibility.Reason);
        int applied=loop.Applied+visibility.Applied;
        int complete=loop.Complete+visibility.Complete;
        return new(applied>0?"APPLIED":
            refusals.Count>0?"REFUSED":"COMPLETE",
            refusals.Count>0?string.Join(";",refusals):null,
            applied>0?(visibility.Updated??next):null,applied,complete);
    }

    internal static Result Generate(string gameRoot,string outputRoot,
        string? basePreviewRoot=null)
    {
        string game=Path.GetFullPath(gameRoot);
        string output=Path.GetFullPath(outputRoot);
        string scripts=Path.Combine(game,"r6","scripts");
        if(!Directory.Exists(scripts) ||
           Directory.Exists(output) || File.Exists(output) ||
           Inside(output,game))
            throw new InvalidDataException("DVC_UI_OUTPUT_UNSAFE");
        if(basePreviewRoot is not null &&
           (!Directory.Exists(basePreviewRoot) ||
            Inside(basePreviewRoot,game) ||
            Inside(output,basePreviewRoot) ||
            Inside(basePreviewRoot,output)))
            throw new InvalidDataException("DVC_UI_OVERLAY_UNSAFE");
        var admission=new SourceAdmission(game);
        _=admission.AuditAll();
        string originalFingerprint=admission.SourceStackSha256 ??
            throw new InvalidDataException("DVC_UI_HASH_MISSING");
        string owner=Path.Combine(scripts,"DigitalVixenCore");
        var staged=new Dictionary<string,string>(
            StringComparer.OrdinalIgnoreCase);
        var refusals=new List<string>();
        int applied=0,complete=0;
        string status="NOT_APPLICABLE";
        if(Directory.Exists(owner))
        {
            string redWindows=Path.Combine(scripts,"RedWindows");
            bool renderAvailable=Directory.Exists(redWindows) &&
                Directory.EnumerateFiles(redWindows,"*.reds",
                    SearchOption.AllDirectories).Any(f=>Regex.IsMatch(
                        File.ReadAllText(f,Encoding.UTF8),
                        @"\bfunc\s+IsRendered\s*\(\s*\)\s*->\s*Bool\b"));
            if(!renderAvailable && basePreviewRoot is not null)
            {
                string priorRw=Path.Combine(basePreviewRoot,
                    "r6","scripts","RedWindows");
                renderAvailable=Directory.Exists(priorRw) &&
                    Directory.EnumerateFiles(priorRw,"*.reds",
                        SearchOption.AllDirectories).Any(f=>Regex.IsMatch(
                            File.ReadAllText(f,Encoding.UTF8),
                            @"\bfunc\s+IsRendered\s*\(\s*\)\s*->\s*Bool\b"));
            }
            bool pendingAvailable=PendingInputAvailable(redWindows,
                basePreviewRoot is null?null:Path.Combine(basePreviewRoot,"r6","scripts","RedWindows"));
            if(!renderAvailable)
            {
                status="REFUSED";
                refusals.Add("DVC_UI_REQUIRES_REDWINDOWS_ISRENDERED");
            }
            else
            {
                var definitions=new[]
                {
                    (Kind:"BodyMap",Class:"DVBodyMapWindow"),
                    (Kind:"ItemEditor",Class:"DVCItemEditorLoop"),
                    (Kind:"Status",Class:"DVCStatusWindowLoop")
                };
                var files=Directory.EnumerateFiles(owner,"*.reds",
                    SearchOption.AllDirectories).ToArray();
                foreach(var def in definitions)
                {
                    var matches=files.Where(f=>Regex.IsMatch(
                        File.ReadAllText(f,Encoding.UTF8),
                        @"\bclass\s+"+def.Class+@"\b")).ToArray();
                    if(matches.Length!=1)
                    {
                        refusals.Add(def.Kind+":DVC_UI_OWNER_MISSING_OR_AMBIGUOUS");
                        continue;
                    }
                    string file=matches[0];
                    if((File.GetAttributes(file)&
                        FileAttributes.ReparsePoint)!=0)
                        throw new InvalidDataException("DVC_UI_LINKED_SOURCE");
                    string rel="r6/scripts/"+
                        Path.GetRelativePath(scripts,file).Replace('\\','/');
                    string effective=File.ReadAllText(file,Encoding.UTF8);
                    if(basePreviewRoot is not null)
                    {
                        string prior=Path.GetFullPath(Path.Combine(
                            basePreviewRoot,
                            rel.Replace('/',Path.DirectorySeparatorChar)));
                        if(!Inside(prior,basePreviewRoot))
                            throw new InvalidDataException("DVC_UI_OVERLAY_ESCAPE");
                        if(File.Exists(prior))
                            effective=File.ReadAllText(prior,Encoding.UTF8);
                    }
                    var decision=TransformFile(effective,def.Kind,pendingAvailable);
                    applied+=decision.Applied;
                    complete+=decision.Complete;
                    if(decision.Reason is not null)
                        refusals.Add(def.Kind+":"+decision.Reason);
                    if(decision.Updated is not null)
                    {
                        if(!rel.StartsWith("r6/scripts/DigitalVixenCore/",
                                StringComparison.Ordinal) ||
                            staged.ContainsKey(rel))
                            throw new InvalidDataException(
                                "DVC_UI_DUPLICATE_OWNER_FILE");
                        staged.Add(rel,decision.Updated);
                    }
                }
                status=applied>0?"APPLIED":
                    refusals.Count>0?"REFUSED":"COMPLETE";
            }
        }
        if(!string.Equals(originalFingerprint,
            admission.FingerprintCurrentSources(),
            StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("DVC_UI_SOURCE_CHANGED");
        Directory.CreateDirectory(output);
        foreach(var file in staged)
        {
            string dest=Path.GetFullPath(Path.Combine(output,
                file.Key.Replace('/',Path.DirectorySeparatorChar)));
            if(!Inside(dest,output) || !dest.EndsWith(".reds",
                StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("DVC_UI_STAGE_PATH_UNSAFE");
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.WriteAllText(dest,file.Value,new UTF8Encoding(false));
        }
        var report=new Result(Rule,status,applied,complete,
            staged.Keys.Order(StringComparer.Ordinal).ToArray(),
            refusals.Count>0?string.Join("; ",refusals):null,true,false);
        File.WriteAllText(Path.Combine(output,"phase2-result.json"),
            JsonSerializer.Serialize(report,new JsonSerializerOptions{
                PropertyNamingPolicy=JsonNamingPolicy.CamelCase,
                WriteIndented=true
            }),new UTF8Encoding(false));
        return report;
    }

    private static bool Inside(string child,string root)=>
        Path.GetFullPath(child).StartsWith(
            Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+
            Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
}

