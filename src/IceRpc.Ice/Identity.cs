// Copyright (c) ZeroC, Inc.

using IceRpc.Internal;

namespace IceRpc.Ice;

public partial record struct Identity
{
    /// <summary>Gets the null identity.</summary>
    internal static Identity Empty { get; } = new("", "");

    /// <summary>Parses a path into an identity, including the null identity.</summary>
    /// <param name="path">The path.</param>
    /// <returns>The corresponding identity.</returns>
    /// <exception cref="FormatException">Thrown when <paramref name="path" /> does not start with <c>/</c>, has an
    /// invalid escape sequence, or has more than one unescaped <c>/</c> after the first character.</exception>
    /// <remarks>This method is the reverse of <see cref="ToPath" />. It also accepts a path with a character that
    /// <see cref="ToPath" /> escapes, such as an unescaped quote.</remarks>
    public static Identity Parse(string path)
    {
        var iceIdentity = IceIdentity.Parse(path);
        return new(iceIdentity.Name, iceIdentity.Category);
    }

    /// <summary>Converts this identity into a path.</summary>
    /// <returns><c>/</c> followed by the stringified identity of Ice, in the default <c>Unicode</c> mode of Ice; or
    /// <c>/</c> for the null identity.</returns>
    public readonly string ToPath() => new IceIdentity(Name, Category).ToPath();

    /// <summary>Converts this identity into a path string.</summary>
    /// <returns>The identity converted into a path string.</returns>
    public override readonly string ToString() => ToPath();
}
