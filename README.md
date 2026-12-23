# PoE2 Simple Price Checker

A Windows tray app for checking unique items in Path of Exile 2. Press `Shift+E` over an identified unique to see its name, base type, and estimated market price in your selected league.

## Project status

The [project plan](docs/project-plan.md) records the trade-site checks, architecture, and milestones. [AGENTS.md](AGENTS.md) contains repository guidance.

Estimates come from POE2 Scout's public economy API and match the unique's name and base type. The app remembers your league and caches data in memory for ten minutes. Use **Copy item name** and **Open official trade** to search and compare active listings or exact rolls in your browser. [POE2 Scout API](https://api.poe2scout.com/swagger/index.html) · [Official PoE2 trade site](https://pathofexile2.com/trade)

## Run on Windows

1. If an earlier build is running, choose **Exit** from its tray menu. Launch `artifacts\price-checker-tray-fix\PriceChecker.exe`. The app starts in the tray and posts a notification if Windows allows it. If it has not been built yet, run the publish command below from the repository root with the .NET 10 SDK.
2. Select your league on your first check. To open the menu before checking an item, press `Shift+E` over empty space in PoE2 or choose **Open Price Checker** from the tray icon. The icon may be in the tray overflow.
3. With PoE2 focused in borderless mode, hover over an identified unique in your inventory or stash and tap `Shift+E`. Use `Esc` or the close button to dismiss the popup. Use **Exit** from the tray menu to quit.

This build expects English item text and uses the game's `Ctrl+C` command, which replaces the clipboard contents when the game copies an item. The tray menu reports whether the app registered `Shift+E` when PoE2 came into focus. If another app uses the shortcut, free or rebind it in that app and switch back to PoE2. If the menu opens while you are hovering an item, press `Ctrl+C` manually and paste into Notepad to check whether the game can copy it.

```powershell
dotnet publish src/PriceChecker/PriceChecker.csproj -c Release -o artifacts/price-checker-tray-fix -warnaserror
dotnet run --project tests/PriceChecker.ParserTests -c Release
```
