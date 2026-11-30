// Copyright (c) ZeroC, Inc.

using NUnit.Framework;

namespace IceRpc.Ice.Tests;

[Parallelizable(scope: ParallelScope.All)]
public class IdentityTests
{
    /// <summary>Verifies that an identity is converted into a path, and that this path is parsed back into the same
    /// identity.</summary>
    /// <param name="name">The name field of the Identity.</param>
    /// <param name="category">The category field of the Identity.</param>
    /// <param name="expected">The expected path.</param>
    [TestCase("", "", "/")]
    [TestCase("foo", "bar", "/bar/foo")]
    [TestCase("foo", "", "/foo")]
    [TestCase("café", "", "/café")]
    [TestCase("my greeter", "", "/my greeter")]
    [TestCase("a:b", "", "/a:b")]
    [TestCase("c", "a/b", @"/a\/b/c")]
    [TestCase(@"a\b", "", @"/a\\b")]
    [TestCase("it's", "", @"/it\'s")]
    [TestCase("\"quoted\"", "", @"/\""quoted\""")]
    [TestCase("a\a\b\f\n\r\t\vb", "", @"/a\a\b\f\n\r\t\vb")]
    [TestCase("test", "\x7f€", @"/\u007f€/test")]
    [TestCase(
        "banana \x0E-\ud83c\udf4c\u20ac\u00a2\u0024",
        "greek \ud800\udd6a",
        "/greek \ud800\udd6a/banana \\u000e-\ud83c\udf4c\u20ac\u00a2\u0024")]
    [TestCase("/foo", "", @"/\/foo")]
    [TestCase("/foo", "bar", @"/bar/\/foo")]
    [TestCase("/foo", "/bar/", @"/\/bar\//\/foo")]
    [TestCase("foo/// ///#@", "/bar/", @"/\/bar\//foo\/\/\/ \/\/\/#@")]
    public void Convert_an_identity_to_a_path(string name, string category, string expected)
    {
        var identity = new Identity(name, category);

        string path = identity.ToPath();

        Assert.That(path, Is.EqualTo(expected));
        Assert.That(Identity.Parse(path), Is.EqualTo(identity));
    }

    /// <summary>Verifies the URI of an ice service address whose path is the path of an identity.</summary>
    /// <param name="name">The name field of the Identity.</param>
    /// <param name="category">The category field of the Identity.</param>
    /// <param name="expected">The expected string for the service address.</param>
    [TestCase("greeter", "admin", "ice:/admin/greeter")]
    [TestCase("café", "", "ice:/caf%C3%A9")]
    [TestCase("my greeter", "", "ice:/my%20greeter")]
    [TestCase("c", "a/b", "ice:/a%5C/b/c")]
    [TestCase(@"a\b", "", "ice:/a%5C%5Cb")]
    [TestCase("it's", "", "ice:/it%5C's")]
    [TestCase("a:b", "", "ice:/a:b")]
    public void Identity_path_is_percent_encoded_in_service_address_uri(string name, string category, string expected)
    {
        var identity = new Identity(name, category);
        var serviceAddress = new ServiceAddress.Ice { Path = identity.ToPath() };

        Assert.That(serviceAddress.ToString(), Is.EqualTo(expected));
        Assert.That(Identity.Parse(new ServiceAddress.Ice(new Uri(expected)).Path), Is.EqualTo(identity));
    }

    /// <summary>Verifies that <see cref="Identity.Parse" /> accepts a path with a character that
    /// <see cref="Identity.ToPath" /> escapes.</summary>
    [TestCase("/it's", "it's", "")]
    [TestCase("/cat/a\"b", "a\"b", "cat")]
    [TestCase("/a\tb", "a\tb", "")]
    [TestCase("//foo", "foo", "")]
    [TestCase("/cat/", "", "")]
    public void Parse_path_with_unescaped_character(string path, string name, string category) =>
        Assert.That(Identity.Parse(path), Is.EqualTo(new Identity(name, category)));

    [TestCase("")]
    [TestCase("foo")]
    [TestCase("/a/b/c")]
    [TestCase(@"/a\")]
    [TestCase(@"/a\zb")]
    [TestCase(@"/a\u004")]
    [TestCase(@"/a\/b/c/d")]
    public void Parse_bad_path_fails(string path) =>
        Assert.That(() => Identity.Parse(path), Throws.TypeOf<FormatException>());
}
