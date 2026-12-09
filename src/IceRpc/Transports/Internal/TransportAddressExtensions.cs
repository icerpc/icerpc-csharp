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
        /// <summary>Converts the host of this transport address to its ASCII form when this host has non-ASCII
        /// characters.</summary>
        /// <returns>A transport address whose host has only ASCII characters.</returns>
        /// <exception cref="ArgumentException">Thrown when the host has no ASCII form.</exception>
        internal TransportAddress WithAsciiHost()
        {
            if (Ascii.IsValid(transportAddress.Host))
            {
                return transportAddress;
            }
            else
            {
                try
                {
                    return transportAddress with { Host = _idnMapping.GetAscii(transportAddress.Host) };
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
