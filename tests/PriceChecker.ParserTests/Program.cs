using System;
using PriceChecker;

const string identified = """
    Item Class: Belts
    Rarity: Unique
    Headhunter
    Heavy Belt
    --------
    Item Level: 78
    --------
    Corrupted
    """;

var unique = new ItemParseResult(ItemParseStatus.IdentifiedUnique, new UniqueItem("Headhunter", "Heavy Belt"));
var invalid = new ItemParseResult(ItemParseStatus.Unrecognized);
var cases = new (string Name, string Clipboard, ItemParseResult Expected)[]
{
    ("Identified unique", identified, unique),
    ("Windows line endings and surrounding whitespace", $"\r\n{identified.Replace("\n", "\r\n")}\r\n", unique),
    ("Unidentified unique", "Item Class: Belts\nRarity: Unique\nHeavy Belt\n--------\nUnidentified", new(ItemParseStatus.Unidentified)),
    ("Rare item", identified.Replace("Rarity: Unique", "Rarity: Rare"), new(ItemParseStatus.OtherRarity)),
    ("Missing base type", identified.Replace("Heavy Belt\n", ""), invalid),
    ("Malformed header", identified.Replace("--------", "not a separator"), invalid),
    ("Empty clipboard", "", invalid),
    ("Unrelated text", "Headhunter Heavy Belt", invalid),
    ("Unsupported language", identified.Replace("Item Class:", "Classe d'objet :"), invalid)
};

int failures = 0;
foreach (var (name, clipboard, expected) in cases)
{
    var actual = UniqueItemParser.Parse(clipboard);
    if (actual != expected)
    {
        Console.Error.WriteLine($"FAIL {name}: expected {expected}, got {actual}");
        failures++;
        continue;
    }

    Console.WriteLine($"PASS {name}");
}

Console.WriteLine($"{cases.Length - failures}/{cases.Length} parser checks passed.");
failures += await ScoutChecks.RunAsync();
return failures == 0 ? 0 : 1;
