using System.Security.Cryptography;
using System.Text;

namespace Barc.Core.Findings;

/// <summary>Computes finding fingerprints (algorithm v1).</summary>
/// <remarks>
/// <para>
/// v1 = <c>"fp1:" + lowercase hex(SHA-256(UTF-8(canonical JSON)))</c>, where the canonical JSON is the object
/// <c>{"v":1,"producer":…,"category":…,"path":…,"symbol":…|null,"evidence":…}</c> with exactly that key order, no
/// whitespace, and strings escaped minimally: <c>"</c> → <c>\"</c>, <c>\</c> → <c>\\</c>, U+0000–U+001F →
/// <c>\u00xx</c> (lowercase hex); every other character is written as raw UTF-8.
/// </para>
/// <para>
/// The encoder is hand-written instead of using System.Text.Json so that the bytes can never change with a runtime
/// upgrade: v1 fingerprints must stay computable forever. No Unicode normalization is applied — strings are hashed as
/// given, consistent with <see cref="Paths.RepositoryPath"/>. Any change to inputs or canonicalization requires a new
/// algorithm version (<c>fp2</c>).
/// </para>
/// </remarks>
public static class FindingFingerprinter
{
    /// <summary>The algorithm version this type implements.</summary>
    public const int Version = 1;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Computes the fingerprint of <paramref name="input"/>.</summary>
    /// <param name="input">The fingerprint components.</param>
    /// <exception cref="ArgumentException">A component contains an unpaired UTF-16 surrogate.</exception>
    public static FindingFingerprint Compute(FingerprintInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var hash = SHA256.HashData(Encode(CanonicalJson(input)));
        return FindingFingerprint.Parse($"fp{Version}:{Convert.ToHexStringLower(hash)}");
    }

    /// <summary>Returns the canonical JSON text that v1 hashes. Exposed for diagnostics and cross-implementation tests.</summary>
    /// <param name="input">The fingerprint components.</param>
    public static string CanonicalJson(FingerprintInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var builder = new StringBuilder(128);
        builder.Append("{\"v\":1,\"producer\":");
        AppendString(builder, input.ProducerId);
        builder.Append(",\"category\":");
        AppendString(builder, input.Category.Value);
        builder.Append(",\"path\":");
        AppendString(builder, input.Path.Value);
        builder.Append(",\"symbol\":");
        if (input.Symbol is null)
        {
            builder.Append("null");
        }
        else
        {
            AppendString(builder, input.Symbol);
        }

        builder.Append(",\"evidence\":");
        AppendString(builder, input.EvidenceKey);
        builder.Append('}');
        return builder.ToString();
    }

    /// <summary>Appends <paramref name="value"/> as a minimally escaped JSON string literal.</summary>
    internal static void AppendString(StringBuilder builder, string value)
    {
        builder.Append('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case < ' ':
                    builder.Append("\\u00").Append(((int)c).ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
                    break;
                default:
                    builder.Append(c);
                    break;
            }
        }

        builder.Append('"');
    }

    /// <summary>Encodes as strict UTF-8, rejecting unpaired surrogates (which would otherwise collapse to U+FFFD).</summary>
    internal static byte[] Encode(string text)
    {
        try
        {
            return StrictUtf8.GetBytes(text);
        }
        catch (EncoderFallbackException ex)
        {
            throw new ArgumentException("Fingerprint components must be valid Unicode (no unpaired surrogates).", ex);
        }
    }
}
