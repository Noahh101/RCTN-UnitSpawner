# RCTN Unit Spawner

A BepInEx 5 (x86) mod for ***Right Click to Necromance*** (created by [**Juicy Beast**](https://juicybeast.itch.io/right-click-to-necromance)).

Press **F1** in-game to open a menu listing every unit type found in the game's resources and spawn them (singly, in custom batches, or one of every type) directly into your army.

![RCTN Unit Spawner F1 Menu](preview.png)

## How it works
The mod scans `Resources/enemies`, `Resources/flocks`, and your active `MyFlock` army for `Flockie` unit prefabs (deduplicating by name). When you spawn a unit, it instantiates the prefab directly under the player's army root so the game's own `Flockie.Start()` registers it into `MyFlock`, applies the ally sprite library (`allyLibrary`), and updates the HUD.

## Game technical details
| Item | Value |
|---|---|
| Unity version | 5.2.1f1 |
| Scripting backend | **Mono** (`RCTN_Data\Managed\Assembly-CSharp.dll`) |
| Architecture | **32-bit (x86)** -> requires **BepInEx 5 x86** |
| Army manager | `MyFlock` (`MyFlock.instance`, list `flockies`, cap `numMax`) |
| Unit class | `Flockie` (subclasses `Caster` = mage, `FlockieTitan`) |

## Step-by-step install (fresh machine / reinstall)
1. Download **BepInEx 5.x `win_x86`** (e.g. `BepInEx_win_x86_5.4.23.6.zip`) from
   https://github.com/BepInEx/BepInEx/releases  (a copy is in `deps\`). Do **not** use x64 or BepInEx 6.
2. Extract the zip **into the game folder** - the folder that contains `RCTN.exe` - so that
   `winhttp.dll`, `doorstop_config.ini` and the `BepInEx` folder sit next to `RCTN.exe`.
3. Run the game once, then quit. This creates `BepInEx\config\BepInEx.cfg`.
   (With the default settings Unity 5.2 **crashes at startup** - fix it in the next step.)
4. **Required for this old Unity version:** open `BepInEx\config\BepInEx.cfg`, find the
   `[Preloader.Entrypoint]` section and change
   ```
   Type = Application
   ```
   to
   ```
   Type = MonoBehaviour
   ```
   (Leave `Assembly = UnityEngine.dll` and `Method = .cctor`.)
5. Copy `RCTNUnitSpawner.dll` (from `bin\`) into
   `Right Click to Necromance\BepInEx\plugins\` (a sub-folder such as `plugins\RCTNUnitSpawner\` is fine).
6. Launch `RCTN.exe`, start a game, press **F1**.

## Using the menu
* Click a unit in the list to select it.
* **Spawn 1** / **Spawn batch** (pick 1/5/10/25/50 or type a number) / **Spawn 1 of EVERY type**.
* **Refresh unit list** rescans the game's resources.
* Drag the window by its title bar. Press F1 again to close.
* Buttons are greyed out until you are inside a run.

Settings file (created on first launch): `BepInEx\config\com.natal.rctn.unitspawner.cfg`
(`ToggleKey`, `MaxBatch` default 200, `SpawnRadius` default 80).

## Known quirks
* Clicking inside the menu is also seen by the game, so the army may walk toward the click.
* Spawning ignores the necromancy cap, so the HUD army bar can overfill.
* Large batches (hundreds) may slow the game - the units are all real, fighting units.
* Spawn behaviour was verified by code analysis and the plugin loads cleanly in a headless run; I could not play the game interactively here, so report any errors found in the log.

## Troubleshooting
* Log file: `BepInEx\LogOutput.log` - look for `Loading [RCTN Unit Spawner 1.0.0]` and `Catalog: N unit types`.
* Game crashes on start: make sure step 4 was applied; if it still crashes try `Type = Camera`, and/or
  set `HarmonyBackend = cecil` under `[Preloader]`.
* Menu does not appear: check the log, and that the dll is under `BepInEx\plugins`.

## Uninstall
Delete `winhttp.dll` (disables BepInEx entirely) or just the plugin dll in `BepInEx\plugins`.

## Rebuild from source
`powershell -ExecutionPolicy Bypass -File build.ps1`  (uses the .NET Framework C# 5 compiler and the
game's own DLLs; source in `src\RCTNUnitSpawner.cs`).
