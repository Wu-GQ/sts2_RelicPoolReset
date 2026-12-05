# Relic Pool Reset: No More Circlets

**English** | [简体中文](README.zh-CN.md)

Stop getting Circlets while the relic pool still has things you have not seen.

When a relic queue runs dry, this Slay the Spire 2 mod loops this run's pool instead of handing you a Circlet. Rewards, shops, and the shared treasure chest keep drawing real relics until you actually own everything left. For the chest, that means nobody in the run does.

**[Subscribe on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3851130810)** · Version 2.0.3 · [Changelog](CHANGELOG.md)

**Features:**
- **No more early Circlets.** An empty queue refills from this run's relic pool and skips what you already own.
- **Your rarity still matters.** The roll you got comes first. Another rarity only fills in when that one has nothing new left.
- **Chests and shops too.** The shared chest loops in singleplayer as well as co-op. Shop rerolls can bring back relics you skipped.
- **One screen, no duplicates.** A chest or relic reward will not show the same relic twice.

Ancient relics, event relics, rarity odds, and Circlets from other sources (Touch of Orobas, for example) stay vanilla. No settings — enable the mod and play. Existing saves and co-op just work; nothing extra is saved or sent over the network.

**Requires:** Slay the Spire 2 `0.111.1`+ (public branch and public-beta). No other mods. Harmony is the copy the game already ships.

Issues and pull requests are welcome. For a crash or a desync, attach `godot.log` (in game, press `~` and run `open logs`).

## Install

**From the Steam Workshop (recommended):** subscribe to [Relic Pool Reset on the Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3851130810), then enable `Relic Pool Reset: No More Circlets` in the in-game mod list.

**From a local build:**
1. Close Slay the Spire 2.
2. In Steam, right-click `Slay the Spire 2` → `Properties` → `Installed Files` → `Browse`.
3. Create a `mods` folder in the game directory if it does not exist.
4. Build this repository (see below) and copy `dist/RelicPoolReset` to `mods/RelicPoolReset`.
5. Confirm these files are present:
   - `RelicPoolReset.dll`
   - `RelicPoolReset.json`
   - `RelicPoolReset.pck` (mod-list icon)
6. Launch the game. If prompted to enable mods, accept and relaunch.
7. Enable `Relic Pool Reset: No More Circlets` in the mod list.

## Compatibility

- Slay the Spire 2 `v0.111.1` (official `public`) and `0.114.0` (`public-beta`). `min_game_version` is `0.111.1`.
- No extra save file and no extra network traffic. The loop order is recomputed from the run seed, the model database, and who currently owns what, so a loaded save and every co-op peer stay in sync.

A personal queue is drained by *being offered*, not by being bought. A rarity can therefore run out while you still own very little of it. That is the case this mod fills in.

## License

MIT. See [LICENSE](LICENSE).

## Developer notes

Requires the .NET 9 SDK and a local Slay the Spire 2 install (this tree is tested against official `v0.111.1`; `0.114.0` uses the same patched signatures).

The tests, API probe, and Harmony patch check all load `sts2.dll` from the game folder. Those assemblies are copyrighted and are not in this repository, so GitHub-hosted CI cannot compile or run them. Build and test on a machine that has the game installed.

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
