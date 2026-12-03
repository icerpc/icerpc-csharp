// Copyright (c) ZeroC, Inc.

using IceRpc.Internal;
using System.Buffers;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;
using System.Net;
using System.Text;

namespace IceRpc;

/// <summary>A server address specifies the address of the server-end of an ice or icerpc connection: a server listens
/// on a server address and a client establishes a connection to a server address.</summary>
// The properties of this struct are sorted in URI order.
[TypeConverter(typeof(ServerAddressTypeConverter))]
public readonly record struct ServerAddress
{
    /// <summary>Gets the protocol of this server address.</summary>
    /// <value>Either <see cref="Protocol.IceRpc" /> or <see cref="Protocol.Ice" />.</value>
    public Protocol Protocol { get; }

    /// <summary>Gets or initializes the host.</summary>
    /// <value>The host of this server address. Defaults to <c>::0</c> meaning that the server will listen on all the
    /// network interfaces. This default value is parsed into <see cref="IPAddress.IPv6Any" />.</value>
    /// <remarks>An IPv6 address has no brackets: <c>::1</c>, not <c>[::1]</c>.</remarks>
    public string Host
    {
        get => _host;

        init
        {
            _host = IsValidHost(value)
                ? value
                : throw new ArgumentException($"Cannot set {nameof(Host)} to '{value}'.", nameof(value));
        }
    }

    /// <summary>Gets or initializes the port number.</summary>
    /// <value>The port number of this server address. Defaults to <see cref="Protocol.DefaultPort" />.</value>
    public ushort Port
    {
        get => _port;

        init => _port = value;
    }

    /// <summary>Gets or initializes the transport.</summary>
    /// <value>The name of the transport, or <see langword="null"/> if the transport is unspecified. Defaults to
    /// <see langword="null"/>.</value>
    /// <remarks>A transport name consists of one or more ASCII letters, digits, <c>-</c>, <c>_</c> and <c>.</c>.
    /// </remarks>
    public string? Transport
    {
        get => _transport;

        init
        {
            _transport = value is null || IsValidName(value)
                ? value
                : throw new ArgumentException($"The value '{value}' is not valid transport name", nameof(value));
        }
    }

    /// <summary>Gets or initializes transport-specific parameters.</summary>
    /// <value>The server address parameters. Defaults to <see cref="ImmutableDictionary{TKey, TValue}.Empty" />.
    /// An icerpc server address has no parameters.</value>
    /// <remarks>A parameter name consists of one or more ASCII letters, digits, <c>-</c>, <c>_</c> and <c>.</c>. A
    /// parameter value is a plain string: it is percent-encoded only in the URI of this server address.</remarks>
    public ImmutableDictionary<string, string> Params
    {
        get => _params;

        init
        {
            try
            {
                Protocol.CheckServerAddressParams(value);
                CheckParams(value);
            }
            catch (FormatException exception)
            {
                throw new ArgumentException("Invalid parameters.", nameof(value), exception);
            }
            _params = value;
        }
    }

    /// <summary>Gets the mapping that gives the ASCII form of an internationalized DNS name.</summary>
    /// <remarks>Without the STD3 rules, the ASCII form of a name can have a URI delimiter: the fullwidth solidus
    /// (U+FF0F) gives <c>/</c>.</remarks>
    internal static IdnMapping IdnMapping { get; } = new() { UseStd3AsciiRules = true };

    private static readonly SearchValues<char> _validInName =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_.");

    private readonly string _host = "::0";
    private readonly ImmutableDictionary<string, string> _params = ImmutableDictionary<string, string>.Empty;
    private readonly ushort _port;
    private readonly string? _transport;

    /// <summary>Constructs a server address with default values.</summary>
    public ServerAddress()
        : this(Protocol.IceRpc)
    {
    }

    /// <summary>Constructs a server address from a supported protocol.</summary>
    /// <param name="protocol">The protocol.</param>
    public ServerAddress(Protocol protocol)
    {
        Protocol = protocol;
        _port = Protocol.DefaultPort;
        _transport = null;
    }

    /// <summary>Constructs a server address from a <see cref="Uri" />.</summary>
    /// <param name="uri">An absolute URI.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="uri" /> is not a valid server address URI.
    /// </exception>
    public ServerAddress(Uri uri)
    {
        if (!uri.IsAbsoluteUri)
        {
            throw new ArgumentException("Cannot create a server address from a relative URI.", nameof(uri));
        }

        Protocol = Protocol.TryParse(uri.Scheme, out Protocol? protocol)
            ? protocol
            : throw new ArgumentException($"Cannot create a server address with protocol '{uri.Scheme}'", nameof(uri));

        _host = uri.IdnHost;
        if (Uri.CheckHostName(_host) == UriHostNameType.Unknown)
        {
            throw new ArgumentException($"Cannot create a server address with host '{_host}'.", nameof(uri));
        }

        _port = uri.Port == -1 ? Protocol.DefaultPort : checked((ushort)uri.Port);

        if (uri.UserInfo.Length > 0)
        {
            throw new ArgumentException("Cannot create a server address with a user info.", nameof(uri));
        }

        if (uri.AbsolutePath.Length > 1)
        {
            throw new ArgumentException("Cannot create a server address with a path.", nameof(uri));
        }

        if (uri.Fragment.Length > 0)
        {
            throw new ArgumentException("Cannot create a server address with a fragment.", nameof(uri));
        }

        try
        {
            foreach ((string name, string value) in uri.ParseQuery())
            {
                switch (name)
                {
                    case "transport":
                        _transport = _transport is null
                            ? value
                            : throw new FormatException("Duplicate transport parameter.");
                        break;

                    case "alt-server":
                        throw new FormatException("A server address cannot have an alt-server parameter.");

                    default:
                        _params = _params.ContainsKey(name)
                            ? throw new FormatException($"Duplicate parameter '{name}'.")
                            : _params.Add(name, Uri.UnescapeDataString(value));
                        break;
                }
            }

            if (_transport is not null && !IsValidName(_transport))
            {
                throw new FormatException($"Invalid transport name '{_transport}'.");
            }
            CheckParams(_params);
            Protocol.CheckServerAddressParams(_params);
        }
        catch (FormatException exception)
        {
            throw new ArgumentException("Cannot parse query of server address URI.", nameof(uri), exception);
        }
    }

    /// <summary>Checks if this server address is equal to another server address.</summary>
    /// <param name="other">The other server address.</param>
    /// <returns><see langword="true" /> when the two server addresses have the same properties, including the same
    /// parameters; otherwise, <see langword="false" />.</returns>
    public bool Equals(ServerAddress other) =>
        Protocol == other.Protocol &&
        Host == other.Host &&
        Port == other.Port &&
        Transport == other.Transport &&
        Params.DictionaryEqual(other.Params);

    /// <summary>Computes the hash code for this server address.</summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode() => HashCode.Combine(Protocol, Host, Port, Transport, Params.Count);

    /// <summary>Converts this server address into a string.</summary>
    /// <returns>The URI of this server address. This URI has the host in its canonical form, whatever the spelling
    /// of <see cref="Host" />: a DNS name in lowercase, an internationalized name in its ASCII form, and an IPv6
    /// address in the form of RFC 5952.</returns>
    public override string ToString() => new StringBuilder().AppendServerAddress(this).ToString();

    /// <summary>Converts this server address into a URI.</summary>
    /// <returns>The URI.</returns>
    public Uri ToUri() => new(ToString(), UriKind.Absolute);

    /// <summary>Checks if <paramref name="host" /> is a host that a server address can hold and write in its URI: a
    /// DNS name or an IP address, without brackets.</summary>
    internal static bool IsValidHost(string host)
    {
        // CheckHostName accepts a bracketed IPv6 address.
        if (host.StartsWith('[', StringComparison.Ordinal) || Uri.CheckHostName(host) == UriHostNameType.Unknown)
        {
            return false;
        }
        else if (Ascii.IsValid(host))
        {
            return true;
        }
        else
        {
            // CheckHostName accepts an internationalized name that has no ASCII form, such as a name that ends with
            // a hyphen or has a fullwidth solidus.
            try
            {
                _ = IdnMapping.GetAscii(host);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }

    /// <summary>Checks that the parameter names are valid names other than <c>alt-server</c> and <c>transport</c>.
    /// </summary>
    /// <exception cref="FormatException">Thrown when a parameter name is invalid.</exception>
    private static void CheckParams(ImmutableDictionary<string, string> @params)
    {
        foreach (string name in @params.Keys)
        {
            if (!IsValidParamName(name))
            {
                throw new FormatException($"Invalid parameter name '{name}'.");
            }
        }
    }

    private static bool IsValidName(string name) =>
        name.Length > 0 && name.AsSpan().IndexOfAnyExcept(_validInName) == -1;

    private static bool IsValidParamName(string name) =>
        name != "alt-server" && name != "transport" && IsValidName(name);

    /// <summary>Constructs a server address from a protocol, a host, a port and parsed parameters, without parameter
    /// validation.</summary>
    /// <remarks>This constructor is used by the Ice decoder for server addresses.</remarks>
    internal ServerAddress(
        Protocol protocol,
        string host,
        ushort port,
        string? transport,
        ImmutableDictionary<string, string> serverAddressParams)
    {
        Protocol = protocol;
        _host = host;
        _port = port;
        _transport = transport;
        _params = serverAddressParams;
    }
}

/// <summary>Equality comparer for <see cref="ServerAddress" />.</summary>
public abstract class ServerAddressComparer : EqualityComparer<ServerAddress>
{
    /// <summary>Gets a server address comparer that compares all server address properties, except a transport mismatch
    /// where the transport of one of the server addresses is null results in equality.</summary>
    /// <value>A <see cref="ServerAddressComparer" /> instance that compares server address properties with the
    /// exception of the <see cref="ServerAddress.Transport" /> properties which are only compared if non-null.</value>
    public static ServerAddressComparer OptionalTransport { get; } = new OptionalTransportServerAddressComparer();

    private class OptionalTransportServerAddressComparer : ServerAddressComparer
    {
        public override bool Equals(ServerAddress x, ServerAddress y) =>
            x.Protocol == y.Protocol &&
            x.Host == y.Host &&
            x.Port == y.Port &&
            (x.Transport == y.Transport || x.Transport is null || y.Transport is null) &&
            x.Params.DictionaryEqual(y.Params);

        public override int GetHashCode(ServerAddress obj) =>
            HashCode.Combine(obj.Protocol, obj.Host, obj.Port, obj.Params.Count);
    }
}

/// <summary>The server address type converter specifies how to convert a string to a serverAddress. It's used by
/// sub-systems such as the Microsoft ConfigurationBinder to bind string values to ServerAddress properties.</summary>
public class ServerAddressTypeConverter : TypeConverter
{
    /// <summary>Returns whether this converter can convert an object of the given type into a
    /// <see cref="ServerAddress"/> value, using the specified context.</summary>
    /// <param name="context">An <see cref="ITypeDescriptorContext"/> that provides a format context.</param>
    /// <param name="sourceType">A <see cref="Type"/> that represents the type you want to convert from.</param>
    /// <returns><see langword="true"/>if this converter can perform the conversion; otherwise, <see langword="false"/>.
    /// </returns>
    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) =>
        sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

    /// <summary>Converts the given object into a <see cref="ServerAddress"/> value, using the specified context and
    /// culture information.</summary>
    /// <param name="context">An <see cref="ITypeDescriptorContext"/> that provides a format context.</param>
    /// <param name="culture">The <see cref="CultureInfo"/> to use as the current culture.</param>
    /// <param name="value">The <see cref="object "/> to convert.</param>
    /// <returns>An <see cref="object "/> that represents the converted <see cref="ServerAddress"/> value.</returns>
    /// <remarks><see cref="TypeConverter"/>.</remarks>
    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) =>
        value is string valueStr ? new ServerAddress(new Uri(valueStr)) : base.ConvertFrom(context, culture, value);
}
