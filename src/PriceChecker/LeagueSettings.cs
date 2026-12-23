using System;
using System.IO;
using System.Text.Json;

namespace PriceChecker;

internal sealed class LeagueSettings
{
    private static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PoE2SimplePriceChecker");
    private static readonly string FilePath = Path.Combine(DirectoryPath, "league.json");

    public LeagueSettings()
    {
        try
        {
            SelectedLeague = JsonSerializer.Deserialize<string>(File.ReadAllText(FilePath));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            // A missing or unreadable preference still allows league selection in the popup.
        }
    }

    public string? SelectedLeague { get; private set; }

    public bool Select(string league)
    {
        SelectedLeague = league;
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            var temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(league));
            File.Move(temporary, FilePath, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
