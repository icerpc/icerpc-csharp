// Copyright (c) ZeroC, Inc.

using System.Globalization;
using System.Net;
using System.Text;

namespace IceRpc.Internal;

/// <summary>Provides extension methods for <see cref="ServerAddress" />.</summary>
internal static class ServerAddressExtensions
{
    /// <summary>Appends the server address and all its parameters (if any) to this string builder. The host is
    /// written in its canonical form, whatever its spelling in the server address: a DNS name in lowercase, an
    /// internationalized name in its ASCII form, and an IPv6 address in the form of RFC 5952.</summary>
    /// <param name="sb">The string builder.</param>
    /// <param name="serverAddress">The server address to append.</param>
    /// <param name="path">The path of the server address URI. Use this parameter to start building a service address
    /// URI.</param>
    /// <param name="includeScheme">When <see langword="true" />, first appends the server address protocol followed by
    /// ://.</param>
    /// <param name="paramSeparator">The character that separates parameters in the query component of the URI.</param>
    /// <returns>The string builder <paramref name="sb" />.</returns>
    internal static StringBuilder AppendServerAddress(
        this StringBuilder sb,
        ServerAddress serverAddress,
        string path = "",
        bool includeScheme = true,
        char paramSeparator = '&')
    {
        if (includeScheme)
        {
            sb.Append(serverAddress.Protocol);
            sb.Append("://");
        }

        string host = serverAddress.Host;
        if (host.Contains(':', StringComparison.Ordinal))
        {
            // The zone ID of an address such as fe80::1%en0 has no canonical form: we write it as is. IPAddress would
            // replace the interface name with an index.
            string address = host.Split('%')[0];
            sb.Append('[');
            sb.Append(IPAddress.TryParse(address, out IPAddress? ipAddress) ? ipAddress.ToString() : address);
            sb.Append(host.AsSpan(address.Length));
            sb.Append(']');
        }
        else
        {
            sb.Append((Ascii.IsValid(host) ? host : ServerAddress.IdnMapping.GetAscii(host)).ToLowerInvariant());
        }

        if (serverAddress.Port != serverAddress.Protocol.DefaultPort)
        {
            sb.Append(':');
            sb.Append(serverAddress.Port.ToString(CultureInfo.InvariantCulture));
        }

        if (path.Length > 0)
        {
            sb.Append(PercentEncoding.EncodePath(path));
        }

        bool firstParam = true;
        if (serverAddress.Transport is string transport)
        {
            firstParam = false;
            sb.Append("?transport=").Append(transport);
        }

        foreach ((string name, string value) in serverAddress.Params)
        {
            if (firstParam)
            {
                sb.Append('?');
                firstParam = false;
            }
            else
            {
                sb.Append(paramSeparator);
            }
            sb.Append(name);
            if (value.Length > 0)
            {
                sb.Append('=');
                sb.Append(PercentEncoding.EncodeParamValue(value));
            }
        }
        return sb;
    }
}
