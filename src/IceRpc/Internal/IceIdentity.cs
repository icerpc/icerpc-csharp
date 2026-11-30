// Copyright (c) ZeroC, Inc.

using System.Buffers;
using System.Globalization;
using System.Text;

namespace IceRpc.Internal;

internal readonly partial record struct IceIdentity
{
    // The characters that ToPath writes as an escape sequence: the control characters, '"', '\'', '/' and '\\'.
    private static readonly SearchValues<char> _escapedChars = SearchValues.Create(
        [.. Enumerable.Range(0, 32).Select(i => (char)i), '\x7F', '"', '\'', '/', '\\']);

    /// <summary>Converts this identity into a path string.</summary>
    /// <returns>The identity converted into a path string.</returns>
    public override readonly string ToString() => ToPath();

    /// <summary>Parses a path into an identity, including the null identity.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The corresponding identity.</returns>
    /// <exception cref="FormatException">Thrown when <paramref name="path" /> does not start with <c>/</c>, has an
    /// invalid escape sequence, or has more than one unescaped <c>/</c> after the first character.</exception>
    /// <remarks>This method is the reverse of <see cref="ToPath" />. It also accepts a path with a character that
    /// <see cref="ToPath" /> escapes, such as an unescaped quote.</remarks>
    internal static IceIdentity Parse(string path)
    {
        if (path.StartsWith('/', StringComparison.Ordinal))
        {
            ReadOnlySpan<char> stringifiedIdentity = path.AsSpan(1);
            if (stringifiedIdentity.Contains('\\'))
            {
                if (TryUnescape(stringifiedIdentity, out IceIdentity result))
                {
                    return result;
                }
            }
            else
            {
                int slashPos = stringifiedIdentity.IndexOf('/');
                if (slashPos == -1)
                {
                    return new(stringifiedIdentity.ToString(), "");
                }
                else if (slashPos == stringifiedIdentity.LastIndexOf('/'))
                {
                    ReadOnlySpan<char> name = stringifiedIdentity[(slashPos + 1)..];
                    return name.Length == 0
                        ? new("", "")
                        : new(name.ToString(), stringifiedIdentity[..slashPos].ToString());
                }
            }
        }
        throw new FormatException($"The path '{path}' is not the path of an Ice identity.");
    }

    /// <summary>Converts this identity into a path.</summary>
    /// <returns><c>/</c> followed by the stringified identity of Ice, in the default <c>Unicode</c> mode of Ice; or
    /// <c>/</c> for the null identity.</returns>
    internal readonly string ToPath()
    {
        if (Name.Length == 0)
        {
            return "/";
        }
        else if (Name.AsSpan().IndexOfAny(_escapedChars) == -1 && Category.AsSpan().IndexOfAny(_escapedChars) == -1)
        {
            return Category.Length > 0 ? $"/{Category}/{Name}" : $"/{Name}";
        }
        else
        {
            var sb = new StringBuilder("/", Category.Length + Name.Length + 8);
            if (Category.Length > 0)
            {
                AppendEscaped(sb, Category);
                sb.Append('/');
            }
            AppendEscaped(sb, Name);
            return sb.ToString();
        }
    }

    private static void AppendEscaped(StringBuilder sb, string value)
    {
        foreach (char c in value)
        {
            _ = c switch
            {
                '\\' or '\'' or '"' or '/' => sb.Append('\\').Append(c),
                '\a' => sb.Append(@"\a"),
                '\b' => sb.Append(@"\b"),
                '\f' => sb.Append(@"\f"),
                '\n' => sb.Append(@"\n"),
                '\r' => sb.Append(@"\r"),
                '\t' => sb.Append(@"\t"),
                '\v' => sb.Append(@"\v"),
                < ' ' or '\x7F' => sb.Append(@"\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture)),
                _ => sb.Append(c)
            };
        }
    }

    /// <summary>Unescapes a stringified identity.</summary>
    private static bool TryUnescape(ReadOnlySpan<char> stringifiedIdentity, out IceIdentity result)
    {
        result = default;
        var sb = new StringBuilder(stringifiedIdentity.Length);
        string? category = null;

        for (int i = 0; i < stringifiedIdentity.Length; ++i)
        {
            char c = stringifiedIdentity[i];
            if (c == '/')
            {
                if (category is not null)
                {
                    return false;
                }
                category = sb.ToString();
                sb.Clear();
            }
            else if (c != '\\')
            {
                sb.Append(c);
            }
            else if (++i == stringifiedIdentity.Length)
            {
                return false;
            }
            else
            {
                switch (stringifiedIdentity[i])
                {
                    case '\\' or '\'' or '"' or '/':
                        sb.Append(stringifiedIdentity[i]);
                        break;
                    case 'a':
                        sb.Append('\a');
                        break;
                    case 'b':
                        sb.Append('\b');
                        break;
                    case 'f':
                        sb.Append('\f');
                        break;
                    case 'n':
                        sb.Append('\n');
                        break;
                    case 'r':
                        sb.Append('\r');
                        break;
                    case 't':
                        sb.Append('\t');
                        break;
                    case 'v':
                        sb.Append('\v');
                        break;
                    case 'u' when TryParseHexDigits(stringifiedIdentity[(i + 1)..], out char unescaped):
                        sb.Append(unescaped);
                        i += 4;
                        break;
                    default:
                        return false;
                }
            }
        }

        string name = sb.ToString();
        result = name.Length == 0 ? new("", "") : new(name, category ?? "");
        return true;

        // Parses the four hexadecimal digits of a \uXXXX escape sequence.
        static bool TryParseHexDigits(ReadOnlySpan<char> digits, out char value)
        {
            if (digits.Length >= 4 &&
                ushort.TryParse(
                    digits[..4],
                    NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture,
                    out ushort codeUnit))
            {
                value = (char)codeUnit;
                return true;
            }
            else
            {
                value = default;
                return false;
            }
        }
    }
}
