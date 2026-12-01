// Copyright (c) ZeroC, Inc.

namespace IceRpc.Internal;

/// <summary>Extension methods for <see cref="Uri" />.</summary>
internal static class UriExtensions
{
    /// <summary>Splits the query of a URI into its parameters: <c>&amp;</c> separates the parameters, and the first
    /// <c>=</c> of a parameter separates its name from its value.</summary>
    /// <returns>The name and the value of each parameter, as they are in the URI. The value of a parameter without
    /// <c>=</c> is empty.</returns>
    internal static IEnumerable<(string Name, string Value)> ParseQuery(this Uri uri)
    {
        // The Query of a URI with an empty query is "?".
        if (uri.Query.Length > 1)
        {
            foreach (string param in uri.Query[1..].Split('&'))
            {
                int equalPos = param.IndexOf('=', StringComparison.Ordinal);
                yield return equalPos == -1 ? (param, "") : (param[..equalPos], param[(equalPos + 1)..]);
            }
        }
    }
}
