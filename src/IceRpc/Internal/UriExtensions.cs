// Copyright (c) ZeroC, Inc.

namespace IceRpc.Internal;

/// <summary>Extension methods for <see cref="Uri" />.</summary>
internal static class UriExtensions
{
    /// <summary>Splits the query of a URI into its parameters: <c>&amp;</c> separates the parameters, and the first
    /// <c>=</c> of a parameter separates its name from its value.</summary>
    /// <returns>The name and the value of each parameter. A percent-encoded delimiter remains percent-encoded. The
    /// value of a parameter without <c>=</c> is empty.</returns>
    internal static IEnumerable<(string Name, string Value)> ParseQuery(this Uri uri)
    {
        // SafeUnescaped gives the non-ASCII characters as they are, and leaves the delimiters percent-encoded. The
        // Uri.Query property percent-encodes these characters: it gives alt-server=caf%C3%A9.test for
        // alt-server=café.test. We create a Uri from each alt-server entry, and a Uri cannot have a percent-encoded
        // host.
        string query = uri.GetComponents(UriComponents.Query, UriFormat.SafeUnescaped);
        if (query.Length > 0)
        {
            foreach (string param in query.Split('&'))
            {
                int equalPos = param.IndexOf('=', StringComparison.Ordinal);
                yield return equalPos == -1 ? (param, "") : (param[..equalPos], param[(equalPos + 1)..]);
            }
        }
    }
}
