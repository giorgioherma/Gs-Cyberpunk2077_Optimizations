using System.Buffers.Binary;
using GRedscript.Resolver;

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
