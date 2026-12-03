// Copyright (c) ZeroC, Inc.

using System.Buffers;
using System.Collections.Immutable;

namespace IceRpc.Internal;

/// <summary>The Ice protocol class.</summary>
internal sealed class IceProtocol : Protocol
{
    /// <summary>Gets the Ice protocol singleton.</summary>
    internal static IceProtocol Instance { get; } = new();

    private static readonly SearchValues<char> _validInParamName =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_.");

    /// <summary>Checks if the server address parameters are valid. The name of a parameter of an ice server address
    /// consists of one or more ASCII letters, digits, <c>-</c>, <c>_</c> and <c>.</c>, and is not <c>transport</c>,
    /// <c>alt-server</c> or <c>adapter-id</c>.</summary>
    internal override void CheckServerAddressParams(ImmutableDictionary<string, string> serverAddressParams)
    {
        foreach (string name in serverAddressParams.Keys)
        {
            if (name.Length == 0 ||
                name.AsSpan().IndexOfAnyExcept(_validInParamName) != -1 ||
                name is "transport" or "alt-server" or "adapter-id")
            {
                throw new FormatException($"Invalid parameter name '{name}'.");
            }
        }
    }

    private IceProtocol()
        : base(
            name: "ice",
            defaultPort: 4061,
            hasFields: false,
            hasPayloadContinuation: false,
            supportsPayloadWriterInterceptors: false)
    {
    }
}
