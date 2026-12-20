# Human Test Plan 00: Capture Fixture Worlds

Feature: Phase 0 of the update plan, fixture capture (GitHub issue: TBD, add number when created)

## Purpose

The editor must read and write the NBT formats of five Minecraft eras. Scripts cannot create real-format worlds, so a person must make one small world per era in the real game. Those worlds become the fixtures that the automated tests load and save.

The five eras:
- Era 1: 1.7.x and 1.8 (numeric item ids, Damage values, slot numbers 0-35 and 100-103)
- Era 2: 1.9 to 1.12 (adds the offhand, slot -106)
- Era 3: 1.13 to 1.20.4 (string item ids, `tag` compound, flattening). Capture 1.16 and 1.20.4.
- Era 4: 1.20.5 to 1.21.4 (item components replace `tag`). Capture 1.21.1.
- Era 5: 1.21.5 to 26.4 (newest format). Capture 1.21.5 and 26.4.

## Prerequisites

- The official Minecraft Launcher (or Prism/MultiMC) installed. A read-only scan of this PC on the date this plan was written found no Minecraft install: no `%APPDATA%\.minecraft`, and no Prism, MultiMC, CurseForge, Modrinth or other launcher folders. So every version below must be installed fresh. Create one launcher installation or instance per version. Do not reuse an existing world.
- A Minecraft Java account that can launch these versions. Old versions (1.7.x, 1.8) work with the official launcher by adding an installation and enabling "Historical" versions in the launcher settings.
- Free disk space for each version (about 1 GB total is enough).
- The folder `F:\Projects\vs2026\Z098-INVedit\tests\fixtures\` (it is fine if it does not exist yet; you will create the subfolders).

Versions to capture, one world each:
- era1: 1.7.10 (and optionally 1.8.9)
- era2: 1.12.2
- era3: 1.16.5 and 1.20.4
- era4: 1.21.1
- era5: 1.21.5 and 26.4

## Steps

Repeat steps 1 to 12 for every version listed above. Use the same item set every time so results can be compared across eras.

1. In the launcher, create an installation for the version and start it.
   Expected: the game reaches the main menu with no mods.

2. Create a new singleplayer world named exactly `INVedit-Fixture`. Game mode Creative, cheats allowed, world type Superflat (any type is fine, but Superflat is small and quick).
   Expected: you spawn in the world.

3. Fill the hotbar (slots 1 to 9) with different items and different counts. Suggested set: 1 dirt, 2 cobblestone, 7 torches, 16 arrows, 32 apples, 64 stone, 64 oak planks, 5 gold ingots, 1 compass. Use items that exist in that version (substitute if needed, and write down what you substituted in the notes).
   Expected: nine hotbar slots with visibly different counts.

4. Add a damaged tool: take an iron pickaxe, put it in the hotbar or main inventory, and damage it (mine blocks in Survival for a short while, or use an anvil or the command `/give` with damage data on versions that support it). It must show a partly used durability bar.
   Expected: the durability bar is partly drained.

5. Add an enchanted sword: an iron or diamond sword with Sharpness (any level) and Unbreaking. Use an anvil with enchanted books, or `/enchant` (1.7 onward with cheats).
   Expected: the sword shows an enchantment glint and the tooltip lists both enchantments.

6. Add an enchanted book (for example Mending on 1.9+, or Protection on 1.7/1.8) in the main inventory.
   Expected: the book has a glint and shows its enchantment in the tooltip.

7. Add a named and lored item. Rename an item with an anvil (for example a stick named `Test Stick`). For lore, on 1.13 and later use a command appropriate to the version (`/give` with display name and Lore in the item data on 1.13-1.20.4, item components on 1.20.5 and later). On 1.7 to 1.12 lore needs a `/give` command with a `display` tag. If lore is too hard on a version, write that in the notes and keep the name only.
   Expected: the item tooltip shows the custom name and, where possible, lore text.

8. Add a player head. Use any head (for example from Creative inventory on 1.7 to 1.12, or `/give @s player_head` with an owner on newer versions). A head with a known owner name is preferred.
   Expected: a head item sits in the main inventory.

9. Add a dyed leather armor piece: put leather armor in a cauldron with water and dye, or use a crafting grid with dye, to get a coloured leather chestplate (or any leather piece). Place it in the main inventory, not worn.
   Expected: the leather piece is visibly coloured, not the default brown.

10. Add a written book and a writable book. Write a few lines in a writable (book and quill) item and sign one copy so it becomes a written book (give it a title and author). Keep one unsigned book and quill with some text, and keep one signed written book.
    Expected: the inventory holds one signed written book (title and author shown) and one unsigned book and quill with text.

11. Fill each armor slot (helmet, chestplate, leggings, boots) with different armor, preferably four different materials (for example leather, iron, gold, diamond). On Era 2 and later, also put an item in the offhand slot (for example a shield or a torch). Era 1 has no offhand, so skip that part there.
    Expected: all four armor slots filled, and the offhand holds an item (Era 2 and later).

12. Place an ender chest, open it, and put several different items inside (for example 3 different items with different counts, one of them enchanted). Close it. Then save and quit to the title screen so the world is written to disk.
    Expected: the game saves and returns to the main menu with no errors.

13. Copy the world to the fixture folder. Open the world folder (default `%APPDATA%\.minecraft\saves\INVedit-Fixture`; for Prism/MultiMC use the instance's `saves` folder). Copy the whole `INVedit-Fixture` folder to `F:\Projects\vs2026\Z098-INVedit\tests\fixtures\<era>\<version>\`, for example:
    - `tests\fixtures\era1\1.7.10\INVedit-Fixture`
    - `tests\fixtures\era2\1.12.2\INVedit-Fixture`
    - `tests\fixtures\era3\1.16.5\INVedit-Fixture` and `tests\fixtures\era3\1.20.4\INVedit-Fixture`
    - `tests\fixtures\era4\1.21.1\INVedit-Fixture`
    - `tests\fixtures\era5\1.21.5\INVedit-Fixture` and `tests\fixtures\era5\26.4\INVedit-Fixture`
    Expected: each folder contains `level.dat`, a `region` folder, and the player data (`playerdata\<uuid>.dat` on 1.7.6 and later; the player is inside `level.dat` for older saves and singleplayer). A `level.dat` exists in every copy.

14. In the same folder, add a plain text file `ITEMS.txt` listing exactly what you placed (item, count, slot) and any substitutions. The tests will compare against this.
    Expected: `ITEMS.txt` sits next to `level.dat`.

15. Write down the Minecraft version string, and note anything that did not work (lore, offhand, and so on) in the Notes section below.

## Important notes before anything is committed

- Player UUID and player name appear in the world files (`playerdata\<uuid>.dat`, `stats`, `advancements`, and inside `level.dat`). These will be scrubbed by an agent before anything is committed to git. Decision H (how and whether to scrub, and whether to commit fixtures at all) is still open, so do not commit or push anything yet. Leave the fixtures only in the working folder.
- Mojang assets must not be committed. Do not copy any game jar, `versions\` folder, `assets\` folder, `resourcepacks`, textures or any other file from the game install. Only the `INVedit-Fixture` world folders go into `tests\fixtures\`.
- Do not edit the copied worlds. The tests treat them as read-only originals.

## Result

Pass: all planned versions have an `INVedit-Fixture` copy with `level.dat` and `ITEMS.txt`, and every item type from steps 3 to 12 was placed (or a substitution is noted).
Fail: any version is missing or the world could not be saved.

Result (circle one): PASS / FAIL

Per-version checklist (mark each as done):
- 1.7.10: ____
- 1.8.9 (optional): ____
- 1.12.2: ____
- 1.16.5: ____
- 1.20.4: ____
- 1.21.1: ____
- 1.21.5: ____
- 26.4: ____

Tester and date: ____________________

Notes (substitutions, missing features, problems):

____________________________________________________________
