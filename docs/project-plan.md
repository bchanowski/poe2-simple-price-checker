# PoE2 Simple Price Checker plan

**Status** · The owner confirmed in-game unique name capture and approved adding a POE2 Scout estimate, a redesigned popup, and an empty-state menu. Testing an exact-search link in a signed-in browser remains open.

## First release

1. Start the app on your Windows PC. It stays in the system tray while you play PoE2 in borderless mode.
2. Hover an identified unique and press a configurable shortcut, initially `Shift+E` if it is free. The app captures the copied item and matches the exact unique in your selected trade league. Start with English item text and pick the league in settings on first use.
3. Show a clearly labeled market estimate from POE2 Scout for the selected league when there is a single priced match by unique name and base type. Display the estimate in its reported base currency and, for larger prices, an approximate Divine Orb equivalent using Scout's league rate. Use **Copy item name** and **Open official trade** to compare active listings and exact rolls in the browser. Shift+E with no item copied also opens the menu. The menu includes league selection and the market link.
4. `Esc` or the close button dismisses the popup and returns you to the game. A standard desktop window with the same contents is the fallback if the overlay has unreliable focus or visibility on your setup.

Individual listings inside the popup remain a future option if supported access is found. They would show each seller's asking price and the item details needed to compare rolls, corruption, and variants. Automatic roll-based matching, rares, purchase actions, and installer work are outside the first release.

## Technology choice

**Use C# with WPF on .NET 10 LTS.** The workspace machine has SDK `10.0.401` installed. WPF provides the window, list, keyboard navigation, and styling for a purpose-built popup. Use a tray icon, built-in JSON for local settings, and ordinary Windows APIs for the global hotkey, foreground-window detection, and the clipboard. The app can sit idle waiting for Windows events. [WPF overview](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/overview/) · [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) · [Windows hotkey API](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey)

WinForms is a reasonable choice for a functional utility with conventional controls. WPF earns its place here because the main surface is a custom list of detailed item cards with expandable sections. A web-based desktop shell is attractive if the project later needs a shared web UI. For one Windows PC, it would add a second UI layer while still requiring Windows integration for the shortcut and focus. WPF ties the UI to Windows, and focus and monitor scaling still need to be tested on the real game setup. [WPF window behavior](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/windows/)

## Trade data feasibility

The official site is the desired source. GGG's developer reference has no supported PoE2 endpoint for live item searches and individual listings. Its documented Currency Exchange data is historical currency-market activity. GGG's developer policy limits supported resources to its reference and data exports, and its terms restrict automated site access, data extraction, and reverse engineering. Normal browser sign-in may be necessary for the trade site. A sign-in does not grant application access to listing data. [GGG API reference](https://www.pathofexile.com/developer/docs/reference) · [Developer policy](https://www.pathofexile.com/developer/docs#available-resources) · [Terms of use](https://www.pathofexile.com/legal/terms-of-use-and-privacy-policy)

| Outcome | Product behavior |
| --- | --- |
| A supported or explicitly authorized source provides live listings and full item fields | Implement the in-popup listing experience. Verify scope, data completeness, price ordering, search links, and whether it works signed out before committing to an integration. |
| Supported live access is unavailable | Show a POE2 Scout market estimate in the popup, with a copyable unique name and a button to open the official site in the default browser. Use the site to compare active listings. Verify whether the site offers a supported item-specific browser link that can save the manual search. |

### Milestone 0 findings

- Opening the official trade URL in a fresh Playwright browser led to the official sign-in flow. The browser first showed a security verification challenge and later reached the official login page. The signed-out session did not reach the search form, so a signed-in unique search and reopening a resulting URL remain unverified. [Official PoE2 trade site](https://pathofexile2.com/trade)
- The published GGG and POE2 Scout APIs reviewed did not provide a supported source of individual active listings with their item details. The first release will launch the official site in the default browser and offer a copyable unique name. Sign-in happens on the official website. Confirm the full browser handoff on the target PC during milestone 3. [GGG API reference](https://www.pathofexile.com/developer/docs/reference) · [POE2 Scout API](https://api.poe2scout.com/swagger/index.html)
- The user-provided trade guide shows a browser search followed by a request for individual listing details. Its example uses the site's internal endpoints and a signed-in browser session. The guide establishes how the website obtained those listings at the time of capture. GGG still lists no supported interface for that workflow. [GGG available resources policy](https://www.pathofexile.com/developer/docs#available-resources)

### Existing tools

- **PoE Overlay II** documents a prepared trade search, matching unique variants, and displaying matching trade listings. It says its trade results come from the official market and that it offers no public API or third-party integration. This is the closest workflow to the target. [PoE Overlay price checker and data-source FAQ](https://www.poeoverlay.com/features/price-checker)
- **PoE2 Scout** publishes a public API for league-specific unique pricing and market history. The published interface reviewed did not show a supported search for individual listings with seller, rolls, and item details. The checker uses this public data for its in-popup market estimate. [POE2 Scout repository](https://github.com/poe2scout/poe2scout) · [Public API](https://api.poe2scout.com/swagger/index.html)
- **PoE2 Price Checker** displays market snapshots and links to the official trade site. This is an example of a browser handoff. [PoE2 Price Checker trade page](https://www.poe2pricecheck.com/poe2-trade/)
- **poe.ninja** documents a public economy API with aggregate unique prices, price history, and listing counts. Its documented item overview provides a price reference rather than the individual listing records needed for the popup. [poe.ninja API reference](https://poe.ninja/docs/api)

## Architecture

Use one desktop project organized by responsibility and one automated test project. Keep the parser and listing models in plain C# inside the desktop project. Start with direct construction of the few objects the app needs. The app runs entirely on the PC with a small local settings file for the hotkey and league.

| Component | Responsibility |
| --- | --- |
| Windows integration | Manage the tray lifecycle and register the hotkey without repeats. Act only when the game is foreground. Trigger the normal game copy action once, wait briefly for a fresh clipboard change, and read the text once. Handle hotkey collisions, copy timeouts, and focus changes. |
| Item parsing | Recognize supported PoE2 item text and return the unique name and base type. Reject unidentified items, unsupported rarities, and unrelated clipboard text. Treat locale differences and missing fields as explicit outcomes. |
| Price check | Compare the captured name and base type against the selected league's POE2 Scout catalog. Cancel pending requests after dismissal or a league change. Treat zero prices, missing records, and ambiguous identity matches as unavailable estimates. |
| Market data | Cache the public POE2 Scout league list and catalog for ten minutes. Honor the provider's retry delay on rate limits. The only persisted preference is the selected league. The official trade page opens in the default browser for individual listings. |
| Popup | Display a help menu when no unique is captured. Show lookup progress, an estimate, or an unavailable state when a unique is captured. Open the official market and copy the item name only on user action. |

If the source supplies cross-currency ordering, preserve it. Otherwise require a documented conversion basis before calling mixed-currency results cheapest-first. Verify the source orders the search before limiting the page. Display each original asking price regardless of ranking. Use league and exact unique name plus base type where applicable as the initial match. Show variants and meaningful roll differences instead of silently treating them as equivalent.

## Milestones and acceptance checks

| Milestone | Done when |
| --- | --- |
| **0. Verify the trade dependency** | Manually verify the official site flow for a known unique and league in a regular browser, including signed-out behavior and whether an exact-search URL is available through the normal site UI. Confirm a supported live source with per-listing fields, or record the gap and use the browser-first path. |
| **1. Capture and identify a unique** | While the app sits in the tray, one hotkey press on a hovered unique produces its correct name and base. An empty hover, stale clipboard, non-unique, and hotkey collision have clear outcomes. Test parser fixtures and try the capture on the target PC with PoE Overlay II running to detect shortcut conflicts. |
| **2. Prove the popup on the target PC** | A WPF window appears over borderless PoE2. `Esc` and the close button return focus. Check Windows scaling and monitor placement, Alt-Tab, repeated presses, and dismissal while work is pending. Exercise listing details and states with synthetic rows if the live-listings path is in scope. Use the separate window if the overlay is unreliable. |
| **3. Finish the approved lookup path** | For the browser path, verify on the target PC that the popup identifies the correct item, copies its name on request, and opens the official site. Search for that unique in the target league and check whether the resulting URL reopens the same search. If live access becomes available, compare searches with the trade site in the same league. Check identity, lowest-first ordering across currencies, missing fields, no results, timeout, and rate limiting. |
| **4. Deliver a local build** | Run the automated tests and release build. Launch the published app on the target PC and verify the tray workflow, remembered settings, error recovery, and clean exit with no lingering hotkey. Document how to run it and what workflow was verified. |

### Milestone 1 verification

- The Release publish succeeded with warnings treated as errors, and the published Windows app launched and was still responding after startup.
- All nine parser checks passed. They cover an identified unique, Windows line endings, an unidentified unique, another rarity, and malformed, empty, unrelated, or unsupported-language text.
- The first in-game try reached the hotkey handler and reported no captured item. The revised build gives the game time to observe the copy chord and accepts a fresh clipboard sequence without requiring game-process ownership of the clipboard. The owner retested and confirmed the popup displays the correct item name.
- Base-type display and the empty-hover, stale-clipboard, and hotkey-collision cases still need explicit in-game confirmation. The milestone 1 hotkey is fixed at `Shift+E` and registers when PoE2 comes to the foreground.

### Estimate and menu verification

- Confirmed that the live POE2 Scout catalog returns name, base type, and estimated price for known uniques in the current trade league. Compared its price units against the league's currency references. The example catalog also returned zero prices for some items in another league, which the app treats as unavailable.
- The release build and nine parser and seven pricing checks passed. Rendered both WPF views with test data and verified league options and `Esc` dismissal. The updated game-to-popup flow still needs testing in borderless PoE2 on the target PC.

### Tray and dropdown follow-up

- The shortcut listener uses a message-only Windows handle. Starting it no longer creates a visible desktop window. The tray menu reports registration success or the Windows registration error.
- The built-in WPF league dropdown retains its standard mouse and keyboard interaction. A local Windows test opened it by mouse from both popup states and verified Escape dismissal. A synthetic game window received Ctrl+C after a real Shift+E hotkey registration. The revised build still needs a retest in the real game.

## Risks and dependencies

| Risk or dependency | How to handle it |
| --- | --- |
| Live listing access or required permission is unavailable | Resolve in milestone 0. A link to the public site is viable independently of in-popup listings. |
| Trade data changes, sellers delist, or a request is limited | Fetch only on demand. Keep a single active request and a bounded first page. Respect any documented retry delay and communicate it in the popup. Keep missing and unknown fields visible as such. |
| Hotkey collisions and stale clipboard data | Make the shortcut configurable, detect Windows registration failure, and require a fresh clipboard change before reading. Verify that one manual invocation produces one copy action and one clipboard read. [GGG third-party policy](https://www.pathofexile.com/developer/docs#third-party-policy) |
| Focus, z-order, and display scaling vary by setup | Try a regular topmost desktop window with temporary keyboard focus, test it on the target PC, and keep the standard window fallback. |
| Item text and league options change | Use parser fixtures representing current game output, keep the league user-selectable, and fail clearly when a pasted text format is unsupported. |
| Uniques can share a name or have price-sensitive variations | Resolve base type where relevant and surface variant, roll, and corruption information when available. Compare against known searches during live verification. |
