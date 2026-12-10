// Copyright (c) ZeroC, Inc.

using IceRpc.Tests.Common;
using IceRpc.Transports;
using IceRpc.Transports.Tcp;
using IceRpc.Transports.Tcp.Internal;
using NUnit.Framework;
using System.Collections.Immutable;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace IceRpc.Tests.Transports.Tcp;

[Parallelizable(scope: ParallelScope.All)]
public class TcpTransportTests
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security",
        "CA5359:Do Not Disable Certificate Validation",
        Justification = "The transport tests do not rely on certificate validation")]
    private static SslClientAuthenticationOptions DefaultSslClientAuthenticationOptions { get; } =
        new SslClientAuthenticationOptions
        {
            ClientCertificates =
            [
                X509CertificateLoader.LoadPkcs12FromFile(
                    "client.p12",
                    password: null,
                    keyStorageFlags: X509KeyStorageFlags.Exportable)
            ],
            RemoteCertificateValidationCallback = (sender, certificate, chain, errors) => true,
        };

    private static SslServerAuthenticationOptions DefaultSslServerAuthenticationOptions { get; } =
        new SslServerAuthenticationOptions
        {
            ClientCertificateRequired = false,
            ServerCertificate = X509CertificateLoader.LoadPkcs12FromFile(
                "server.p12",
                password: null,
                keyStorageFlags: X509KeyStorageFlags.Exportable),
        };

    private static SslServerAuthenticationOptions DefaultSslServerAuthenticationOptionsWithIceAlpn { get; } =
        new SslServerAuthenticationOptions
        {
            ApplicationProtocols = [new SslApplicationProtocol("ice")],
            ClientCertificateRequired = false,
            ServerCertificate = X509CertificateLoader.LoadPkcs12FromFile(
                "server.p12",
                password: null,
                keyStorageFlags: X509KeyStorageFlags.Exportable),
        };

    /// <summary>Verifies that setting <see cref="TcpTransportOptions.ReceiveBufferSize" /> and
    /// <see cref="TcpTransportOptions.SendBufferSize" /> configures the respective socket properties.</summary>
    /// <param name="bufferSize">The buffer size to test with.</param>
    [TestCase(16 * 1024)]
    [TestCase(64 * 1024)]
    [TestCase(256 * 1024)]
    [TestCase(384 * 1024)]
    public void Configure_client_connection_buffer_size(int bufferSize)
    {
        // Act
        using TcpClientConnection connection = CreateTcpClientConnection(
            new TransportAddress { Host = "127.0.0.1" },
            options: new TcpClientTransportOptions
            {
                ReceiveBufferSize = bufferSize,
                SendBufferSize = bufferSize,
            });

        // Assert
        // The OS might allocate more space than the requested size.
        Assert.That(connection.Socket.SendBufferSize, Is.GreaterThanOrEqualTo(bufferSize));
        Assert.That(connection.Socket.ReceiveBufferSize, Is.GreaterThanOrEqualTo(bufferSize));

        // But ensure it doesn't allocate too much as well
        if (OperatingSystem.IsLinux())
        {
            // Linux allocates twice the size.
            Assert.That(connection.Socket.SendBufferSize, Is.LessThanOrEqualTo(2.5 * bufferSize));
            Assert.That(connection.Socket.ReceiveBufferSize, Is.LessThanOrEqualTo(2.5 * bufferSize));
        }
        else
        {
            // Windows typically allocates the requested size and macOS allocates a little more than the
            // requested size.
            Assert.That(connection.Socket.SendBufferSize, Is.LessThanOrEqualTo(1.5 * bufferSize));
            Assert.That(connection.Socket.ReceiveBufferSize, Is.LessThanOrEqualTo(1.5 * bufferSize));
        }
    }

    /// <summary>Verifies that setting the <see cref="TcpClientTransportOptions.LocalNetworkAddress" /> properties, sets
    /// the socket local server address.</summary>
    [Test]
    public void Configure_client_connection_local_network_address()
    {
        using TcpClientConnection connection = CreateTcpClientConnection(
            new TransportAddress { Host = "127.0.0.1" },
            options: new TcpClientTransportOptions
            {
                LocalNetworkAddress = new IPEndPoint(IPAddress.Loopback, 10000),
            });

        Assert.That(connection.Socket.LocalEndPoint, Is.InstanceOf<IPEndPoint>());
        var localEndpoint = (IPEndPoint)connection.Socket.LocalEndPoint!;
        Assert.That(localEndpoint.Port, Is.EqualTo(10000));
        Assert.That(
            localEndpoint.Address,
            Is.EqualTo(localEndpoint.Address.IsIPv4MappedToIPv6
                ? IPAddress.Parse("::ffff:127.0.0.1")
                : IPAddress.Loopback));
    }

    /// <summary>Verifies that setting <see cref="TcpTransportOptions.ReceiveBufferSize" /> and
    /// <see cref="TcpTransportOptions.SendBufferSize" /> configures the respective socket properties.</summary>
    /// <param name="bufferSize">The buffer size to test with.</param>
    [TestCase(16 * 1024)]
    [TestCase(64 * 1024)]
    [TestCase(256 * 1024)]
    [TestCase(384 * 1024)]
    public async Task Configure_server_connection_buffer_size(int bufferSize)
    {
        // Arrange
        await using IListener<IDuplexConnection> listener = CreateTcpListener(
            options: new TcpServerTransportOptions
            {
                ReceiveBufferSize = bufferSize,
                SendBufferSize = bufferSize,
            });
        Task<(IDuplexConnection Connection, EndPoint RemoteNetworkAddress)> acceptTask = listener.AcceptAsync(default);

        IDuplexClientTransport clientTransport = new TcpClientTransport(
            new TcpClientTransportOptions());

        using TcpClientConnection clientConnection = CreateTcpClientConnection(listener.TransportAddress);
        await clientConnection.ConnectAsync(default);

        // Act
        using var serverConnection = (TcpServerConnection)(await acceptTask).Connection;

        // Assert
        // The OS might allocate more space than the requested size.
        Assert.That(serverConnection.Socket.SendBufferSize, Is.GreaterThanOrEqualTo(bufferSize));
        Assert.That(serverConnection.Socket.ReceiveBufferSize, Is.GreaterThanOrEqualTo(bufferSize));

        // But ensure it doesn't allocate too much as well
        if (OperatingSystem.IsMacOS())
        {
            // macOS appears to have a low limit of a little more than 256KB for the receive buffer and
            // 64KB for the send buffer.
            Assert.That(
                serverConnection.Socket.SendBufferSize,
                Is.LessThanOrEqualTo(1.5 * Math.Max(bufferSize, 64 * 1024)));
            Assert.That(
                serverConnection.Socket.ReceiveBufferSize,
                Is.LessThanOrEqualTo(1.5 * Math.Max(bufferSize, 256 * 1024)));
        }
        else if (OperatingSystem.IsLinux())
        {
            // Linux allocates twice the size
            Assert.That(serverConnection.Socket.SendBufferSize, Is.LessThanOrEqualTo(2.5 * bufferSize));
            Assert.That(serverConnection.Socket.ReceiveBufferSize, Is.LessThanOrEqualTo(2.5 * bufferSize));
        }
        else
        {
            Assert.That(serverConnection.Socket.SendBufferSize, Is.LessThanOrEqualTo(1.5 * bufferSize));
            Assert.That(serverConnection.Socket.ReceiveBufferSize, Is.LessThanOrEqualTo(1.5 * bufferSize));
        }
    }

    /// <summary>Verifies that setting the <see cref="TcpServerTransportOptions.ListenBacklog" /> configures the
    /// socket listen backlog.</summary>
    [Test]
    public async Task Configure_server_connection_listen_backlog()
    {
        ListenBacklogSupport.IgnoreTestIfNotHonored();

        // Arrange
        const int backlog = 18;
        const int hardLimit = 50;

        await using IListener<IDuplexConnection> listener = CreateTcpListener(
            options: new TcpServerTransportOptions
            {
                ListenBacklog = backlog
            });

        IDuplexClientTransport clientTransport = new TcpClientTransport(new TcpClientTransportOptions());

        var connections = new List<IDuplexConnection>();

        // Act
        while (connections.Count < hardLimit)
        {
            using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
            try
            {
                IDuplexConnection clientConnection = clientTransport.CreateConnection(
                    listener.TransportAddress,
                    new DuplexConnectionOptions(),
                    null);
                await clientConnection.ConnectAsync(source.Token);
                connections.Add(clientConnection);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        // Assert
        Assert.That(connections, Has.Count.GreaterThanOrEqualTo(backlog));

        // The OS may allow a few more connections than specified by the ListenBacklog. This test ensures that
        // Socket.Listen was called with the ListenBacklog value set in TcpServerTransportOptions.
        Assert.That(connections, Has.Count.LessThan(hardLimit));

        foreach (IDisposable connection in connections)
        {
            connection.Dispose();
        }
    }

    /// <summary>Verifies that accepting a connection the peer reset before it was accepted either succeeds or fails
    /// with <see cref="IceRpcError.ConnectionAborted" />. On macOS, the accepted socket has no peer address.</summary>
    [Test]
    public async Task Accept_connection_reset_by_the_peer_before_accept()
    {
        Ipv6SupportFixture.FixtureSetUp();

        // Arrange
        await using IListener<IDuplexConnection> listener = CreateTcpListener(
            new TransportAddress { Host = "::1", Port = 0 });

        using var socket = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp)
        {
            // Closing the socket sends a RST instead of a FIN.
            LingerState = new LingerOption(enable: true, seconds: 0)
        };
        await socket.ConnectAsync(IPAddress.IPv6Loopback, listener.TransportAddress.Port);
        socket.Close();

        // Act
        IceRpcException? exception = null;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            (IDuplexConnection connection, EndPoint _) = await listener.AcceptAsync(cts.Token);
            connection.Dispose();
        }
        catch (IceRpcException ex)
        {
            exception = ex;
        }

        // Assert
        Assert.That(exception?.IceRpcError, Is.Null.Or.EqualTo(IceRpcError.ConnectionAborted));
    }

    /// <summary>Verifies that using a DNS name for a TCP listener server address fails with <see
    /// cref="NotSupportedException" /> exception.</summary>
    [Test]
    public void DNS_name_cannot_be_used_in_a_tcp_listener_server_address()
    {
        // Arrange
        var transportAddress = new TransportAddress { Host = "foo" };

        // Act/Assert
        Assert.Throws<ArgumentException>(() => CreateTcpListener(transportAddress));
    }

    /// <summary>Verifies that the client connect call on a tls connection fails with
    /// <see cref="OperationCanceledException" /> when the cancellation token is canceled.</summary>
    [Test]
    public async Task Tls_client_connect_operation_canceled_exception()
    {
        // Arrange

        using var cts = new CancellationTokenSource();
        await using IListener<IDuplexConnection> listener = CreateTcpListener(
            authenticationOptions: DefaultSslServerAuthenticationOptions);

        using TcpClientConnection clientConnection = CreateTcpClientConnection(
            listener.TransportAddress,
            authenticationOptions:
                new SslClientAuthenticationOptions
                {
                    RemoteCertificateValidationCallback = (sender, certificate, chain, sslPolicyErrors) => false
                });

        Task<TransportConnectionInformation> clientConnectTask = clientConnection.ConnectAsync(cts.Token);

        using IDuplexConnection serverConnection = (await listener.AcceptAsync(default)).Connection;
        cts.Cancel();
        var serverConnectTask = serverConnection.ConnectAsync(CancellationToken.None);

        // Act/Assert
        Assert.That(async () => await clientConnectTask, Throws.InstanceOf<OperationCanceledException>());
        clientConnection.Dispose();
        Assert.That(async () => await serverConnectTask, Throws.InstanceOf<IceRpcException>());
    }

    [Test]
    public async Task Tcp_transport_connection_information([Values] bool tls)
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await using IListener<IDuplexConnection> listener = CreateTcpListener(
            authenticationOptions: tls ? DefaultSslServerAuthenticationOptions : null);

        using TcpClientConnection clientConnection = CreateTcpClientConnection(
            listener.TransportAddress,
            authenticationOptions: tls ? DefaultSslClientAuthenticationOptions : null);

        Task<TransportConnectionInformation> connectTask = clientConnection.ConnectAsync(default);
        IDuplexConnection serverConnection = (await listener.AcceptAsync(default)).Connection;
        Task<TransportConnectionInformation> serverConnectTask = serverConnection.ConnectAsync(cts.Token);

        // Act
        var transportConnectionInformation = await connectTask;
        await serverConnectTask;

        // Assert
        Assert.That(transportConnectionInformation.LocalNetworkAddress, Is.TypeOf<IPEndPoint>());
        Assert.That(
            transportConnectionInformation.LocalNetworkAddress?.AddressFamily,
            Is.EqualTo(AddressFamily.InterNetwork));
        var endPoint = (IPEndPoint?)transportConnectionInformation.LocalNetworkAddress;
        Assert.That(endPoint?.Address, Is.EqualTo(IPAddress.Loopback));
        Assert.That(transportConnectionInformation.RemoteNetworkAddress, Is.TypeOf<IPEndPoint>());
        endPoint = (IPEndPoint?)transportConnectionInformation.RemoteNetworkAddress;
        Assert.That(endPoint?.Address, Is.EqualTo(IPAddress.Loopback));
        Assert.That(
            transportConnectionInformation.RemoteCertificate,
            Is.EqualTo(tls ? DefaultSslServerAuthenticationOptions.ServerCertificate : null));
    }

    /// <summary>Verifies that a ssl client can connect to a server whose host name has non-ASCII characters.</summary>
    [Test]
    // If the operating system does not resolve the host name, the client fails to connect and AcceptAsync never
    // completes.
    [CancelAfter(120_000)]
    public async Task Ssl_client_connects_to_host_with_non_ascii_characters(CancellationToken cancellationToken)
    {
        Ipv6SupportFixture.FixtureSetUp();

        // Arrange
        await using IListener<IDuplexConnection> listener = CreateTcpListener(
            new TransportAddress { Host = "::1", Port = 0 },
            authenticationOptions: DefaultSslServerAuthenticationOptions);

        // The operating system resolves a name in the localhost domain to the loopback addresses.
        using TcpClientConnection clientConnection = CreateTcpClientConnection(
            listener.TransportAddress with { Host = "münchen.localhost" }, // cspell:disable-line
            authenticationOptions: DefaultSslClientAuthenticationOptions);

        // Act
        Task<TransportConnectionInformation> connectTask = clientConnection.ConnectAsync(cancellationToken);
        using IDuplexConnection serverConnection = (await listener.AcceptAsync(cancellationToken)).Connection;
        Task<TransportConnectionInformation> serverConnectTask = serverConnection.ConnectAsync(cancellationToken);

        // Assert
        Assert.That(async () => await connectTask, Throws.Nothing);
        Assert.That(async () => await serverConnectTask, Throws.Nothing);

        // Make sure we converted the target host name to ASCII: with a name in the localhost domain, the client
        // connects without this conversion too.
        Assert.That(
            clientConnection.SslStream?.TargetHostName,
            Is.EqualTo("xn--mnchen-3ya.localhost")); // cspell:disable-line
    }

    /// <summary>Verifies that a ssl client fails to connect to a tcp server.</summary>
    [Test]
    public async Task Ssl_client_fails_to_connect_to_tcp_server()
    {
        // Arrange
        await using IListener<IDuplexConnection> listener = CreateTcpListener();

        using TcpClientConnection clientConnection = CreateTcpClientConnection(
            listener.TransportAddress,
            authenticationOptions: DefaultSslClientAuthenticationOptions);

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        // Act/Assert
        Assert.That(
            async () => await clientConnection.ConnectAsync(cts.Token),
            Throws.Exception.InstanceOf<OperationCanceledException>().Or.TypeOf<IceRpcException>());
    }

    [TestCase(null)]
    [TestCase("tcp")]
    public void Create_connection_to_valid_tcp_address(string? transportName) =>
        Assert.That(
            () =>
                new TcpClientTransport().CreateConnection(
                    new TransportAddress { Host = "127.0.0.1", Port = 0, TransportName = transportName },
                    new DuplexConnectionOptions(),
                    clientAuthenticationOptions: null).Dispose(),
            Throws.Nothing);

    [Test]
    public void Create_connection_to_valid_ssl_address() =>
        Assert.That(
            () =>
                new TcpClientTransport().CreateConnection(
                    new TransportAddress { Host = "127.0.0.1", Port = 0, TransportName = "ssl" },
                    new DuplexConnectionOptions(),
                    clientAuthenticationOptions: new SslClientAuthenticationOptions
                    {
                        ApplicationProtocols = [new SslApplicationProtocol("ice")]
                    }).Dispose(),
            Throws.Nothing);

    [TestCase(null)]
    [TestCase("tcp")]
    public void Listen_on_valid_tcp_address(string? transportName) =>
        Assert.That(
            async () =>
                await new TcpServerTransport().Listen(
                    new TransportAddress { Host = "127.0.0.1", Port = 0, TransportName = transportName },
                    new DuplexConnectionOptions(),
                    serverAuthenticationOptions: DefaultSslServerAuthenticationOptions).DisposeAsync(),
            Throws.Nothing);

    [Test]
    public void Listen_on_valid_ssl_address() =>
        Assert.That(
            async () =>
                await new TcpServerTransport().Listen(
                    new TransportAddress { Host = "127.0.0.1", Port = 0, TransportName = "ssl" },
                    new DuplexConnectionOptions(),
                    serverAuthenticationOptions: DefaultSslServerAuthenticationOptionsWithIceAlpn).DisposeAsync(),
            Throws.Nothing);

    [TestCase("foo", typeof(NotSupportedException))]
    [TestCase("ssl", typeof(ArgumentNullException))] // ssl without authentication options
    public void Create_connection_to_invalid_tcp_transport_address_fails(string transportName, Type exceptionType) =>
        Assert.That(
            () => new TcpClientTransport().CreateConnection(
                new TransportAddress { Host = "127.0.0.1", Port = 0, TransportName = transportName },
                new DuplexConnectionOptions(),
                clientAuthenticationOptions: null),
            Throws.InstanceOf(exceptionType));

    [Test]
    public void Create_connection_to_host_without_ascii_form_fails() =>
        Assert.That(
            () => new TcpClientTransport().CreateConnection(
                new TransportAddress { Host = "münchen-", Port = 0 }, // cspell:disable-line
                new DuplexConnectionOptions(),
                clientAuthenticationOptions: null),
            Throws.TypeOf<ArgumentException>());

    [Test]
    public void Create_connection_to_tcp_transport_address_with_params_fails() =>
        Assert.That(
            () => new TcpClientTransport().CreateConnection(
                new TransportAddress
                {
                    Host = "127.0.0.1",
                    Port = 0,
                    Params = new Dictionary<string, string> { ["x"] = "" }.ToImmutableDictionary()
                },
                new DuplexConnectionOptions(),
                clientAuthenticationOptions: null),
            Throws.TypeOf<ArgumentException>());

    [TestCase("foo", typeof(NotSupportedException))]
    [TestCase("ssl", typeof(NotSupportedException))] // ssl without Ice ALPN
    public void Listen_on_invalid_tcp_transport_address_fails(string transportName, Type exceptionType) =>
        Assert.That(
            () => new TcpServerTransport().Listen(
                new TransportAddress { Host = "127.0.0.1", Port = 0, TransportName = transportName },
                new DuplexConnectionOptions(),
                serverAuthenticationOptions: DefaultSslServerAuthenticationOptions),
            Throws.InstanceOf(exceptionType));

    [Test]
    public void Listen_on_tcp_transport_address_with_params_fails() =>
        Assert.That(
            () => new TcpServerTransport().Listen(
                new TransportAddress
                {
                    Host = "127.0.0.1",
                    Port = 0,
                    Params = new Dictionary<string, string> { ["z"] = "" }.ToImmutableDictionary()
                },
                new DuplexConnectionOptions(),
                serverAuthenticationOptions: DefaultSslServerAuthenticationOptions),
            Throws.TypeOf<ArgumentException>());

    [Test]
    public void Listen_on_dns_name_fails() =>
        Assert.That(
            () => new TcpServerTransport().Listen(
                new TransportAddress { Host = "localhost", Port = 0 },
                new DuplexConnectionOptions(),
                serverAuthenticationOptions: DefaultSslServerAuthenticationOptions),
            Throws.TypeOf<ArgumentException>());

    /// <summary>Verifies that the server connect call on a tls connection fails if the client previously disposed its
    /// connection. For tcp connections the server connect call is non-op.</summary>
    [Test]
    public async Task Tls_server_connection_connect_fails_exception()
    {
        // Arrange
        await using IListener<IDuplexConnection> listener =
            CreateTcpListener(authenticationOptions: DefaultSslServerAuthenticationOptions);
        using TcpClientConnection clientConnection =
            CreateTcpClientConnection(
                listener.TransportAddress,
                authenticationOptions: DefaultSslClientAuthenticationOptions);

        Task<(IDuplexConnection Connection, EndPoint RemoteNetworkAddress)> acceptTask = listener.AcceptAsync(default);
        // We don't use clientConnection.ConnectAsync() here as this would start the TLS handshake
        await clientConnection.Socket.ConnectAsync(new DnsEndPoint(
            listener.TransportAddress.Host,
            listener.TransportAddress.Port));
        IDuplexConnection serverConnection = (await acceptTask).Connection;
        clientConnection.Dispose();

        // Act/Assert
        IceRpcException exception = await Assert.ThrowsAsync<IceRpcException>(
            async () => await serverConnection.ConnectAsync(default));
        Assert.That(
            exception.IceRpcError,
            Is.EqualTo(IceRpcError.ConnectionAborted),
            $"The test failed with an unexpected IceRpcError {exception}");
    }

    /// <summary>Verifies that the server connect call on a tls connection fails with
    /// <see cref="OperationCanceledException" /> when the cancellation token is canceled.</summary>
    [Test]
    public async Task Tls_server_connect_operation_canceled_exception()
    {
        // Arrange
        await using IListener<IDuplexConnection> listener = CreateTcpListener(
            authenticationOptions: new SslServerAuthenticationOptions
            {
                ServerCertificate = X509CertificateLoader.LoadPkcs12FromFile(
                    "server.p12",
                    password: null,
                    keyStorageFlags: X509KeyStorageFlags.Exportable),
                RemoteCertificateValidationCallback = (sender, certificate, chain, sslPolicyErrors) => false
            });

        using TcpClientConnection clientConnection = CreateTcpClientConnection(
            listener.TransportAddress,
            authenticationOptions: DefaultSslClientAuthenticationOptions);

        Task<TransportConnectionInformation> clientConnectTask = clientConnection.ConnectAsync(default);
        IDuplexConnection serverConnection = (await listener.AcceptAsync(default)).Connection;
        Task<TransportConnectionInformation> serverConnectTask =
            serverConnection.ConnectAsync(new CancellationToken(canceled: true));

        // Act/Assert
        Assert.That(async () => await serverConnectTask, Throws.InstanceOf<OperationCanceledException>());
        serverConnection.Dispose();
        Assert.That(async () => await clientConnectTask, Throws.InstanceOf<IceRpcException>());
    }

    private static IListener<IDuplexConnection> CreateTcpListener(
        TransportAddress? transportAddress = null,
        TcpServerTransportOptions? options = null,
        SslServerAuthenticationOptions? authenticationOptions = null)
    {
        IDuplexServerTransport serverTransport = new TcpServerTransport(options ?? new());
        return serverTransport.Listen(
            transportAddress ?? new TransportAddress { Host = "127.0.0.1", Port = 0 },
            new DuplexConnectionOptions(),
            authenticationOptions);
    }

    private static TcpClientConnection CreateTcpClientConnection(
        TransportAddress transportAddress,
        TcpClientTransportOptions? options = null,
        SslClientAuthenticationOptions? authenticationOptions = null)
    {
        IDuplexClientTransport transport = new TcpClientTransport(options ?? new());
        return (TcpClientConnection)transport.CreateConnection(
            transportAddress,
            new DuplexConnectionOptions(),
            authenticationOptions);
    }
}
