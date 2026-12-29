"""RedWindows historical Pass 9 dormancy: effective overlay visibility."""
import json
from pathlib import Path
import subprocess
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[2]
DLL=ROOT/"src/GRedscript.Resolver/bin/Release/net10.0/GRedscript.Resolver.dll"
WINDOW="""module RedWindows
public class RWWindow {
  private let m_canvas: wref<inkCanvas>;
  private let m_mgr: wref<RWManager>;
  private let m_widgets: array<ref<RWWidget>>;
  public func Changed(id: CName) -> Bool {
    let widget: ref<RWWidget> = this.Find(id);
    if !IsDefined(widget) { return false; }
    let was: Bool = widget.changed;
    widget.changed = false;
    return was;
  }
  public func Button(id: CName, label: String) -> Bool {
    let widget: ref<RWWidget> = this.Find(id);
    let was: Bool = widget.clicked;
    widget.clicked = false;
    return was;
  }
  public func TabBar(id: CName, labels: array<String>) -> Int32 {
    let widget: ref<RWWidget> = this.Find(id);
    return widget.intValue;
  }
  public let visible: Bool = true;
  public let overlayOnly: Bool;
  public func RefreshVisibility() -> Void {
    if !IsDefined(this.m_canvas) { return; }
    let overlay: Bool = IsDefined(this.m_mgr) && this.m_mgr.IsOverlay();
    let allowed: Bool = !overlay || this.m_mgr.SoloAllows(this);
    this.m_canvas.SetVisible(this.visible && (!this.overlayOnly || overlay) && allowed);
  }
  public func IsVisible() -> Bool { return this.visible; }
}
"""
BUILDER="""module RedWindows
public class RWBuilderApp extends ScriptableSystem {
  public func OnTick() -> Void {
    let builder: ref<RWWindow> = this.BuilderWindow();
    let gallery: ref<RWWindow> = this.GalleryWindow();
    let builderUp: Bool = IsDefined(builder) && builder.IsVisible();
    let galleryUp: Bool = IsDefined(gallery) && gallery.IsVisible();
    if !builderUp && !galleryUp {
      this.ScheduleTick(1.0);
      return;
    }
    if builderUp { this.UpdateBuilder(builder); }
    if galleryUp { this.UpdateGallery(gallery); }
    this.ScheduleTick(0.1);
  }
}
"""
LOGS="""module RedWindows
public class RWLogsApp extends ScriptableSystem {
  public func OnTick() -> Void {
    let win: ref<RWWindow> = this.Manager().FindWindow(n"RedWindows.Logs");
    let delay: Float = 1.0;
    if win.IsVisible() && RedLogger.Available() {
      this.PollLive();
    }
    this.Schedule(delay);
  }
}
"""


PANEL="""module RedWindows
public class RWRcfPanel {
  public static func Update(gi: GameInstance, mgr: ref<RWManager>, modId: String, windowId: CName, title: String) -> Void {
    let win: ref<RWWindow> = mgr.Window(windowId, title);
    if !IsDefined(win) { return; }
    win.SetOverlayOnly(true);
    win.minW = 680.0;
    if win.w < win.minW {
      win.w = 800.0;
      win.ApplyGeometry();
    }
    if !win.IsVisible() { return; }

    let entry: ref<DVRCF_RegistryEntry> = DVRCF_Registry.Get(gi).GetEntry(modId);
    if !IsDefined(entry) { return; }
    let schema: ref<DVRCF_Schema> = entry.provider.BuildSchema();
    if !IsDefined(schema) { return; }
    RWRcfPanel.RenderRow(gi, win, modId, entry, schema.tabs[0].sections[0].rows[0], n"row");
    win.SectionEnd();
  }
  private static func RenderRow(gi: GameInstance, win: ref<RWWindow>, modId: String,
    entry: ref<DVRCF_RegistryEntry>, row: ref<DVRCF_Row>, id: CName) -> Void {
    let cur: Bool = DVRCF.GetBool(gi, modId, row.key);
    let v: Bool = win.Checkbox(id, row.label, cur);
    if win.Changed(id) { DVRCF.SetBool(gi, modId, row.key, v); }
  }
}
"""
PANEL_PATH = "RedWindows/RW_RcfPanel.reds"
WINDOW_PATH = "RedWindows/RW_Window.reds"
GUARD = "if !win.IsRendered() && !win.GCO_RcfHasPendingInput() { return; }"


class RedWindowsRenderDormancyTests(unittest.TestCase):
    def setUp(self):
        tmp=tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root=Path(tmp.name)
        self.n=0

    def generate(self, files):
        self.n+=1
        game=self.root/f"game{self.n}"
        scripts=game/"r6/scripts"
        scripts.mkdir(parents=True,exist_ok=True)
        for name,source in files.items():
            dest=scripts/name
            dest.parent.mkdir(parents=True,exist_ok=True)
            dest.write_text(source,encoding="utf8")
        out=self.root/f"out{self.n}"
        proc=subprocess.run(
            ["dotnet",str(DLL),"phase2-redwindows-render",
             "--game",str(game),"--out",str(out)],
            capture_output=True,text=True,timeout=90)
        self.assertEqual(proc.returncode,0,proc.stdout+proc.stderr)
        report=json.loads((out/"phase2-result.json").read_text("utf8"))
        result={}
        for path in (out/"r6/scripts").rglob("*.reds") if (
                out/"r6/scripts").exists() else []:
            result[path.relative_to(out/"r6/scripts").as_posix()]=path.read_text("utf8")
        for name,source in files.items():
            self.assertEqual((scripts/name).read_text("utf8"),source)
        return report,result

    @staticmethod
    def stock():
        return {
            "RedWindows/RW_Window.reds":WINDOW,
            "RedWindows/RW_Builder.reds":BUILDER,
            "RedWindows/RW_Logs.reds":LOGS
        }

    def test_three_source_states_and_repeat_no_changes(self):
        report,out=self.generate(self.stock())
        self.assertEqual(report["status"],"APPLIED",report)
        self.assertEqual(len(report["sourcePaths"]),3)
        window=out["RedWindows/RW_Window.reds"]
        self.assertIn("if !IsDefined(this.m_mgr) { return !this.overlayOnly; }",window)
        self.assertIn("public func IsVisible() -> Bool { return this.visible; }",window)
        self.assertIn("SetVisible(this.visible && (!this.overlayOnly || overlay) && allowed)",window)
        builder=out["RedWindows/RW_Builder.reds"]
        self.assertEqual(builder.count("IsRendered();"),2)
        self.assertIn("this.ScheduleTick(1.0);",builder)
        self.assertIn("this.ScheduleTick(0.1);",builder)
        logs=out["RedWindows/RW_Logs.reds"]
        self.assertIn("if win.IsRendered() && RedLogger.Available()",logs)
        self.assertIn("this.Schedule(delay);",logs)
        complete,nochange=self.generate(out)
        self.assertEqual(complete["status"],"COMPLETE",complete)
        self.assertEqual(nochange,{})

    def test_partial_only_missing_consumer_is_generated(self):
        _,complete=self.generate(self.stock())
        part=dict(complete)
        part["RedWindows/RW_Logs.reds"]=LOGS
        result,out=self.generate(part)
        self.assertEqual(result["status"],"APPLIED",result)
        self.assertEqual(list(out),["RedWindows/RW_Logs.reds"])

    def test_historical_no_manager_case_corrected(self):
        _,complete=self.generate(self.stock())
        part=dict(complete)
        part["RedWindows/RW_Window.reds"]=part[
            "RedWindows/RW_Window.reds"].replace(
            "return !this.overlayOnly;", "return true;")
        result,out=self.generate(part)
        self.assertEqual(result["status"],"APPLIED",result)
        self.assertEqual(list(out),["RedWindows/RW_Window.reds"])
        self.assertIn("return !this.overlayOnly;",out["RedWindows/RW_Window.reds"])

    def test_custom_builder_only_refused_independently(self):
        part=self.stock()
        part["RedWindows/RW_Builder.reds"]=part[
            "RedWindows/RW_Builder.reds"].replace(
            "builder.IsVisible()", "builder.CustomVisible()")
        state,out=self.generate(part)
        self.assertEqual(state["status"],"APPLIED",state)
        self.assertIn("RW_RENDER_BUILDER_GUARD_UNPROVEN",state["reason"])
        self.assertNotIn("RedWindows/RW_Builder.reds",out)
        self.assertIn("RedWindows/RW_Logs.reds",out)
        self.assertIn("RedWindows/RW_Window.reds",out)

    def test_custom_refresh_semantics_refuse_entire_operation(self):
        part=self.stock()
        part["RedWindows/RW_Window.reds"]=part[
            "RedWindows/RW_Window.reds"].replace(
            "(!this.overlayOnly || overlay) && allowed",
            "(this.overlayOnly || overlay) && allowed")
        state,out=self.generate(part)
        self.assertEqual(state["status"],"REFUSED",state)
        self.assertIn("RW_RENDER_EFFECTIVE_VISIBILITY_UNPROVEN",state["reason"])
        self.assertEqual(out,{})


    def test_rcf_panel_stock_partial_complete_and_exact_preservation(self):
        stock = self.stock()
        stock[PANEL_PATH] = PANEL
        report, out = self.generate(stock)
        self.assertEqual(report["status"], "APPLIED", report)
        self.assertEqual(set(out), set(stock))
        self.assertEqual(out[PANEL_PATH], PANEL.replace(
            "if !win.IsVisible() { return; }",
            "if !win.IsVisible() { return; }\n    " + GUARD))
        helper = out[WINDOW_PATH]
        self.assertIn("for widget in this.m_widgets", helper)
        self.assertIn("widget.clicked ||", helper)
        self.assertIn("widget.changed && !Equals(widget.kind, RWKind.TabBar)", helper)
        self.assertIn("widget.changed = false;", helper)
        self.assertIn("widget.clicked = false;", helper)
        self.assertEqual(helper.count("func GCO_RcfHasPendingInput"), 1)
        state, none = self.generate(out)
        self.assertEqual(state["status"], "COMPLETE", state)
        self.assertEqual(none, {})
        partial = dict(out)
        partial[PANEL_PATH] = PANEL
        state, missing = self.generate(partial)
        self.assertEqual(state["status"], "APPLIED", state)
        self.assertEqual(missing, {PANEL_PATH: out[PANEL_PATH]})
        # A previously generated three-owner version gains the new helper
        # and panel without rewriting Builder or Logs.
        _, old = self.generate(self.stock())
        old[PANEL_PATH] = PANEL
        state, missing = self.generate(old)
        self.assertEqual(state["status"], "APPLIED", state)
        self.assertEqual(set(missing), {WINDOW_PATH, PANEL_PATH})
        # A panel-only partial install must get its required helper.
        old[PANEL_PATH] = out[PANEL_PATH]
        state, missing = self.generate(old)
        self.assertEqual(state["status"], "APPLIED", state)
        self.assertEqual(set(missing), {WINDOW_PATH})

    def test_rcf_panel_compatible_comments_and_tail(self):
        stock = self.stock()
        stock[PANEL_PATH] = PANEL.replace(
            "win.SetOverlayOnly(true);",
            "win . SetOverlayOnly ( true ) ; // owner comment").replace(
            "win.SectionEnd();", "win.SectionEnd(); // current custom comment")
        state, out = self.generate(stock)
        self.assertEqual(state["status"], "APPLIED", state)
        self.assertEqual(out[PANEL_PATH], stock[PANEL_PATH].replace(
            "if !win.IsVisible() { return; }",
            "if !win.IsVisible() { return; }\n    " + GUARD))

    def test_rcf_panel_unproven_contract_does_not_change_panel(self):
        for bad in (PANEL.replace("SetOverlayOnly(true)", "SetOverlayOnly(false)"),
                    PANEL.replace("if !win.IsVisible()", "if !win.CustomVisible()"),
                    PANEL.replace("win.SectionEnd();", "UpdateGameplay(); win.SectionEnd();"),
                    PANEL.replace("if win.Changed(id) { DVRCF.SetBool(gi, modId, row.key, v); }", "DVRCF.SetBool(gi, modId, row.key, v);"),
                    PANEL.replace("win.SectionEnd();", "if win.Changed(n\"tabs\") { return; }\n    win.SectionEnd();")):
            with self.subTest(bad=bad):
                stock = self.stock()
                stock[PANEL_PATH] = bad
                state, out = self.generate(stock)
                self.assertIn("RW_RENDER_RCF_UPDATE_CONTRACT_UNPROVEN", state["reason"])
                self.assertNotIn(PANEL_PATH, out)
                self.assertNotIn("GCO_RcfHasPendingInput", out[WINDOW_PATH])

    def test_rcf_pending_input_contract_refuses_independently(self):
        stock = self.stock()
        stock[PANEL_PATH] = PANEL
        stock[WINDOW_PATH] = WINDOW.replace("widget.changed = false;",
                                           "widget.changed = true;")
        state, out = self.generate(stock)
        self.assertIn("RW_RENDER_RCF_WIDGET_CONSUMPTION_UNPROVEN", state["reason"])
        self.assertNotIn(PANEL_PATH, out)
        self.assertNotIn("GCO_RcfHasPendingInput", out[WINDOW_PATH])
        self.assertIn("IsRendered()", out[WINDOW_PATH])

    def test_absent_owner(self):
        state,out=self.generate({"Other/Foo.reds":"module Other\nclass Foo {}\n"})
        self.assertEqual(state["status"],"NOT_APPLICABLE")
        self.assertEqual(out,{})


if __name__=="__main__":
    unittest.main()
