using System.Buffers.Binary;
using System.Security.Cryptography;

namespace GRedscript.Resolver;

/// <summary>Exact official compiler-library admission for isolated proof only.
/// The bundle layout is not a game-version detector or a deployment approval.
/// </summary>
public static class SccNativeCompatibility
{
    public const string Official031Library =
        "49EB60A3613C990CD13B6136E827A74F9F64AD68E2F911D8C93E4E3D3F53C100";
    public const string Official032Library =
        "114851D192EC815119BBFA2272DA572BF026FEA8E5C0A910A4C8AD84B877DC09";

    public static string LibrarySha256(string version) => version switch
    {
        "0.5.31" => Official031Library,
        "0.5.32" => Official032Library,
        _ => throw new InvalidDataException("GCO_SCC_UNSUPPORTED_COMPILER_VERSION")
    };

    public static void RequireLibrary(string path, string version)
    {
        string expected = LibrarySha256(version);
        using var stream = File.OpenRead(path);
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(stream)),
                expected, StringComparison.Ordinal))
            throw new InvalidDataException("GCO_SCC_NATIVE_COMPILER_HASH_MISMATCH: expected official " + version);
    }

    // Upstream bundle.rs v0.5.32: REDS magic, u32 version 14, u32 flags,
    // a 104-byte base header, and a 12-byte extra table header for flag 0x2.
    // The full cache and its REDSCRIPT_SIGNATURE remain the compiler's job.
    // A modded 2.5 cache can have this flag cleared: never infer game version
    // or cache provenance from the flag alone.
    public static uint ValidateBundleHeader(ReadOnlySpan<byte> prefix, long bytes, string version)
    {
        _ = LibrarySha256(version);
        if (prefix.Length < 12 || bytes < 104 ||
            BinaryPrimitives.ReadUInt32LittleEndian(prefix) != 0x53444552 ||
            BinaryPrimitives.ReadUInt32LittleEndian(prefix[4..]) != 14)
            throw new InvalidDataException("GCO_SCC_INVALID_BUNDLE_HEADER");
        uint flags = BinaryPrimitives.ReadUInt32LittleEndian(prefix[8..]);
        if ((flags & 2) != 0)
        {
            if (bytes < 116)
                throw new InvalidDataException("GCO_SCC_TRUNCATED_DEFINITION_RECORD_HEADER");
            if (version == "0.5.31")
                throw new InvalidDataException("GCO_SCC_DEFINITION_RECORDS_REQUIRE_0_5_32");
        }
        return flags;
    }

    public static uint ReadBundleFlags(string path, string version)
    {
        using var stream = File.OpenRead(path);
        Span<byte> prefix = stackalloc byte[12];
        int read = stream.ReadAtLeast(prefix, prefix.Length, throwIfEndOfStream: false);
        return ValidateBundleHeader(prefix[..read], stream.Length, version);
    }
}
