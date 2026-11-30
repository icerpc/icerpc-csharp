// Copyright (c) ZeroC, Inc.

using IceRpc.Features;
using IceRpc.Ice.Codec;
using IceRpc.Tests.Common;
using NUnit.Framework;
using System;
using System.Threading;
using System.Threading.Tasks;
using ZeroC.Tests.Common;

namespace IceRpc.Ice.Generator.Tests;

/// <summary>Test encoding and decoding proxies generated from .ice definitions.</summary>
[Parallelizable(scope: ParallelScope.All)]
public partial class ProxyTests
{
    [Test]
    public void Proxy_has_default_service_path_with_ice_protocol()
    {
        // Arrange
        var proxy = new PingableProxy { Invoker = InvalidInvoker.Instance };

        // Assert
        Assert.That(proxy.ServiceAddress.Path, Is.EqualTo(PingableProxy.DefaultServicePath));
        Assert.That(proxy.ServiceAddress.Protocol, Is.EqualTo(Protocol.Ice));
    }

    /// <summary>Verifies that calling DecodeProxy correctly decodes a proxy.</summary>
    /// <param name="value">The service address of the proxy to encode.</param>
    /// <param name="expected">The expected URI string of the service address.</param>
    // cSpell:disable
    [TestCase("ice://host:10000/cat/name?transport=tcp", null)]
    [TestCase("ice://host:10000/cat/name?transport=ssl&t=30000&z", null)]
    [TestCase(
        "ice://host:10000/cat/name?t=infinite",
        "ice://host:10000/cat/name?t=-1&transport=tcp")]
    [TestCase(
        "ice://opaque/cat/name?transport=opaque&e=1.1&t=1&v=CTEyNy4wLjAuMeouAAAQJwAAAA==",
        "ice://127.0.0.1:12010/cat/name?transport=tcp&t=10000")]
    [TestCase(
        "ice://opaque/cat/name?transport=opaque&e=1.0&t=1&v=CTEyNy4wLjAuMeouAAAQJwAAAA==",
        "ice://127.0.0.1:12010/cat/name?transport=tcp&t=10000")]
    [TestCase("ice://opaque/cat/name?transport=opaque&t=0&v=1234", null)]
    [TestCase("ice://opaque/cat/name?transport=opaque&t=99&v=1234", null)]
    [TestCase("ice://opaque/cat/name?transport=opaque&e=1.0&t=99&v=1234", null)]
    [TestCase("ice:/cat/name?adapter-id=foo", null)]
    [TestCase("ice:/cat/name", null)]
    // cSpell:enable
    public void Decode_proxy(ServiceAddress value, ServiceAddress? expected)
    {
        // Arrange
        expected ??= value;
        var bufferWriter = new MemoryBufferWriter(new byte[256]);
        var encoder = new IceEncoder(bufferWriter);
        encoder.EncodeIceObjectProxy(new IceObjectProxy(InvalidInvoker.Instance, value));
        var sut = new IceDecoder(bufferWriter.WrittenMemory);

        // Act
        var decoded = sut.DecodePingableProxy();

        // Assert
        Assert.That(decoded?.ServiceAddress, Is.EqualTo(expected));
    }

    /// <summary>Verifies that proxies are correctly encoded.</summary>
    /// <param name="expected">The proxy to test with.</param>
    [TestCase("ice://host.zeroc.com/hello?transport=tcp")]
    [TestCase(null)]
    public void Decode_proxy(ServiceAddress? expected)
    {
        // Arrange
        var buffer = new MemoryBufferWriter(new byte[256]);
        var encoder = new IceEncoder(buffer);
        encoder.EncodeIceObjectProxy(
            expected is not null ? new IceObjectProxy(InvalidInvoker.Instance, expected) : null);
        var decoder = new IceDecoder(buffer.WrittenMemory);

        // Act
        AnotherPingableProxy? decoded = decoder.DecodeAnotherPingableProxy();

        // Assert
        Assert.That(decoded?.ServiceAddress, Is.EqualTo(expected));
    }

    [TestCase("ice://host/path?transport=opaque&t=-10")] // invalid value for t
    [TestCase("ice://host/path?transport=opaque&t=abc")] // invalid value for t
    [TestCase("ice://host/path?transport=opaque&v=1234")] // no t
    [TestCase("ice://host/path?transport=opaque&t=1&v=%1234")] // invalid value for v
    [TestCase("ice://host/path?transport=opaque&t=1")] // no v
    [TestCase("ice://host/path?transport=opaque&t=1&v=1234&foo=bar")] // unknown param
    [TestCase("ice://host/path?transport=opaque&e=2.0&t=1&v=1234")] // bad e
    public void Encode_invalid_opaque_proxy_fails(ServiceAddress serviceAddress) =>
        Assert.That(
            () =>
            {
                var bufferWriter = new MemoryBufferWriter(new byte[256]);
                var encoder = new IceEncoder(bufferWriter);
                encoder.EncodeIceObjectProxy(new IceObjectProxy(InvalidInvoker.Instance, serviceAddress));
            },
            Throws.TypeOf<FormatException>());

    [TestCase("ice://host:10000")]
    [TestCase("ice://host:10000/foo/")]
    public void Encode_proxy_with_null_identity_fails(ServiceAddress serviceAddress) =>
        Assert.That(
            () =>
            {
                var bufferWriter = new MemoryBufferWriter(new byte[256]);
                var encoder = new IceEncoder(bufferWriter);
                encoder.EncodeIceObjectProxy(new IceObjectProxy(InvalidInvoker.Instance, serviceAddress));
            },
            Throws.TypeOf<ArgumentException>());

    [Test]
    public void Encode_proxy_with_icerpc_service_address_fails() =>
        Assert.That(
            () =>
            {
                var bufferWriter = new MemoryBufferWriter(new byte[256]);
                var encoder = new IceEncoder(bufferWriter);
                encoder.EncodeIceObjectProxy(
                    new IceObjectProxy(InvalidInvoker.Instance, new Uri("icerpc://host:10000/hello")));
            },
            Throws.TypeOf<ArgumentException>());

    [Test]
    public void Encode_proxy_with_unsupported_transport_fails() =>
        Assert.That(
            () =>
            {
                var bufferWriter = new MemoryBufferWriter(new byte[256]);
                var encoder = new IceEncoder(bufferWriter);
                encoder.EncodeIceObjectProxy(
                    new IceObjectProxy(InvalidInvoker.Instance, new Uri("ice://host:10000/hello?transport=foo")));
            },
            Throws.TypeOf<ArgumentException>());

    [Test]
    public async Task Downcast_proxy_with_as_async_succeeds()
    {
        // Arrange
        var proxy = new MyBaseInterfaceProxy(new ColocInvoker(new MyDerivedInterfaceService()));

        // Act
        MyDerivedInterfaceProxy? derived = await proxy.AsAsync<MyDerivedInterfaceProxy>();

        // Assert
        Assert.That(derived, Is.Not.Null);
    }

    [Test]
    public async Task Downcast_proxy_with_as_async_fails()
    {
        // Arrange
        var proxy = new MyBaseInterfaceProxy(new ColocInvoker(new MyBaseInterfaceService()));

        // Act
        MyDerivedInterfaceProxy? derived = await proxy.AsAsync<MyDerivedInterfaceProxy>();

        // Assert
        Assert.That(derived, Is.Null);
    }

    /// <summary>Verifies that a proxy decoded from an incoming request has the invalid invoker by default.</summary>
    [Test]
    public async Task Proxy_decoded_from_an_incoming_request_has_invalid_invoker()
    {
        // Arrange
        var service = new SendProxyTestService();
        var proxy = new SendProxyTestProxy(new ColocInvoker(service));

        // Act
        await proxy.SendProxyAsync(proxy);

        // Assert
        Assert.That(service.ReceivedProxy, Is.Not.Null);
        Assert.That(service.ReceivedProxy!.Value.Invoker, Is.EqualTo(InvalidInvoker.Instance));
    }

    /// <summary>Verifies that the invoker of a proxy decoded from an incoming request can be set using the Ice
    /// feature.</summary>
    [Test]
    public async Task Proxy_decoded_from_an_incoming_request_can_have_invoker_set_through_an_ice_feature()
    {
        // Arrange
        var service = new SendProxyTestService();
        var router = new Router();
        router.Map(service);
        var pipeline = new Pipeline();
        var baseProxy = new SendProxyTestProxy(pipeline);
        router.UseFeature<IIceFeature>(new IceFeature(baseProxy: baseProxy));

        var proxy = new SendProxyTestProxy(new ColocInvoker(router));

        // Act
        await proxy.SendProxyAsync(proxy);

        // Assert
        Assert.That(service.ReceivedProxy, Is.Not.Null);
        Assert.That(service.ReceivedProxy!.Value.Invoker, Is.EqualTo(pipeline));
    }

    /// <summary>Verifies that a proxy decoded from an incoming response inherits the caller's invoker.</summary>
    [Test]
    public async Task Proxy_decoded_from_an_incoming_response_inherits_the_callers_invoker()
    {
        // Arrange
        IInvoker invoker = new ColocInvoker(new ReceiveProxyTestService());
        var proxy = new ReceiveProxyTestProxy(invoker);

        // Act
        ReceiveProxyTestProxy? received = await proxy.ReceiveProxyAsync();

        // Assert
        Assert.That(received, Is.Not.Null);
        Assert.That(received!.Value.Invoker, Is.EqualTo(invoker));
    }

    [Test]
    public async Task Send_tagged_proxy([Values] bool sendNullProxy)
    {
        // Arrange
        var service = new SendTaggedProxyTestService();
        var proxy = new SendTaggedProxyTestProxy(new ColocInvoker(service));

        // Act
        await proxy.SendTaggedProxyAsync(sendNullProxy ? null : proxy);

        // Assert
        Assert.That(service.ReceivedProxy, sendNullProxy ? Is.Null : Is.Not.Null);
    }

    [Service]
    private partial class MyBaseInterfaceService : IMyBaseInterfaceService, IIceObjectService
    {
    }

    [Service]
    private sealed partial class MyDerivedInterfaceService : MyBaseInterfaceService, IMyDerivedInterfaceService
    {
    }

    [Service]
    private sealed partial class ReceiveProxyTestService : IReceiveProxyTestService
    {
        public ValueTask<ReceiveProxyTestProxy?> ReceiveProxyAsync(
            IFeatureCollection features,
            CancellationToken cancellationToken) =>
            new(new ReceiveProxyTestProxy(InvalidInvoker.Instance, new Uri("ice:/hello")));
    }

    [Service]
    private sealed partial class SendProxyTestService : ISendProxyTestService
    {
        public SendProxyTestProxy? ReceivedProxy { get; private set; }

        public ValueTask SendProxyAsync(
            SendProxyTestProxy? proxy,
            IFeatureCollection features,
            CancellationToken cancellationToken)
        {
            ReceivedProxy = proxy;
            return default;
        }
    }

    [Service]
    private sealed partial class SendTaggedProxyTestService : ISendTaggedProxyTestService
    {
        public SendTaggedProxyTestProxy? ReceivedProxy { get; private set; }

        public ValueTask SendTaggedProxyAsync(
            SendTaggedProxyTestProxy? proxy,
            IFeatureCollection features,
            CancellationToken cancellationToken)
        {
            ReceivedProxy = proxy;
            return default;
        }
    }
}
