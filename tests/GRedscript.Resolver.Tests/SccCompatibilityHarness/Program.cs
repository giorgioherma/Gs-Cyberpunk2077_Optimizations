using System.Buffers.Binary;
using GRedscript.Resolver;
using GTotalOptimizer.Core;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}

static void Reject(Action action, string reason)
{
    try { action(); }
    catch (InvalidDataException ex) when (ex.Message.Contains(reason, StringComparison.Ordinal))
    {
        Console.WriteLine("PASS refusal: " + reason);
        return;
    }
    throw new InvalidDataException("Expected refusal: " + reason);
}

static byte[] Header(uint flags, uint version = 14)
{
    var h = new byte[12];
    BinaryPrimitives.WriteUInt32LittleEndian(h, 0x53444552);
    BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(4), version);
    BinaryPrimitives.WriteUInt32LittleEndian(h.AsSpan(8), flags);
    return h;
}

Require(SccNativeCompatibility.LibrarySha256("0.5.31") ==
    "49EB60A3613C990CD13B6136E827A74F9F64AD68E2F911D8C93E4E3D3F53C100", "Legacy compiler pin");
Require(SccNativeCompatibility.LibrarySha256("0.5.32") ==
    "114851D192EC815119BBFA2272DA572BF026FEA8E5C0A910A4C8AD84B877DC09", "CP2.5 compiler pin");
Require(SccNativeCompatibility.ValidateBundleHeader(Header(0), 104, "0.5.31") == 0, "Legacy header");
Require(SccNativeCompatibility.ValidateBundleHeader(Header(2), 116, "0.5.32") == 2, "2.5 vanilla header");
Require(SccNativeCompatibility.ValidateBundleHeader(Header(0), 104, "0.5.32") == 0, "Flag cleared does not identify game");
Reject(() => SccNativeCompatibility.ValidateBundleHeader(Header(2), 116, "0.5.31"),
    "GCO_SCC_DEFINITION_RECORDS_REQUIRE_0_5_32");
Reject(() => SccNativeCompatibility.ValidateBundleHeader(Header(2), 115, "0.5.32"),
    "GCO_SCC_TRUNCATED_DEFINITION_RECORD_HEADER");
Reject(() => SccNativeCompatibility.ValidateBundleHeader(Header(0, 15), 104, "0.5.32"),
    "GCO_SCC_INVALID_BUNDLE_HEADER");
Reject(() => SccNativeCompatibility.ValidateBundleHeader(new byte[12], 104, "0.5.32"),
    "GCO_SCC_INVALID_BUNDLE_HEADER");
Reject(() => SccNativeCompatibility.ValidateBundleHeader(new byte[3], 3, "0.5.32"),
    "GCO_SCC_INVALID_BUNDLE_HEADER");
Reject(() => SccNativeCompatibility.LibrarySha256("0.5.33"), "GCO_SCC_UNSUPPORTED_COMPILER_VERSION");
string temp = Path.Combine(Path.GetTempPath(), "gco-scc-contract-" + Guid.NewGuid().ToString("N"));
try
{
    Directory.CreateDirectory(temp);
    string library = Path.Combine(temp, "scc_lib.dll");
    File.WriteAllText(library, "unknown compiler");
    Reject(() => SccNativeCompatibility.RequireLibrary(library, "0.5.31"), "GCO_SCC_NATIVE_COMPILER_HASH_MISMATCH");
    Reject(() => SccNativeCompatibility.RequireLibrary(library, "0.5.32"), "GCO_SCC_NATIVE_COMPILER_HASH_MISMATCH");
    string cache = Path.Combine(temp, "final.redscripts");
    byte[] bundle = new byte[116];
    Header(2).CopyTo(bundle, 0);
    File.WriteAllBytes(cache, bundle);
    Require(SccNativeCompatibility.ReadBundleFlags(cache, "0.5.32") == 2, "Actual stream read");
    Require(File.ReadAllBytes(cache).SequenceEqual(bundle), "Read-only bundle inspection");
}
finally { Directory.Delete(temp, recursive: true); }
Console.WriteLine("PASS managed SCC version/header admission contracts; no native compilation claimed");

// Profile checks exercise the actual existing preflight; no package or game
// mutation is allowed based on synthetic evidence.
var legacy = new GameFrameworkEvidence(new(true, "2.31"), new(true, "1.37.1"),
    new(true, null), new(true, "1.30.0"), new(true, "0.5.31"));
var cp25 = new GameFrameworkEvidence(
    new FrameworkEvidence(true, "2.5") { Sha256 = FrameworkPreflight.Cp25GameSha256,
        FileVersion = FrameworkPreflight.Cp25GameFileVersion },
    new FrameworkEvidence(true, "1.38.1") { Sha256 = FrameworkPreflight.Cp25CetSha256 },
    new(true, null), new(true, "1.31.0"), new(true, "0.5.32"));
Require(FrameworkPreflight.Evaluate(legacy).Ready, "Existing 2.31 profile");
Require(!FrameworkPreflight.Evaluate(cp25).Ready, "Current package remains closed to 2.5");
Require(FrameworkPreflight.Evaluate(cp25, FrameworkTarget.Cyberpunk25).Ready, "Explicit CP2.5 profile");
Require(!FrameworkPreflight.Evaluate(legacy, FrameworkTarget.Cyberpunk25).Ready, "Wrong game profile");
Require(!FrameworkPreflight.Evaluate(cp25 with { Cet = legacy.Cet }, FrameworkTarget.Cyberpunk25).Ready, "Mixed CET");
Require(!FrameworkPreflight.Evaluate(cp25 with { Red4ext = legacy.Red4ext }, FrameworkTarget.Cyberpunk25).Ready, "Mixed RED4ext");
Require(!FrameworkPreflight.Evaluate(cp25 with { Redscript = legacy.Redscript }, FrameworkTarget.Cyberpunk25).Ready, "Mixed SCC");
Require(!FrameworkPreflight.Evaluate(cp25 with { ZeroEngine = new(false, null) }, FrameworkTarget.Cyberpunk25).Ready, "Missing 0-Engine");
Require(!FrameworkPreflight.Evaluate(cp25 with { Redscript = new(true, null, true, "mismatched library") }, FrameworkTarget.Cyberpunk25).Ready, "Compiler diagnostic");
Console.WriteLine("PASS explicit version-profile gates; existing app remains on 2.31 admission");

Require(FrameworkPreflight.Evaluate(cp25 with { Game = cp25.Game with { Version = "3.0.88.46235" } },
    FrameworkTarget.Cyberpunk25).Ready, "Verified PE build maps to 2.5");
Require(!FrameworkPreflight.Evaluate(cp25 with { Game = cp25.Game with { Sha256 = null } },
    FrameworkTarget.Cyberpunk25).Ready, "Missing exact game identity");
Require(!FrameworkPreflight.Evaluate(cp25 with { Game = cp25.Game with { FileVersion = "3.0.88.46236" } },
    FrameworkTarget.Cyberpunk25).Ready, "Wrong game PE file version despite matching label");
Require(!FrameworkPreflight.Evaluate(cp25 with { Cet = cp25.Cet with { Sha256 = new string('0',64) } },
    FrameworkTarget.Cyberpunk25).Ready, "Wrong CET bytes despite matching version");
var refused = FrameworkPreflight.Evaluate(cp25 with { Cet = cp25.Cet with { Sha256 = null } },
    FrameworkTarget.Cyberpunk25);
Require(!refused.Ready && !refused.Gates.Single(g => g.Name == "CET").Ready,
    "Same CET identity gate for UI and admission");
Require(FrameworkPreflight.Evaluate(legacy).Ready, "Legacy profile does not require new hashes");
string fixture = Path.Combine(Path.GetTempPath(), "gco-cp25-inspect-" + Guid.NewGuid().ToString("N"));
try
{
    string fakeGame = Path.Combine(fixture,"bin","x64","Cyberpunk2077.exe");
    string fakeCet = Path.Combine(fixture,"bin","x64","plugins","cyber_engine_tweaks.asi");
    Directory.CreateDirectory(Path.GetDirectoryName(fakeCet)!);
    byte[] original = [1,2,3,4,5];
    File.WriteAllBytes(fakeGame, original);
    File.WriteAllBytes(fakeCet, original);
    var result = FrameworkPreflight.Inspect(fixture, FrameworkTarget.Cyberpunk25);
    Require(!result.Ready && result.Target == FrameworkTarget.Cyberpunk25 &&
        result.Issues.Any(x => x.Contains("executable identity")) &&
        result.Issues.Any(x => x.Contains("original binary identity")),
        "Read-only CP2.5 disk inspection refuses inert executable and CET");
    Require(File.ReadAllBytes(fakeGame).SequenceEqual(original) &&
        File.ReadAllBytes(fakeCet).SequenceEqual(original), "Read-only input bytes");
    Require(FrameworkPreflight.Inspect(fixture).Target == FrameworkTarget.Cyberpunk231,
        "Legacy public inspection default unchanged");
}
finally { Directory.Delete(fixture, recursive: true); }
Console.WriteLine("PASS CP2.5 exact binary identity, PE mapping and read-only inspection");
