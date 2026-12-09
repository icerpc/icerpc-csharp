// Copyright (c) ZeroC, Inc.

using System.Globalization;
using System.Text;

namespace IceRpc.Transports.Internal;

/// <summary>Provides an extension method for <see cref="TransportAddress" />.</summary>
internal static class TransportAddressExtensions
{
    private static readonly IdnMapping _idnMapping = new();

    extension(TransportAddress transportAddress)
    {
        /// <summary>Gets the ASCII form of the host of this transport address.</summary>
        /// <returns>The host when it has only ASCII characters; otherwise, the ASCII form of this internationalized
        /// host name.</returns>
        /// <exception cref="ArgumentException">Thrown when the host has no ASCII form.</exception>
        internal string GetAsciiHost()
        {
            if (Ascii.IsValid(transportAddress.Host))
            {
                return transportAddress.Host;
            }
            else
            {
                try
                {
                    return _idnMapping.GetAscii(transportAddress.Host);
                }
                catch (ArgumentException exception)
                {
                    throw new ArgumentException(
                        $"The host '{transportAddress.Host}' has no ASCII form.",
                        nameof(transportAddress),
                        exception);
                }
            }
        }
    }
}
