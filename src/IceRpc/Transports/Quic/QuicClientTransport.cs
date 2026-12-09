// Copyright (c) ZeroC, Inc.

using IceRpc.Transports.Internal;
using IceRpc.Transports.Quic.Internal;
using System.Net;
using System.Net.Quic;
using System.Net.Security;
using System.Runtime.Versioning;

namespace IceRpc.Transports.Quic;

/// <summary>Implements <see cref="IMultiplexedClientTransport"/> using QUIC.</summary>
[SupportedOSPlatform("linux")]
[SupportedOSPlatform("macos")]
[SupportedOSPlatform("windows")]
public class QuicClientTransport : IMultiplexedClientTransport
{
    /// <inheritdoc/>
    public string DefaultName => "quic";

    /// <inheritdoc/>
    public bool IsSslRequired(string? transportName) => transportName is null or "quic"
        ? true
        : throw new NotSupportedException($"The QUIC client transport does not support transport '{transportName}'.");

    private readonly TimeSpan _idleTimeout;
    private readonly QuicReceiveWindowSizes _initialReceiveWindowSizes;
    private readonly TimeSpan _keepAliveInterval;
    private readonly IPEndPoint? _localNetworkAddress;

    /// <summary>Constructs a QUIC client transport.</summary>
    /// <param name="options">The options to configure the QUIC client transport.</param>
    public QuicClientTransport(QuicClientTransportOptions options)
    {
        _idleTimeout = options.IdleTimeout;
        _initialReceiveWindowSizes = options.InitialReceiveWindowSizes;
        _keepAliveInterval = options.KeepAliveInterval;
        _localNetworkAddress = options.LocalNetworkAddress;
    }

    /// <summary>Constructs a QUIC client transport.</summary>
    public QuicClientTransport()
        : this(new QuicClientTransportOptions())
    {
    }

    /// <inheritdoc/>
    public IMultiplexedConnection CreateConnection(
        TransportAddress transportAddress,
        MultiplexedConnectionOptions options,
        SslClientAuthenticationOptions? clientAuthenticationOptions)
    {
        if (!QuicConnection.IsSupported)
        {
            throw new NotSupportedException(
                "The QUIC client transport is not available on this system. Please review the Platform Dependencies for QUIC in the .NET documentation.");
        }

        if (transportAddress.TransportName is string name && name != DefaultName)
        {
            throw new NotSupportedException($"The QUIC client transport does not support transport '{name}'.");
        }

        if (transportAddress.Params.Count > 0)
        {
            throw new ArgumentException(
                "The transport address contains parameters that are not valid for the QUIC client transport.",
                nameof(transportAddress));
        }

        if (clientAuthenticationOptions is null)
        {
            throw new ArgumentNullException(
                nameof(clientAuthenticationOptions),
                "The QUIC client transport requires the SSL client authentication options to be set.");
        }

        if (clientAuthenticationOptions.ApplicationProtocols
            is not List<SslApplicationProtocol> applicationProtocols || applicationProtocols.Count == 0)
        {
            throw new ArgumentException(
                "The QUIC client transport requires ApplicationProtocols to be set in the SSL client authentication options.",
                nameof(clientAuthenticationOptions));
        }

        string asciiHost = transportAddress.GetAsciiHost();

        clientAuthenticationOptions = clientAuthenticationOptions.ShallowClone();

        // QuicConnection does not convert the server name it sends in TLS to its ASCII form.
        clientAuthenticationOptions.TargetHost ??= asciiHost;

        // On Linux, name resolution does not convert an internationalized host name to its ASCII form. The other
        // platforms resolve this name as given, which a multicast DNS name requires.
        if (OperatingSystem.IsLinux())
        {
            transportAddress = transportAddress with { Host = asciiHost };
        }

        EndPoint endPoint = IPAddress.TryParse(transportAddress.Host, out IPAddress? ipAddress)
            ? new IPEndPoint(ipAddress, transportAddress.Port)
            : new DnsEndPoint(transportAddress.Host, transportAddress.Port);

        var quicClientOptions = new QuicClientConnectionOptions
        {
            ClientAuthenticationOptions = clientAuthenticationOptions,
            DefaultCloseErrorCode = (int)MultiplexedConnectionCloseError.Aborted,
            DefaultStreamErrorCode = 0,
            HandshakeTimeout = options.HandshakeTimeout,
            IdleTimeout = _idleTimeout,
            InitialReceiveWindowSizes = _initialReceiveWindowSizes,
            KeepAliveInterval = _keepAliveInterval,
            LocalEndPoint = _localNetworkAddress,
            RemoteEndPoint = endPoint,
            MaxInboundBidirectionalStreams = options.MaxBidirectionalStreams,
            MaxInboundUnidirectionalStreams = options.MaxUnidirectionalStreams
        };

        return new QuicMultiplexedClientConnection(options, quicClientOptions);
    }
}
