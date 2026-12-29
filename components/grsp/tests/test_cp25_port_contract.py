import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

class CP25PortContract(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.src = (ROOT / "src/lib.rs").read_text(encoding="utf-8")
        cls.guard = (ROOT / "src/cp25_compat.rs").read_text(encoding="utf-8")
        cls.cargo = (ROOT / "Cargo.toml").read_text(encoding="utf-8")
        cls.ci = (ROOT.parents[1] / ".github/workflows/cp25-native.yml").read_text(encoding="utf-8")
        # Inspect the consolidated header and the two GRSP owner jobs only.
        full = cls.ci
        cls.ci = full.split("jobs:\n", 1)[0] + "jobs:\n" + full.split("  source-contracts:\n", 1)[1].split("  native-core-linux:\n", 1)[0]
        cls.ci = cls.ci.replace("jobs:\n", "jobs:\n  source-contracts:\n", 1)
        cls.ci += "\n" + (ROOT.parents[1] / "scripts/cp25/ci/native-instrumentation-1.ps1").read_text(encoding="utf-8")

    def test_exact_pins_and_typed_callbacks(self):
        self.assertIn("1ea91e760c0626245449f21e184e9f860b943c48", self.cargo)
        self.assertIn("fn on_load(env: &SdkEnv)", self.src)
        self.assertIn("with_on_update(on_running_update_compat)", self.src)
        self.assertIn("StateHandlerResult::Running", self.src)
        self.assertNotIn("let frame_cb:", self.src)
        self.assertIn("mem::size_of::<StackFrame>(), 0xA8", self.src)
        self.assertIn("mem::size_of::<Function>(), 0xF0", self.src)

    def test_startup_gates_precede_hook_resolution(self):
        start = self.src.index("fn on_load(env: &SdkEnv)")
        end = self.src.index("unsafe extern \"C\" fn on_app_init", start)
        load = self.src[start:end]
        self.assertLess(load.index("cp25_compat::admit()"), load.index("cp25_compat::try_resolve(BIND_FUNCTION_HASH)"))
        self.assertLess(load.index("bind_function_addr == 0"), load.index("env.attach_hook("))
        self.assertIn("FILE_VERSION_LS: u32 = (88 << 16) | 46235", self.guard)
        self.assertIn("I_ACCEPT_UNVERIFIED_CP25_ABI", self.guard)
        self.assertIn("RED4ext_ResolveAddress", self.guard)
        self.assertNotIn("addr_hashes::resolve(", self.src)
        self.assertLess(load.index("try_resolve(addr_hashes::CNamePool_Get)"), load.index("env.attach_hook("))
        self.assertLess(load.index("try_resolve(addr_hashes::OpcodeHandlers)"), load.index("env.attach_hook("))
        init = self.src[end:self.src.index("fn on_running_update_compat", end)]
        self.assertLess(init.index("handlers.is_null()"), init.index("*handlers.add("))
        self.assertLess(init.index("if !static_ok || !virtual_ok"), init.index("start_control_thread()"))
        self.assertEqual(self.src.count("env.attach_hook("), 3)

    def test_private_layout_from_exact_game_image(self):
        for token in ("mem::size_of::<FunctionInfo>(), 0x150",
                      "mem::offset_of!(FunctionInfo, func), 0x40",
                      "mem::offset_of!(FunctionInfo, source_info), 0x140",
                      "mem::offset_of!(FunctionInfo, source_line), 0x148",
                      "mem::size_of::<SourceFileInfo>(), 0x70",
                      "mem::offset_of!(SourceFileInfo, path), 0x50",
                      "matches_definition_header(info, cp25_compat::matches_function_definition)",
                      "matches_definition_header(source_ptr, cp25_compat::matches_source_definition)"):
            self.assertIn(token, self.src)
        for token in ("d36e74c47592e9c656ae250078cb40b2be63c782af5bfbeff2280d43e653fab4", "verify_game_hash(&exe)?",
                      "Some(0x6bc254)", "Some(0x3b3bd30)", "Some(0x4f292c)",
                      "FUNCTION_DEFINITION_VFT_RVA: usize = 0x358b808",
                      "SOURCE_DEFINITION_VFT_RVA: usize = 0x3077170"):
            self.assertIn(token, self.guard)
        self.assertIn("windows-2022", self.ci)
        self.assertNotIn("windows-latest", self.ci)

    def test_private_header_precedes_body_access_and_failed_startup_is_inert(self):
        bind = self.src.split('fn on_bind_function(', 1)[1].split('fn on_invoke_static(', 1)[0]
        self.assertLess(bind.index('cb(this, info, arg)'), bind.index('BIND_METADATA_ENABLED.load'))
        self.assertLess(bind.index('BIND_METADATA_ENABLED.load'), bind.index('matches_definition_header(info,'))
        self.assertLess(bind.index('matches_definition_header(info,'), bind.index('addr_of!((*info).func)'))
        self.assertLess(bind.index('matches_definition_header(source_ptr,'), bind.index('addr_of!((*source_ptr).path)'))
        self.assertNotIn('&*info', bind)
        self.assertNotIn('&*source_ptr', bind)
        self.assertIn('foreign_definition_header_is_refused_without_reading_private_body', self.src)
        load = self.src.split('fn on_load(env: &SdkEnv)', 1)[1].split('fn on_app_init(', 1)[0]
        self.assertLess(load.index('BIND_METADATA_ENABLED.store(true'), load.index('env.attach_hook('))
        for failure in ('if !bind_ok {', 'if !init_ok {', 'if !frame_ok {'):
            self.assertIn('BIND_METADATA_ENABLED.store(false', load.split(failure, 1)[1].split('return;', 1)[0])
        init = self.src.split('fn on_app_init(', 1)[1].split('fn on_running_update_compat(', 1)[0]
        self.assertEqual(init.count('return StateHandlerResult::Finished;'), 5)
        self.assertEqual(init.count('BIND_METADATA_ENABLED.store(false, Ordering::Release);'), 5)
        self.assertLess(init.index('if !static_ok || !virtual_ok'), init.index('start_control_thread()'))
        for hook in ('on_invoke_static', 'on_invoke_virtual'):
            body = self.src.split('fn ' + hook + '(', 1)[1].split('let Some(frame)', 1)[0]
            self.assertIn('PROFILE_STATE.load(Ordering::Relaxed) != STATE_RECORDING', body)
            self.assertIn('cb(i, f, a3, a4)', body)

    def test_explicit_ci_request_only(self):
        trigger = self.ci.split("on:\n", 1)[1].split("\npermissions:", 1)[0]
        self.assertIn("branches: [ 'dev/cp25-compatibility' ]", trigger)
        self.assertIn("- '.ci/checkpoints/cp25-grsp.txt'", trigger)
        self.assertIn("needs.route.outputs.grsp == 'true'", self.ci)
        self.assertNotIn("workflow_dispatch:", trigger)
        self.assertIn("needs.source-contracts.outputs.mode == 'build'", self.ci)
        self.assertIn("runs-on: ubuntu-latest", self.ci)
        self.assertEqual(self.ci.count("cargo generate-lockfile"), 1)
        self.assertIn("cancel-in-progress: false", self.ci)

    def test_cp25_manager_owns_admission_marker(self):
        manager = (ROOT / "manager/ManagerServices.cs").read_text(encoding="utf-8")
        self.assertIn('Cp25AdmissionFileName = "CP25-EXPERIMENTAL-ALLOW.txt"', manager)
        self.assertIn('Cp25AdmissionText = "I_ACCEPT_UNVERIFIED_CP25_ABI"', manager)
        install = manager.split("public static InstallResult Install(string gameRoot)", 1)[1].split("public static InstallResult InstallOrUpdate", 1)[0]
        self.assertLess(install.index("DirectoryHasEntries(dataDir)"), install.index("SaveState(statePath, state)"))
        self.assertLess(install.index("SaveState(statePath, state)"), install.index("new FileStream(Cp25AdmissionPath(gameRoot)"))
        self.assertIn("FileMode.CreateNew", install)
        self.assertIn("HasCp25Admission(gameRoot)", install)
        self.assertIn('status.State = "MANAGED_ADMISSION_MISSING"', manager)
        restore = manager.split("public static string Restore(string gameRoot)", 1)[1]
        self.assertIn("DeleteDirectoryContentsForce(managedDataDir)", restore)
        self.assertIn('I_ACCEPT_UNVERIFIED_CP25_ABI', self.guard)

    def test_isolated_ci_and_honest_provenance(self):
        self.assertIn("dev/cp25-compatibility", self.ci)
        self.assertIn("name: GRSP-CP25-${{ github.sha }}", self.ci)
        self.assertIn("producer='GRSP_CP25_EXPERIMENTAL_NATIVE'", self.ci)
        self.assertIn("sourcePath='components/grsp'", self.ci)
        self.assertIn("working-directory: components/grsp", self.ci)
        self.assertIn("runtimeValidated=$false", self.ci)
        self.assertIn("privateBindLayoutVerified=$false", self.ci)
        self.assertIn("--features gco_explicit_f11", self.ci)

if __name__ == "__main__":
    unittest.main()
