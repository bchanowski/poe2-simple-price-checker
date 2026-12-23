using System;
using System.IO;

namespace PriceChecker;

internal enum ItemParseStatus
{
    IdentifiedUnique,
    Unrecognized,
    OtherRarity,
    Unidentified
}

internal sealed record UniqueItem(string Name, string BaseType);

internal readonly record struct ItemParseResult(ItemParseStatus Status, UniqueItem? Item = null);

internal static class UniqueItemParser
{
    public static ItemParseResult Parse(string text)
    {
        using var lines = new StringReader(text.Trim());
        var itemClass = lines.ReadLine()?.Trim();
        var rarity = lines.ReadLine()?.Trim();
        if (itemClass is null || !itemClass.StartsWith("Item Class: ", StringComparison.Ordinal) ||
            rarity is null || !rarity.StartsWith("Rarity: ", StringComparison.Ordinal))
        {
            return new(ItemParseStatus.Unrecognized);
        }

        if (rarity != "Rarity: Unique")
            return new(ItemParseStatus.OtherRarity);

        var name = lines.ReadLine()?.Trim();
        var baseType = lines.ReadLine()?.Trim();
        var hasFullHeader = IsItemName(name) && IsItemName(baseType) && lines.ReadLine()?.Trim() == "--------";

        while (lines.ReadLine() is { } line)
        {
            if (line.Trim() == "Unidentified")
                return new(ItemParseStatus.Unidentified);
        }

        return hasFullHeader
            ? new(ItemParseStatus.IdentifiedUnique, new UniqueItem(name!, baseType!))
            : new(ItemParseStatus.Unrecognized);
    }

    private static bool IsItemName(string? line) => !string.IsNullOrEmpty(line) && line != "--------";
}
