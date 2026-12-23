# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Project conventions (layers, platform isolation, coding style, DI, localization, tests, releases) are in AGENTS.md and apply here:

@AGENTS.md

## Commands

Requires the .NET 10 SDK and Node with npm on the PATH. Building any UI project runs `npm ci`, esbuild and Tailwind through the `NpmBuild` target of `Sidekick.Common.Ui`.

```powershell
# Restore (add the source if the machine has no NuGet source configured)
dotnet restore Sidekick.slnx --source https://api.nuget.org/v3/index.json

# Build everything. Warnings are errors, and there is no separate lint step.
dotnet build Sidekick.slnx --no-restore

# Run the desktop app, or the same interface in a browser
dotnet run --no-restore --project src/Sidekick.Avalonia
dotnet run --no-restore --project src/Sidekick.Web

# Test one project, one class, or one test
dotnet test tests/Sidekick.Game.Parser.Tests --no-restore
dotnet test tests/Sidekick.Game.Parser.Tests --no-restore --filter "FullyQualifiedName~InternationalTrade"
dotnet test tests/Sidekick.Game.Parser.Tests --no-restore --filter "FullyQualifiedName~BootParsing.Thunderstep"
```

- A running Sidekick locks its build output. Closing the window only hides it in the tray, so exit it from the tray icon first.
- `CS9057` during a build means the SDK's compiler is older than the `Microsoft.CodeAnalysis.CSharp` version the localization generator uses. Update the SDK.
- The parser tests find `data/` by walking up from their output folder to `Sidekick.slnx`, so they fail when built to a folder outside the repository.
- Set `SIDEKICK_DEVELOPER_MODE=1` (or attach a debugger) to read `data/` from the repository instead of the `_data` copy in the build output. It also shows the development pages and turns off the update banner.

## Architecture

### One server, two shells

Both apps are the same Blazor **Server** app, built by `ServerAppHost` in `Sidekick.Web` (AGENTS.md calls it WebAssembly, which it is not). `Sidekick.Web` opens it in the browser. `Sidekick.Avalonia` references `Sidekick.Web`, runs the host in its own process, and shows its pages in native web views. Services that differ between the shells, such as `IViewLocator` and `IApplicationService`, are registered by each shell.

### Price check flow

1. `PriceCheckItemKeybindHandler` (`Sidekick.Modules.Items`) copies the item under the cursor by sending the game's copy shortcut, then opens the item overlay with the text.
2. `ItemParser` (`Sidekick.Game.Parser`) turns the text into an `Item`. The order in `ParseItem` matters: rarity, item class, item definition, properties, stats, then pseudo stats.
3. `PropertyParser` and `StatParser` create the `TradeFilter`s shown in the overlay. Each filter adds itself to the `Query` in `PrepareTradeRequest`.
4. `ItemTradeService` (`Sidekick.Apis.Poe.Trade`) sends the search and fetches the listings. `TradeApiHandler` handles rate limits, Cloudflare challenges and API errors.

### Game data and languages

- `data/<game>/<language>/*.json` holds the item, stat, text and trade definitions. `DataProvider` reads them by `GameDataType`. The files are generated and updated upstream, so don't edit them by hand.
- The game comes from the prefix of the league setting (`poe1.Standard`, `poe2.Standard`), and the providers only load that game and the selected game language.
- "Invariant" means English. `Item.Definition` and `TradeItem` are in the game language, while `InvariantDefinition` and `InvariantTradeItem` are the English versions, matched by unique id, base item id or trade static id. poe.ninja, the wikis and poedb need the English ones.

### Startup order

`InitializationOrderResolver` sorts the `IInitializableService`s by their constructor parameters. To initialize after another service, inject it. Circular dependencies throw.

## Working in this fork

This fork price-checks items from the Traditional Chinese client on the international trade site.

- `feature/zh-international-trade` is the working branch: start from it and target PRs at it. `main` only tracks upstream.
- Test every parser or trade fix in the real app: build it, launch it on Peng's PC, and have Peng price-check the item in game.
- After every merge, update the Sidekick that Peng uses (`artifacts/app`) so it includes the change. Ask Peng to exit it from the tray icon first.

## Local changes in this checkout

These commits are not upstream and get rebased onto each new release, so keep edits to upstream files small.

- **International trade for Traditional Chinese.** The `zh` game language reads Chinese items but searches `www.pathofexile.com`, which only accepts English names. `ItemTradeService` therefore uses `InvariantTradeItem` for `zh`. Covered by `tests/Sidekick.Game.Parser.Tests/Poe2/Chinese`.
- **Magic items in Traditional Chinese.** Their affixes are attached to the base type without spaces, which the generated type patterns reject, so `ItemDefinitionParser` falls back to a plain text search for `zh` and `ja`. `WeaponDamageProperty` also accepts `92 到 187`. Covered by `ChineseMagicItemParsing`.
- **Updates from source.** `scripts/update-from-source.ps1` rebases the current branch onto the latest release tag, builds to `artifacts/app` and restarts Sidekick. It refuses to run with uncommitted or untracked files, and restores the branch if the rebase or the build fails. On a rebase conflict it opens Claude Code to resolve it, then runs the parser tests before building. In an app built by the script, the Update button runs it through `SourceUpdater`.
- The script sets the version while building. Any other build is version `1.0.0.0` and always shows the update banner.
