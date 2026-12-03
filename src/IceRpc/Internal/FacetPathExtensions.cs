// Copyright (c) ZeroC, Inc.

using IceRpc.Ice.Codec;

namespace IceRpc.Internal;

/// <summary>Provides extension methods for Ice facet paths.</summary>
internal static class FacetPathExtensions
{
    internal static void CheckFacetPathCount(this IList<string> facetPath)
    {
        if (facetPath.Count > 1)
        {
            throw new InvalidDataException("Received a facet path with more than one element.");
        }
    }

    internal static void EncodeFacetPath(this ref IceEncoder encoder, string facet)
    {
        if (facet.Length == 0)
        {
            encoder.EncodeSize(0);
        }
        else
        {
            encoder.EncodeSize(1);
            encoder.EncodeString(facet);
        }
    }

    internal static string[] DecodeFacetPath(this ref IceDecoder decoder) =>
        decoder.DecodeSequence((ref IceDecoder decoder) => decoder.DecodeString());

    internal static string ToFacet(this IList<string> facetPath) =>
        facetPath.Count switch
        {
            0 => "",
            1 => facetPath[0],
            _ => throw new InvalidDataException("Received a facet path with more than one element.")
        };

    internal static IList<string> ToFacetPath(this string facet) =>
        facet.Length == 0 ? [] : new List<string> { facet };
}
