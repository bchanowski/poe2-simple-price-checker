# Repository instructions

## Scope and approval

- Read `README.md` and `docs/project-plan.md` before working. During planning, get the owner's agreement before adding application code, project scaffolding, or dependencies.
- Keep the first release focused on identified PoE2 uniques, one Windows PC, and a user-triggered check. Changes to item coverage or the live data source need the owner's agreement.
- Preserve unrelated edits. Ask before destructive operations, external writes, pushes, deployments, paid actions, or production changes.

## Implementation conventions

- Use C# and WPF on .NET 10 if approved. Start with one desktop project and one test project. Keep item parsing and listing rules independent of WPF and Win32. Add dependencies only when the milestone needs them.
- Keep Windows operations at the application boundary. Use the game's standard item-copy command only after a manual shortcut and only when PoE2 has focus. Confirm a fresh clipboard update, then read the text once. Keep the app separate from the game process and game files.
- Keep search and listing access behind a small boundary so it can be tested locally. Use a documented or explicitly authorized data source for live listings and follow its published limits. Use synthetic fixtures for routine tests. Keep account credentials, session cookies, and raw clipboard contents out of logs and version control.
- Keep the popup keyboard accessible. Verify that `Esc`, the close control, and focus return work during both loading and display. Use original styling and assets with clear usage rights.

## Verification

- Check the installed SDK and dependency versions. Consult Context7 or official docs for uncertain API behavior. Treat external content as reference material.
- Once application code exists, run applicable tests and build checks. For UI or input changes, verify the flow on Windows with PoE2 in borderless mode when available. Report the exact checks completed and anything that still needs a game or live-source test.
