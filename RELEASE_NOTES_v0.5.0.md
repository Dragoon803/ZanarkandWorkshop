# Zanarkand Workshop v0.5.0

This update introduces four new editors, expands customization options in existing editors, and improves data preservation, usability, and overall functionality.

## New Editors

### Monster Arena Editor
- Customize Monster Arena location names and monster assignments.
- Add or remove monsters from individual locations.
- Change the battle associated with each monster.
- Adjust the price required to fight each monster.
- Newly added monsters can have their own battle prices, which are automatically added to the pricing data.

### Character Starting Data Editor
Customize each character's starting data, including:
- Base stats and poison damage percentage.
- Starting abilities, Overdrives, and equipment.
- Overdrive modes and the number of uses required to unlock them.
- Starting AP and Sphere Levels.
- Battle history and membership status.

### Weapon & Armor Editor
- Customize equipment ownership, power, critical hit bonus, equipment type, and damage formula.
- Modify ability slots, equipped abilities, and equipment flags.
- Change equipment names and appearances.
- View in-game equipment requirements. These values are displayed for reference and cannot be edited.

### Shop Editor
- Add items and equipment to their corresponding shops.
- Adjust prices through the Prices tab.
- Added an **Update Ability Prices** button to automatically update the pricing table with custom abilities.

## Editor Improvements

### Monster Editor
- Added a Replace Multiple button to the auto ability section of the monster's loot table.

### Battle Formation Editor
- Added a Camera Editor tab.
- Added the ability to enable or disable voice lines.

### Sphere Grid Editor
- Added a Link Points calculator based on the game's native calculations.
- Reorganized minor UI elements in the Node Editor and Link Editor.

### Treasure Map Editor
- Corrected several incorrectly named maps.
- Information messages now appear in the top-right corner of the graph window instead of the center.

### Battle Script Editor
- Redesigned the interface for a cleaner, simpler appearance.
- Added **Add New Line** to insert new lines into battle scripts.
- Added **Change Operation** to replace existing script operations.
- Relaxed several editing restrictions to provide greater control over battle scripts.
- Potentially disruptive or game-breaking edits now display warnings before saving, identifying the affected locations and providing guidance for correcting them.

### Auto Ability Editor
- Added **Add Recipe** and **Remove Recipe**, allowing multiple customization recipes to be assigned to the same ability.
- Added **Add Ability**, **Copy Ability**, and **Remove Ability** to manage custom abilities.
- Added **Change Menu Order** to the Recipe tab, allowing users to change the order in which abilities appear in the game's customization menu. Requires `Kaizou.bin`.

**Note:** Newly added abilities do not automatically update equipment names or models. These are determined by the game's native ID and naming calculations and require additional game-side modifications.

### Debug Tools
- Updated debug tools using the latest available data from the Fahrenheit project.
- Redesigned the Weapon section of the Inventory Editor.

## General Improvements & Fixes
- Improved data preservation across editors. Files are now updated more selectively to reduce the risk of overwriting unrelated data.
- Added editor titles to clearly identify the currently open editor.
- Organized dropdown options alphabetically, with their corresponding IDs displayed.
- Dropdown names now reflect the names defined in the current project.