# Zanarkand Workshop

<p align="center">
  <img src="ZanarkandWorkshop/Assets/ZanarkandWorkshop.png" alt="Zanarkand Workshop logo" width="560"/>
</p>

## Modern all-in-one toolkit for editing Final Fantasy X HD Remaster game data.
Zanarkand Workshop is under active development, with new tools, improved workflows, and ongoing enhancements. Originally based on osdanova/FFXProjectEditor v1.2, it has grown into a significantly expanded editor.

Modify auto abilities, redesign monster battle AI, customize commands, adjust encounter formations, and more.

This README describes **v0.5.0**, including the Monster Arena, Character Starting
Data, Weapon & Armor, and Shop editors, expanded Auto Ability customization,
and readable Battle Script editing.

## Features
* Monster Editor
* Monster Battle Script Editor
* Auto Ability Editor
* Item Editor
* Player & Aeon Commands Editor
* Standard Monster Commands Editor
* Boss Commands Editor
* Battle Formation Editor
* Rikku Mix Editor
* Sphere Grid Editor
* Treasure Map Editor
* Monster Arena Editor
* Character Starting Data Editor
* Weapon & Armor Editor
* Shop Editor
* Live Memory Utilities
* Inventory Tracker
* Arena Tracker
* Live Battle Tracker

  ### ⚠️ Compatibility Warning

It is strongly recommended that you **do not edit game files with other modding tools and then load those same files into Zanarkand Workshop**.

Different modding tools may modify or structure game data differently, which can cause compatibility issues, unexpected behavior, or errors when Zanarkand Workshop attempts to read or modify those files.

For the most reliable experience, use **clean, unmodified game files** as the starting point when working with Zanarkand Workshop.
## Getting Started

Download the latest Windows package from [Releases](https://github.com/Dragoon803/ZanarkandWorkshop/releases),
extract it, and run `ZanarkandWorkshop.exe`.

Extract the game files using an extractor such as [VBF Browser](https://www.nexusmods.com/finalfantasy12/mods/3).

The folder that the app uses (and needs to be loaded) is `ffx_ps2/ffx/master`.
Inside this folder are directories containing data for every region. Currently,
this tool only supports US game data; both `new_uspc` and `jppc` are needed.

I recommend using the [External File Loader](https://www.nexusmods.com/finalfantasyxx2hdremaster/mods/150).
This creates a `mods` folder inside your FFX folder where custom files can be
loaded by the game. Once installed, copy your `master` folder to
`mods/ffx_ps2/ffx/` and load that folder in the editor to immediately modify
the files used by the game.

**It is also recommended that you keep a clean version of the master files, as
they are needed for the recovery feature of this program.**

## How to use

Click **Open Project Folder...** and select your master folder. The app detects
the running game automatically; the **FFX Connected** indicator shows the
connection status.

<details>
<summary>View welcome screen</summary>

<img src="ReadmeAssets/ZW_Welcom_Screen.png" alt="Welcom Screen" width="900"/>

</details>

Most editor footers provide **Undo**, **Redo**, **Undo All**, and **Save**.
`Ctrl+Z` undoes; `Ctrl+Y` and `Ctrl+Shift+Z` redo. These use the same editor history as the buttons. When leaving
an editor with pending changes, choose **Save**, **Discard**, or **Cancel**.
Use **File > Save As** to create a complete copy of the active project under a
new project name.

<details>
<summary>View help guides</summary>

<img src="ReadmeAssets/ZW_Guide_1.png" alt="Guide 1" width="720"/>

<img src="ReadmeAssets/ZW_Guide_2.png" alt="Guide 2" width="720"/>

<img src="ReadmeAssets/ZW_Guide_3.png" alt="Guide 3" width="720"/>

</details>

### Monster Editor

* Live testing: Monster changes are loaded when combat starts, so a saved
  monster file applies to the next encounter.

Edit monster stats, elemental affinities, status resistances, loot drops, and
other properties. Use **Replace Multiple** in the loot Auto Ability controls
to replace abilities across multiple entries.

Use **Recovery > Restore Original Status** to restore the Status tab from your
original game files while preserving edits to Loot and Battle Script.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Monster_Editor_1.png" alt="Monster Editor 1" width="900"/>

</details>

### Monster Battle Script Editor

Edit attacks, targets, conditions, jumps, shared values, and other monster
behavior using readable operations. Select a worker, function, and line to
inspect and edit its operations and operands. Use **Add New Line** to insert
instructions and **Change Operation** to replace an operation. Copying,
replacement, deletion, random range inputs, and previews support more detailed
script changes; advanced hex editing is also available.

Potentially disruptive edits display warnings before saving, with affected
locations and guidance for reviewing them. Review these warnings and test your
changed behavior in game.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Monster_Editor_2.png" alt="Monster Editor 2" width="900"/>

</details>

### Items

* Live testing: Loaded when the game starts. The **Load Ingame** button can be
  used to see changes without restarting.

Edit item names, descriptions, targeting, effects, formulas, elements, statuses,
and related properties.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Item_Editor.png" alt="Item Editor" width="900"/>

</details>

### Rikku Mix Recipes

Edit the result command produced by any two usable items. Recipes are loaded
from `jppc/battle/kernel/prepare.bin` and command names come from
`new_uspc/battle/kernel/command.bin`.

Search or sort the recipe list, choose ingredients and results from dropdowns,
then save the updated Mix table.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Rikku_Mix_Editor.png" alt="Rikku Mix Editor" width="900"/>

</details>

### Auto Abilities

Edit the Auto Abilities used by weapons and armor. The editor reads
`new_uspc/battle/kernel/a_ability.bin` and the customization recipes stored in
`jppc/battle/kernel/kaizou.bin`.

Either file can be edited independently. If one is missing, its corresponding
tab is disabled and saving updates only the file that was loaded. The editor
refuses to open only when both files are missing.

Use **Add Ability**, **Copy Ability**, and **Remove Ability** to manage custom
Auto Abilities. New abilities do not automatically update equipment names or
models: these depend on the game's native ID and naming calculations and may
require additional game-side modifications.

The **Properties & Effects** tab includes:

* The ability name and description.
* Basic display and grouping properties.
* Elemental effects.
* Permanent, temporary, and extra status effects.
* Direct stat increases and the percentage increase amount.
* Separate Strength, Magic, Defense, and Magic Defense calculation bonuses.
* Confirmed special effects such as Sensor, Counterattack, Auto-Potion,
  Break Damage Limit, No Encounters, and Capture.

Direct stat increases change the stored combat stat and remain subject to that
stat's normal cap. The four Bonus flags do not change the displayed combat stat;
they apply separately during the game's calculations.

The **Recipe** tab controls whether the ability is customized onto weapons or
armor, the required item, and the required quantity. Recipe quantities are
limited to the game's inventory maximum of 99. Use **Add Recipe** and **Remove
Recipe** to manage multiple recipes for an ability. **Change Menu Order** lets
you adjust customization menu ordering when `kaizou.bin` is available.

Names and descriptions use the same supported-character, cyan-formatting, and
line-break rules described under **General text editing**. Saving rebuilds the
text offsets in `a_ability.bin` and writes the corresponding recipe changes to
`kaizou.bin`.

Use **Restore Original Ability** to recover only the selected ability's
properties, text, and matching recipe. Other Auto Abilities remain unchanged,
and Save rebuilds valid text offsets for the current file.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Auto_Ability_Editor_1.png" alt="Auto Ability Editor 1" width="900"/>

<img src="ReadmeAssets/ZW_Auto_Ability_Editor_2.png" alt="Auto Ability Editor 2" width="900"/>

</details>

### Player & Aeon Commands Editor

Edit the commands used by the party and Aeons.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Player_Aeon_Commands_Editor.png" alt="Player Aeon Commands Editor" width="900"/>

</details>

### Standard Monster Commands Editor

Edit commands used by standard enemies.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Standard_Monster_Commands_Editor.png" alt="Standard Monster Commands Editor" width="900"/>

</details>

### Boss Commands Editor

Edit commands used by bosses.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Boss_Commands_Editor.png" alt="Boss Commands Editor" width="900"/>

</details>

### Battle Formations

Edit which monsters appear in a battle and adjust their positions. When the
required clean Original Game Files are configured, the position layout displays
the battlefield surface for encounters whose map data can be rendered.

Use the **Camera Editor** tab to adjust battle cameras. Voice-line controls
allow you to enable or disable formation voice lines.

Changed formation saves retain verified copies of the previous files in
`Backups/Battle Formations` beside the ZW executable, with up to 20 versions per
project/file. Unchanged saves do not create backups. Keep this folder when
moving your ZW installation; these backups are separate from clean-original
Recovery files.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Battle_Formation_Editor_1.png" alt="Battle Formation Editor 1" width="900"/>

<img src="ReadmeAssets/ZW_Battle_Formation_Editor_2.png" alt="Battle Formation Editor 2" width="900"/>

</details>

### Sphere Grid Editor

Visually edit the Original, Standard, and Expert Sphere Grids. Select a node to
change its type, section color, or position. You can also click and drag nodes to
change their location. Click on a connecting line to edit its link. Section colors
are saved as Zanarkand Workshop project metadata.

The editor can create nodes and links and find/replace node types. Link creation
uses a guided Node A then Node B workflow and defaults to a straight link. A new
node or link can be removed with **Undo** as long as the grid has not been saved;
after it is saved, the editor cannot delete it.

The editor limits grids to 860 nodes, Standard and Original grids to 1,021
total links, Expert grids to 934 links, and each node to five usable connections.
The **Link Points** calculator estimates usage from the grid data using the
game's native calculations. This is a diagnostic estimate; its runtime behavior
is still being verified.

Use **Recovery** to restore the game's original grids. Start a new game when
testing a redesigned Sphere Grid so the game loads the new grid data cleanly.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Sphere_Grid_Editor.png" alt="Sphere Grid Editor" width="900"/>

</details>

### Treasure Map Editor

View treasure chests on interactive maps reconstructed from your own game
files. Filter the field list, select a field, click a chest icon, or use
**Previous Chest** and **Next Chest** to inspect every detected chest—even one
without a visible map icon. Browsing fields, map states, chests, and conditional
chest contents does not create an edit. Change the reward type, reward, and
quantity for Gil, items, key items, weapons, and armor. Chest positions are
shown for reference and are not edited.

Required files: `jppc/battle/kernel/takara.bin`, `buki_get.bin`,
`jppc/map` with `mapout.vpa` files, and `jppc/event/obj` with `.ebp` files.
Only `takara.bin` is changed when you save.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Treasure_Map_Editor.png" alt="Treasure Map Editor" width="900"/>

</details>

### Monster Arena Editor

Customize location names and monster assignments, add or remove monsters from
locations, select their encounter battles, and adjust fight prices. New entries
can have their own prices. Capture IDs come from the selected monster's project
file and can be configured in Monster Editor. Entry and price edits undo together;
removing an entry retains its price.

Roster expansion and custom battle targets are experimental. Follow the editor's
capture-registration prompts and test the resulting encounters in game.

The editor uses `new_uspc/help/mon_boku/mon_boku.sps2` and
`jppc/help/mon_data/mon_data.bin`. Roster expansion also uses
`new_uspc/help/mon_boku/gnm/mon_boku_page.sps2`; custom targets use battle files
and `jppc/event/obj/na/nagi0700/nagi0700.ebp`.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Monster_Arena_Editor.png" alt="Monster Arena Editor" width="900"/>

</details>

### Character Starting Data Editor

Customize each character's starting stats, poison damage percentage, abilities,
Overdrives, equipment, Overdrive modes and unlock counts, AP, Sphere Levels,
battle history, and membership status. These are starting defaults; test them
with a new game.

The editor uses `new_uspc/battle/kernel/ply_save.bin`. Starting abilities also
use `jppc/battle/kernel/party.bin`, and starting equipment uses `weapon.bin`
in that same folder.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Starting_Data_Editor.png" alt="Starting Data Editor" width="900"/>

</details>

### Weapon & Armor Editor

Edit starting and reward equipment, including ownership, power, critical hit
bonus, equipment type, damage formula, ability slots, abilities, and flags.
Change shared equipment names and appearances. In-game equipment requirements
are shown for reference and cannot be edited.

Equipment data comes from `jppc/battle/kernel/weapon.bin` and `buki_get.bin`.
Names and appearances use `new_uspc/battle/kernel/w_name.bin`; starting
assignments also use `ply_save.bin` in that same folder.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Weapon_Armor_Editor_1.png" alt="Weapon Armor Editor 1" width="900"/>

<img src="ReadmeAssets/ZW_Weapon_Armor_Editor_2.png" alt="Weapon Armor Editor 2" width="900"/>

</details>

### Shop Editor

Add items and equipment to shops and adjust prices through the **Prices** tab.
Use **Update Ability Prices** to update pricing data for custom Auto Abilities.
Equipment templates and prices may be shared between entries; buy-price
previews are estimates.

Shop files are in `jppc/battle/kernel`: `item_shop.bin` for items,
`arms_shop.bin` and `shop_arms.bin` for equipment, and `item_rate.bin` and
`arms_rate.bin` for prices.

<details>
<summary>View screenshots</summary>

<img src="ReadmeAssets/ZW_Shop_Editor_1.png" alt="Shop Editor 1" width="900"/>

<img src="ReadmeAssets/ZW_Shop_Editor_2.png" alt="Shop Editor 2" width="900"/>

</details>

## General text editing

These rules apply across editable game-text fields in Zanarkand Workshop,
including monster names, Sensor and Scan text, items, and command names and
descriptions, as well as Auto Ability names and descriptions.

### Cyan formatting

Wrap text in `[cyan]` and `[/cyan]` to use the game's cyan formatting:

```text
Weak against [cyan]Fire[/cyan].
```

The tags are editor notation. In the game, `Fire` is displayed in cyan and the
brackets are not shown. Tags are case-insensitive, although the lowercase form
is recommended. Keep opening and closing tags paired and correctly ordered.

### Line breaks

Press Enter in a multiline field to insert a game line break. Visual wrapping
inside an editor field does not insert a line break unless Enter was pressed.
The game controls the final text-box width and pagination, so review longer
text in game.

### Supported characters and validation

FFX uses its own limited character table rather than Unicode. If text contains
a character that cannot be encoded, Zanarkand Workshop reports an error instead
of writing damaged text. Replace unsupported smart quotes, symbols, or accented
characters with a supported equivalent and save again.

## Utilities
If you only want to use the Utilities, simply open the app when the game is open and use them, no need to set anything up.

* Available only while an active session of FFX is running.
* Zanarkand Workshop will automatically connect.
* Check **FFX Connected** in the top-right corner for confirmation.
* Utilities are only compatible with the Windows Steam version.
* Utilities are compatible with [Untitled Project X](https://steamcommunity.com/sharedfiles/filedetails/?id=683802394).
* To refresh Utility data, it has to be reopened (excluding the Battle Tracker).

Tools to play around with the game.

### Debug Menu

Resides inside the Utilities menu. A configuration menu with debug options.

### Battle Tracker

A menu to see and modify ally and enemy data. Autorefresh can be enabled, but
editing and loading data is disabled while it is autorefreshing.

### Inventory Tracker

See all of your inventory and edit it as needed. You can also sell equipment in
bulk.

### Arena Tracker

Keep tabs on your arena captures.

## Made with

* .NET
* Avalonia UI
* MemorySharp (compiled branch that supports x64 apps)

## Building from source

Requirements:

* Windows
* [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

From the repository root:

```powershell
dotnet restore .\ZanarkandWorkshop.sln
dotnet build .\ZanarkandWorkshop.sln -c Release --no-restore
```

The executable is written to
`ZanarkandWorkshop/bin/Release/net8.0/ZanarkandWorkshop.exe`.

To create the ready-to-distribute, self-contained Windows ZIP used for GitHub
Releases:

```powershell
.\scripts\build-release.ps1 -Version 0.5.0
```

The package is written to `artifacts/ZanarkandWorkshop-v0.5.0-win-x64.zip`.
Pushing a version tag such as `v0.5.0` runs the same packaging process on
GitHub and creates a draft release for review.

## Project status

Zanarkand Workshop is under active development. Back up modded game files before
editing them and review the release notes before upgrading. Version 1.0.0 is
reserved for a future stable milestone.

See [CHANGELOG.md](CHANGELOG.md) for detailed changes, the release notes accompanying each download for major updates, and [NOTICE.md](NOTICE.md)
for project provenance and licensing information.

## Special Thanks

The knowledge on the files was shared by the FFX community folks. Check out the
[Fahrenheit project](https://github.com/peppy-enterprises/fahrenheit/tree/main)
to learn more.

Big thanks to [Karifean/FFXDataParser](https://github.com/Karifean/FFXDataParser)
and their knowledge of monster Battle Script structure.

Another big thanks to the
[Cid's Salvage Ship](https://discord.gg/yAQc3ngwDF) Discord community. They've
been an enormous help with FFX modding. Check them out if you're interested.
## Contact
You can find me in the Cid's Salvage Ship community discord. Questions and feedback about Zanarkand Workshop are welcome there.
