using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Barc.Core.Text;

/// <summary>Converts between PascalCase enum members and the kebab-case identifiers used in configuration files.</summary>
public static class KebabCase
{
    /// <summary>Converts an enum value to kebab-case, e.g. <c>DirectApi</c> to <c>direct-api</c>.</summary>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    /// <param name="value">The value to convert.</param>
    public static string Format<TEnum>(TEnum value)
        where TEnum : struct, Enum => FromPascalCase(value.ToString());

    /// <summary>Parses a kebab-case identifier into an enum value. Matching is exact and case-sensitive.</summary>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    /// <param name="text">The kebab-case identifier.</param>
    /// <param name="value">The parsed value.</param>
    public static bool TryParse<TEnum>(string? text, [MaybeNullWhen(false)] out TEnum value)
        where TEnum : struct, Enum
    {
        foreach (var candidate in Enum.GetValues<TEnum>())
        {
            if (string.Equals(Format(candidate), text, StringComparison.Ordinal))
            {
                value = candidate;
                return true;
            }
        }

        value = default;
        return false;
    }

    /// <summary>Returns the kebab-case names of all members of <typeparamref name="TEnum"/>.</summary>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    public static IReadOnlyList<string> Names<TEnum>()
        where TEnum : struct, Enum => [.. Enum.GetValues<TEnum>().Select(Format)];

    private static string FromPascalCase(string name)
    {
        var builder = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsAsciiLetterUpper(c))
            {
                if (i > 0)
                {
                    builder.Append('-');
                }

                builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}
