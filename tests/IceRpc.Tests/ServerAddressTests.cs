// Copyright (c) ZeroC, Inc.

using NUnit.Framework;

namespace IceRpc.Tests;

[Parallelizable(scope: ParallelScope.All)]
public class ServerAddressTests
{
    /// <summary>Provides test case data for
    /// <see cref="Create_server_address_from_valid_uri(Uri, string, ushort, string?, IDictionary{string, string})" />
    /// test.</summary>
    private static IEnumerable<TestCaseData> ServerAddressUriSource
    {
        get
        {
            foreach ((Uri uri,
                      string host,
                      ushort port,
                      string? transport,
                      IDictionary<string, string>? parameters) in _validServerAddress)
            {
                yield return new TestCaseData(
                    uri,
                    host,
                    port,
                    transport,
                    parameters ?? new Dictionary<string, string>());
            }
        }
    }

    /// <summary>Provides test case data for <see cref="Convert_an_server_address_into_a_string(Uri)" /> test.</summary>
    private static IEnumerable<TestCaseData> ServerAddressToStringSource
    {
        get
        {
            foreach ((Uri uri, string _, ushort _, string? _, IDictionary<string, string>? _) in _validServerAddress)
            {
                yield return new TestCaseData(uri);
            }
        }
    }

    /// <summary>A collection of valid server address strings with its expected host, port, transport and parameters.
    /// </summary>
    private static readonly (Uri Uri, string Host, ushort Port, string? Transport, IDictionary<string, string>? Parameters)[] _validServerAddress =
        new (Uri, string, ushort, string?, IDictionary<string, string>?)[]
        {
            (new Uri("icerpc://host:10000"), "host", 10000, null, null),
            (new Uri("icerpc://host:10000?transport=foobar"), "host", 10000, "foobar", null),
            (new Uri("icerpc://host"), "host", 4062, null, null),
            (new Uri("icerpc://[::0]"), "::", 4062, null, null),
            (new Uri("ice://[::0]?foo=bar&xyz=true"),
             "::",
             4061,
             null,
             new Dictionary<string, string>() { ["foo"] = "bar", ["xyz"] = "true" }),
            (new Uri("ice://[::0]?xyz=false&foo=&b="),
             "::",
             4061,
             null,
             new Dictionary<string, string>() { ["xyz"] = "false", ["foo"] = "", ["b"] = "" }),
            (new Uri("ice://host:10000?xyz=foo"),
             "host",
             10000,
             null,
             new Dictionary<string, string> { ["xyz"] = "foo" }),
            (new Uri("icerpc://host:10000?transport=coloc"), "host", 10000, "coloc", null),
            (new Uri("ice://localhost?transport=tcp"), "localhost", 4061, "tcp", null),
            (new Uri("ice://host:10000"), "host", 10000, null, null),
            (new Uri("ice://host:10000?xyz"),
             "host",
             10000,
             null,
             new Dictionary<string, string> { ["xyz"] = "" }),
            (new Uri("ice://host:10000?xyz&adapter-id=ok"),
             "host",
             10000,
             null,
             new Dictionary<string, string> { ["xyz"] = "", ["adapter-id"] = "ok" }),
            (new Uri("IceRpc://host:10000"), "host", 10000, null, null),
        };

    /// <summary>Verifies that a server address can be correctly converted into a string.</summary>
    /// <param name="uri1">The server address URI to test.</param>
    [Test]
    [TestCaseSource(nameof(ServerAddressToStringSource))]
    public void Convert_an_server_address_into_a_string(Uri uri1)
    {
        var serverAddress1 = new ServerAddress(uri1);

        string str2 = serverAddress1.ToString();

        Assert.That(serverAddress1, Is.EqualTo(new ServerAddress(new Uri(str2))));
    }

    /// <summary>Verifies that the properties of a default constructed server address have the expected default values.
    /// </summary>
    [Test]
    public void ServerAddress_default_values()
    {
        var serverAddress = new ServerAddress();

        Assert.That(serverAddress.Protocol, Is.EqualTo(Protocol.IceRpc));
        Assert.That(serverAddress.Host, Is.EqualTo("::0"));
        Assert.That(serverAddress.Port, Is.EqualTo(Protocol.IceRpc.DefaultPort));
        Assert.That(serverAddress.Transport, Is.Null);
        Assert.That(serverAddress.Params, Has.Count.EqualTo(0));
    }

    /// <summary>Verifies that ServerAddress's constructor fails when a URI is not a valid server address.</summary>
    [TestCase("icerpc://host:10000/category/name")] // unexpected path
    [TestCase("icerpc://host:10000#fragment")] // unexpected fragment
    [TestCase("icerpc://host:10000?alt-server=host2")] // alt-server is service address only
    [TestCase("icerpc://host:10000?=bar")] // empty param name
    [TestCase("icerpc://host:10000?foo=bar")] // icerpc server address parameter
    [TestCase("icerpc://host:10000?transport=tcp&transport=quic")] // duplicate transport
    [TestCase("icerpc://host:10000??transport=tcp")] // parameter name starts with ?
    [TestCase("icerpc://host:10000?transport=")] // empty transport name
    [TestCase("icerpc://host:10000?transport=tcp$foo")] // invalid character in transport name
    [TestCase("icerpc://host:10000?transport=tcp,quic")] // invalid character in transport name
    [TestCase("ice://host:10000?foo=bar&foo=baz")] // duplicate parameter
    [TestCase("ice://host:10000?foo$bar=baz")] // invalid character in parameter name
    [TestCase("ice://host:10000?foo,bar=baz")] // invalid character in parameter name
    [TestCase("ice://host:10000? =bar")] // invalid character in parameter name
    [TestCase("ice://host:10000?foo%20bar=baz")] // invalid character in parameter name
    [TestCase("icerpc:///foo")] // path, empty authority
    [TestCase("icerpc:///")] // empty authority
    [TestCase("icerpc://")] // empty authority
    [TestCase("icerpc://_host:10000")] // invalid host
    [TestCase("icerpc://-host:10000")] // invalid host
    [TestCase("icerpc:/foo")] // no authority
    [TestCase("icerpc:")] // no authority
    [TestCase("foo://host:10000")] // protocol not supported
    [TestCase("icerpc://user:password@host:10000")] // bad user-info
    public void Cannot_create_server_address_from_non_server_address_uri(Uri uri) =>
        Assert.Catch<ArgumentException>(() => new ServerAddress(uri));

    /// <summary>Verifies that a server address can be created from a URI.</summary>
    /// <param name="uri">The server address URI.</param>
    /// <param name="host">The expected host for the new server address.</param>
    /// <param name="port">The expected port for the new server address.</param>
    /// <param name="transport">The expected transport for the new server address.</param>
    /// <param name="parameters">The expected parameters for the new server address.</param>
    [Test]
    [TestCaseSource(nameof(ServerAddressUriSource))]
    public void Create_server_address_from_valid_uri(
        Uri uri,
        string host,
        ushort port,
        string? transport,
        IDictionary<string, string> parameters)
    {
        var serverAddress = new ServerAddress(uri);

        Assert.That(serverAddress.Host, Is.EqualTo(host));
        Assert.That(serverAddress.Port, Is.EqualTo(port));
        Assert.That(serverAddress.Transport, Is.EqualTo(transport));
        Assert.That(serverAddress.Params, Is.EquivalentTo(parameters));
    }

    /// <summary>Verifies that setting the host works with a supported host name.</summary>
    /// <param name="host">The value to set the <see cref="ServerAddress.Host" /> property to.</param>
    [TestCase("localhost")]
    [TestCase("Hello.ZeroC.com")]
    [TestCase("::1")]
    [TestCase("0:0:0:0:0:0:0:1")]
    public void Setting_the_server_address_host(string host)
    {
        var serverAddress = new ServerAddress(new Uri("icerpc://localhost"));

        serverAddress = serverAddress with { Host = host };

        Assert.That(serverAddress.Host, Is.EqualTo(host));
    }

    /// <summary>Verifies that the URI of a server address has the host in its canonical form, whatever the spelling
    /// of the host in the server address.</summary>
    /// <param name="host">The value to set the <see cref="ServerAddress.Host" /> property to.</param>
    /// <param name="expected">The expected string for the server address.</param>
    [TestCase("localhost", "icerpc://localhost")]
    [TestCase("Hello.ZeroC.com", "icerpc://hello.zeroc.com")]
    [TestCase("München.DE", "icerpc://xn--mnchen-3ya.de")] // cspell:disable-line
    [TestCase("127.0.0.1", "icerpc://127.0.0.1")]
    [TestCase("::1", "icerpc://[::1]")]
    [TestCase("::0", "icerpc://[::]")]
    [TestCase("0:0:0:0:0:0:0:1", "icerpc://[::1]")]
    [TestCase("2001:DB8:0:0:0:0:0:1", "icerpc://[2001:db8::1]")]
    [TestCase("fe80::1%en0", "icerpc://[fe80::1%en0]")]
    [TestCase("FE80:0:0:0:0:0:0:1%en0", "icerpc://[fe80::1%en0]")]
    public void Server_address_uri_has_the_host_in_canonical_form(string host, string expected)
    {
        var serverAddress = new ServerAddress { Host = host };

        Assert.That(serverAddress.ToString(), Is.EqualTo(expected));
    }

    [Test]
    public void Construction_with_unsupported_protocol_fails()
    {
        // Arrange
        var uri = new Uri("http://foo");

        // Act / Assert
        Assert.Throws<ArgumentException>(() => new ServerAddress(uri));
    }

    [Test]
    public void Construction_with_relative_uri_fails()
    {
        // Arrange
        var relativeUri = new Uri("foo", UriKind.Relative);

        // Act / Assert
        Assert.Throws<ArgumentException>(() => new ServerAddress(relativeUri));
    }

    [Test]
    public void To_uri_round_trips_the_constructor_uri()
    {
        // Arrange
        var uri = new Uri("icerpc://bar:1234");
        var serverAddress = new ServerAddress(uri);

        // Act
        var result = serverAddress.ToUri();

        // Assert
        Assert.That(result, Is.EqualTo(uri));
    }

    [Test]
    public void To_uri_reflects_an_updated_property()
    {
        // Arrange
        var serverAddress = new ServerAddress(new Uri("icerpc://localhost"));
        serverAddress = serverAddress with { Host = "foo" };

        // Act
        var serverAddressUri = serverAddress.ToUri();

        // Assert
        Assert.That(serverAddressUri.Scheme, Is.EqualTo("icerpc"));
        Assert.That(serverAddressUri.Host, Is.EqualTo("foo"));
    }

    /// <summary>Verifies that setting the server address parameters works.</summary>
    /// <param name="name">The name of the server address parameter to set.</param>
    /// <param name="value">The value of the server address parameter to set.</param>
    [TestCase("name", "value")]
    [TestCase("My-name_2.0", "value%25[]@!")]
    [TestCase("name", "a$b,c&d#e f")]
    [TestCase("name", "café")]
    public void Setting_the_server_address_params(string name, string value)
    {
        var serverAddress = new ServerAddress(new Uri("ice://localhost"));

        serverAddress = serverAddress with { Params = serverAddress.Params.Add(name, value) };

        Assert.That(serverAddress.Params.ContainsKey(name), Is.True);
        Assert.That(serverAddress.Params[name], Is.EqualTo(value));
    }

    /// <summary>Verifies that the value of a server address parameter is percent-decoded when the server address is
    /// created from a URI, and percent-encoded in the URI of the server address.</summary>
    /// <param name="serverAddress">The server address, created from a URI.</param>
    /// <param name="value">The expected value of the <c>foo</c> parameter.</param>
    /// <param name="expected">The expected string for the server address.</param>
    [TestCase("ice://host?foo=a%20b", "a b", "ice://host?foo=a%20b")]
    [TestCase("ice://host?foo=a%24b%2Cc%26d%23e%25f", "a$b,c&d#e%f", "ice://host?foo=a%24b%2Cc%26d%23e%25f")]
    [TestCase("ice://host?foo=caf%C3%A9", "café", "ice://host?foo=caf%C3%A9")]
    [TestCase("ice://host?foo=a=b/c:d@e?f", "a=b/c:d@e?f", "ice://host?foo=a=b/c:d@e?f")]
    [TestCase("ice://host?foo=a$b,c", "a$b,c", "ice://host?foo=a%24b%2Cc")]
    [TestCase("ice://host?foo=a%3db%2fc", "a=b/c", "ice://host?foo=a=b/c")]
    [TestCase("ice://host?foo=[a]", "[a]", "ice://host?foo=%5Ba%5D")]
    public void Server_address_param_value_is_percent_encoded_only_in_uri(
        ServerAddress serverAddress,
        string value,
        string expected)
    {
        Assert.That(serverAddress.Params["foo"], Is.EqualTo(value));
        Assert.That(serverAddress.ToString(), Is.EqualTo(expected));
    }

    /// <summary>Verifies that trying to set the <see cref="ServerAddress.Host" /> to an invalid value throws
    /// <see cref="ArgumentException" /> and the <see cref="ServerAddress.Host" /> property remains unchanged.</summary>
    /// <param name="host">The invalid value for <see cref="ServerAddress.Host" /> property.</param>
    [TestCase("")]
    [TestCase("::1.2")]
    [TestCase("_host")]
    [TestCase("[::1]")]
    [TestCase("münchen-")] // no ASCII form - cspell:disable-line
    [TestCase("a\uFF0Fb")] // fullwidth solidus
    [TestCase("a\u3000b")] // ideographic space
    public void Setting_invalid_server_address_host_fails(string host)
    {
        var serverAddress = new ServerAddress(new Uri("icerpc://localhost"));

        Assert.Throws<ArgumentException>(() => _ = serverAddress with { Host = host });

        Assert.That(serverAddress.Host, Is.EqualTo("localhost"));
    }

    /// <summary>Verifies that trying to add an invalid server address parameter throws <see cref="ArgumentException" />
    /// and the <see cref="ServerAddress.Params" /> property remains unchanged.</summary>
    /// <param name="name">The server address parameter name.</param>
    /// <param name="value">The server address parameter value.</param>
    [TestCase("alt-server", "x")]
    [TestCase("", "value")]
    [TestCase(" name", "value")]
    [TestCase("na$me", "value")]
    [TestCase("na,me", "value")]
    [TestCase("name%23", "value")]
    [TestCase("name[]", "value")]
    public void Setting_invalid_server_address_params_fails(string name, string value)
    {
        var serverAddress = new ServerAddress(new Uri("ice://localhost"));

        Assert.Throws<ArgumentException>(() => _ = serverAddress with { Params = serverAddress.Params.Add(name, value) });

        Assert.That(serverAddress.Params, Has.Count.EqualTo(0));
    }

    /// <summary>Verifies that setting the transport works with a valid transport name.</summary>
    /// <param name="transport">The transport name.</param>
    [TestCase("tcp")]
    [TestCase("My-transport_2.0")]
    public void Setting_the_server_address_transport(string transport)
    {
        var serverAddress = new ServerAddress(new Uri("icerpc://localhost"));

        serverAddress = serverAddress with { Transport = transport };

        Assert.That(serverAddress.Transport, Is.EqualTo(transport));
    }

    /// <summary>Verifies that trying to set the <see cref="ServerAddress.Transport" /> to an invalid transport name
    /// throws <see cref="ArgumentException" /> and the <see cref="ServerAddress.Transport" /> property remains
    /// unchanged.</summary>
    /// <param name="transport">The invalid transport name.</param>
    [TestCase("")]
    [TestCase("tcp$foo")]
    [TestCase("tcp,quic")]
    [TestCase("tcp%20")]
    [TestCase("tcp=")]
    public void Setting_invalid_server_address_transport_fails(string transport)
    {
        var serverAddress = new ServerAddress(new Uri("icerpc://localhost"));

        Assert.Throws<ArgumentException>(() => _ = serverAddress with { Transport = transport });

        Assert.That(serverAddress.Transport, Is.Null);
    }

    /// <summary>Verifies that an icerpc server address cannot have parameters.</summary>
    [Test]
    public void Setting_params_on_an_icerpc_server_address_fails()
    {
        var serverAddress = new ServerAddress(new Uri("icerpc://localhost"));

        Assert.Throws<ArgumentException>(() => _ = serverAddress with { Params = serverAddress.Params.Add("name", "value") });

        Assert.That(serverAddress.Params, Has.Count.EqualTo(0));
    }

    [TestCase("ice://127.0.0.1?transport=foo&p=v&p1=v1", "ice://127.0.0.1:4061?p1=v1&transport=foo&p=v")]
    public void Server_address_equal(ServerAddress lhs, ServerAddress rhs) => Assert.That(lhs, Is.EqualTo(rhs));

    [TestCase("icerpc://127.0.0.1", "icerpc://localhost")]
    [TestCase("ice://127.0.0.1?transport=foo&p=v", "ice://127.0.0.1?transport=foo&p=v1")]
    public void Server_address_not_equal(ServerAddress lhs, ServerAddress rhs) => Assert.That(lhs, Is.Not.EqualTo(rhs));
}
