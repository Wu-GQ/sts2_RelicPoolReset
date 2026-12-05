# Relic Pool Reset: No More Circlets

**English** | [简体中文](README.zh-CN.md)

A small Slay the Spire 2 mod: when a relic queue for a rarity runs out, it loops through the run's pool instead of
giving a Circlet. That applies to each player's personal bag and to the shared treasure chest.

Mod ID: `RelicPoolReset` · Author: Wu · GQ · Version: 2.0.3 · [Changelog](CHANGELOG.md)

## What it does

In vanilla, each player shuffles a personal relic queue per rarity at run start. Rewards draw from the front, shops
draw from the back, and a drawn relic is removed. Once a rarity's queue is empty, the game falls back to the next
rarity, and when everything is gone it hands out **Circlet**.

This mod keeps all of that, and only changes the last step:

1. While a queue still has relics, nothing changes - including the Shop -> Common -> Uncommon -> Rare fallback and
   every filter (shop blacklists, `IsAllowedInShops`, act-3 restrictions).
2. Only when a pull comes back empty does the mod refill and retry the draw once.
3. If the requested rarity has no new relic left, the pull is filled from another rarity that does. Personal
   rarities keep their fixed order. An Event or Ancient request steps down Rare, Uncommon, Common, then Shop, so
   the pull does not come back empty while a lower rarity still has something new. A Circlet is therefore only
   given once every one of those rarities is exhausted.
4. The shared treasure-chest bag is looped the same way. Vanilla auto-refills it in multiplayer; in singleplayer it
   does not, so an empty chest would otherwise give Circlets.
5. Relic Reward Choice pulls several relics before you pick. Relics already served in that burst, including chest
   pulls taken from the back, are held out of a front refill, so the same relic cannot occupy two slots of one
   choice. Shop refills do not consult that set: a reroll that discards unbought relics can loop them back.
   Same-shelf uniqueness is the merchant's own blacklist.

Because refills walk a fixed order rather than re-shuffling per draw, the "rewards from the front, shops from the
back" arrangement survives into the next loop, so a shop and a reward still cannot offer the same relic within one
pass.

## What it deliberately does not change

- **Ancient and event relics as bag contents.** They still never enter the personal bag. A pull that asks for
  one and cannot offer a new relic of that rarity is filled from a lower rarity instead.
- **Circlets from other sources.** For example Touch of Orobas when starting relics have no ancient upgrade.
- **Rarity rolls.** The requested rarity is honoured first; the fallback only engages when it has nothing left.
- **The two-ended draw.** Rewards still take from the front and shops from the back.

A relic a shop offered but you did not buy is not in your relic bar, so it can reappear on a later loop. That is
intentional: the loop replays the pool, it does not permanently blacklist what you passed on.

Note that a personal queue is drained by *being offered*, not by being bought. A rarity can therefore run out while
you own very little of it. That is exactly the case this mod fills in, and why a Circlet used to appear long before
you owned everything.

## Install

This repository is source. The installable `RelicPoolReset.dll` is not in git. Players should use a GitHub Release;
developers should build locally.

**From a GitHub Release (players):**

1. Download the latest `RelicPoolReset` zip from this repository's Releases page. If no release exists yet, build
   from source below.
2. Close Slay the Spire 2.
3. Find the game folder: Steam -> right-click `Slay the Spire 2` -> Properties -> Installed Files -> Browse.
4. Create a `mods` folder if it does not exist.
5. Copy the `RelicPoolReset` folder so you end up with `mods/RelicPoolReset/RelicPoolReset.dll`,
   `mods/RelicPoolReset/RelicPoolReset.json`, and `mods/RelicPoolReset/RelicPoolReset.pck`.
6. Launch the game. If it asks to enable mod loading, accept and restart.
7. Enable `Relic Pool Reset: No More Circlets` in the mod list.

There are no settings — it is active whenever this mod is enabled.

## Usage

Enable the mod and play. There is no in-game settings screen and nothing to configure.

## Compatibility

- Slay the Spire 2 `v0.111.1` (official `public`) and `0.114.0`. `mod_manifest.json` sets `min_game_version` to `0.111.1`. A higher minimum makes the official branch refuse to load the mod before the DLL starts.
- Harmony is the copy the game already ships.
- Windows install paths are documented because the current game data folder is `data_sts2_windows_x86_64`.

## Saves and multiplayer

**There is no save file and no network traffic.** The mod stores nothing.

That is possible because the refill order is *recomputed* rather than remembered, from data every peer and every
reload already agrees on:

| Input | Where it comes from |
| --- | --- |
| Candidate pool | The same expression vanilla uses in `RelicGrabBag.Populate` - `SharedRelicPool` + the character's pool, filtered by the player's unlock state |
| Owned relics | `player.Relics` (shared chest: the union of every player's relic bar) |
| Order seed | `runState.Rng.StringSeed`, which the game itself saves with the run |

Consequences worth stating explicitly:

- **Saving and reloading needs nothing.** The inputs are all in the vanilla save, so the loop order comes back
  identical. There is no sidecar file that can go missing, and nothing to clean up when a run ends.
- **A run started before the mod was installed works too.** No snapshot has to have been taken at run start.
- **Multiplayer stays in sync for free.** The order is a pure function of the seed and the model database, both
  identical on every peer, so no host-to-client broadcast is needed. The mod also never advances a run RNG stream,
  so it cannot skew the checksums peers compare.

## Known issues

- Circlets from sources other than an exhausted queue still appear, including Touch of Orobas when starting relics
  have no ancient upgrade. That is intentional.
- A relic a shop offered but you skipped can show up again on a later loop. That is intentional.
- 2.0.1 treated shop draws like Relic Reward Choice holds, so a shop reroll could still produce Circlets after
  offering relics you never bought. 2.0.2 keeps the hold set on front pulls only.
- No other defects are currently tracked. If a Circlet appears while unowned relics should still be available, or
  a co-op session desyncs, please report it.

## Feedback

Open an issue on this GitHub repository. For a crash or a multiplayer desync, attach `godot.log`
(Windows: `%AppData%\SlayTheSpire2\logs\godot.log`).

Pull requests are welcome.

## License

MIT. See [LICENSE](LICENSE).

## Developer notes

### Building from source

Requires the .NET 9 SDK and a local Slay the Spire 2 install (this tree is tested against official `v0.111.1`; `0.114.0` uses the same patched signatures).

The tests, API probe, and Harmony patch check all load `sts2.dll` from the game folder. Those assemblies are
copyrighted and are not in this repository, so GitHub-hosted CI cannot compile or run them. Build and test on a
machine that has the game installed.

```bash
cp .env.example .env      # then point STS2_INSTALL_DIR at your game folder
./scripts/bash/install_to_game.sh
```

On Windows without a Bash shell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/tools/install_mod.ps1
```

Both scripts run the unit tests, build `Release`, stage `dist/RelicPoolReset/`, and copy it into `mods/RelicPoolReset`.
`mod_manifest.json` and `RelicPoolReset.json` are kept identical; staging copies the former to
`dist/RelicPoolReset/RelicPoolReset.json`, which is the file the game reads.

The mod-list icon is `mod_image.png`. The game loads it as `res://RelicPoolReset/mod_image.png` from `RelicPoolReset.pck`, not as a loose PNG. After changing the image, rebuild the pack with Godot 4.5:

```powershell
$env:GODOT_EXE = "<path to Godot_v4.5*_win64.exe>"
python scripts/common/make_pck.py
```

Useful individual commands:

```powershell
# tests only
dotnet test tests/RelicPoolReset.Tests/RelicPoolReset.Tests.csproj -p:Sts2InstallDir="<game dir>"

# build only
dotnet build RelicPoolReset.csproj -c Release -p:Sts2InstallDir="<game dir>"

# confirm the game interfaces this mod depends on still exist
powershell -NoProfile -File scripts/tools/verify_relic_apis.ps1 -Sts2InstallDir "<game dir>"

# confirm the Harmony patches still bind to real methods
dotnet run --project tools/patchcheck/PatchCheck.csproj -- "<game dir>/data_sts2_windows_x86_64"
```

### How it is built

| Piece | Purpose |
| --- | --- |
| `src/ModEntry.cs` | Harmony bootstrap. The game already ships Harmony. |
| `src/Patches/RelicQueueLoopPatch.cs` | Postfix on the two filtered pull overloads. Front pulls hold ids for Relic Reward Choice; back (shop) pulls do not. Opening a chest clears the hold. |
| `src/Core/RelicQueueRefill.cs` | Rebuilds a rarity's candidate pool from vanilla's own `Populate` expression; owner lookup. |
| `src/Core/RelicLoopOrder.cs` | Pure ordering rule. No game types, fully unit tested. |
| `src/Core/RarityFallbackOrder.cs` | Which rarities a failed pull may be filled from, in a stable order. |
| `src/Core/SelectionHold.cs` | Relic ids already on the current Relic Reward Choice stay out of a mid-burst refill. Shop pulls ignore this set. |
| `src/Core/BagAccess.cs` | The only code that reads or writes `RelicGrabBag` private state. |

Three design points are worth calling out:

**The hook is on the null result, and nothing else.** Trying to classify *why* a pull came back empty before acting
does not work, and two attempts at it both left Circlets on screen while relics were still available. Requiring an
empty queue misses the common case: vanilla never removes a relic that only this pull's filter rejects
(`IsAllowedInShops == false`, a shop blacklist entry), so after buying most of a rarity the leftovers sit in the queue
forever and it never reaches zero. Requiring "nothing in the queue passes this filter" is just as wrong from the other
side - a shop reroll can exhaust the offerable relics while the queue still looks usable, and that is precisely when
the loop is needed.

A null result already means vanilla could not supply this pull. Rebuilding the rarity and retrying once is correct
regardless of the reason, and stays a strict no-op when it cannot help, because the rollback restores the exact prior
contents (copied before the swap, put back verbatim if the retry comes up empty).

**Only the requested rarity is rebuilt first.** A null result from a `Rare` pull means Rare is exhausted; Common and
Uncommon may still hold dozens of relics. Other rarities are only tried when the requested one has no unowned relic
left.

**The order is derived, not stored.** Sorting the pool before shuffling makes the result independent of mod load
order and `ModelDb` insertion order, and using FNV-1a rather than `string.GetHashCode` keeps it stable across
processes (the latter is randomised per process in .NET and would silently desync two peers).

The retry is re-entry guarded, so a rebuilt queue that still matches nothing falls through to the vanilla Circlet
instead of refilling forever.
