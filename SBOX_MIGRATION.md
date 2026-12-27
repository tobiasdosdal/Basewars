# BaseWars [RGaming] — s&box Conversion Guide

This repository has been converted from the legacy Garry's Mod Lua gamemode (`gamemode/`, `entities/`) into a modern **s&box Scene + Component C# + Razor UI** project.

> The original Lua files in `gamemode/` and `entities/` have been kept intact for reference and are excluded from compilation via `Compiler.IgnoreFolders` in `basewars.sbproj`.

## Opening & Running in s&box

1. Open the **s&box Editor**.
2. Click **Open Project** and select `basewars.sbproj` in the root of this folder.
3. Open `Assets/scenes/main.scene` and press **Play** (or **Play Multiplayer**).

## Controls

| Key | Action |
| --- | --- |
| `W A S D` / `Space` / `Shift` / `Ctrl` | Move / Jump (Double Jump with drug) / Sprint / Crouch |
| `B` | Toggle Buy Menu (Printers, Structures, Weapons, Drugs, Gear, Factions & Allies) |
| `E` | Interact with structures (Resupply printers, Build/Toggle turrets, Collect money, Arm/Defuse Big Bomb, Use Dispenser/Radar/DrugLab) |
| `U` | Upgrade the structure you are looking at (Levels 1 & 2) |
| `Mouse1` / `R` | Fire / Reload weapon |
| `1`–`5` / Scroll | Switch equipped weapons |
| `Tab` | Hold to view Scoreboard |

## GMod Lua → s&box C# Mapping

| Original GMod Lua | New s&box C# / Razor |
| --- | --- |
| `info.txt` | `basewars.sbproj`, `ProjectSettings/Input.config`, `ProjectSettings/Collision.config`, `Assets/scenes/main.scene` |
| `gamemode/vars.lua` | `Code/Core/BaseWarsConfig.cs`, `Code/Catalog/ShopCatalog.cs` |
| `gamemode/init.lua`, `Income.lua` | `Code/Core/BaseWarsGameManager.cs`, `Code/Core/FactionInfo.cs` |
| `gamemode/player.lua`, `money.lua` | `Code/Player/BaseWarsPlayer.cs` (uses `FileSystem.Data` JSON persistence) |
| `gamemode/drugs.lua`, `shared.lua` | `Code/Player/PlayerDrugController.cs` (all 15 drugs + overdose + Stun/Burn/Poison) |
| `entities/entities/base_structure` | `Code/Structures/BaseStructure.cs` |
| `money_printer_*` (all 7 tiers) | `Code/Structures/MoneyPrinter.cs` |
| `prop_moneybag` | `Code/Structures/MoneyBag.cs` |
| `powerplant` & `superpowerplant` | `Code/Structures/PowerGenerator.cs` |
| `auto_turret` & `auto_turret_gun` | `Code/Structures/AutoTurret.cs` |
| `dispenser` | `Code/Structures/Dispenser.cs` |
| `radartower` | `Code/Structures/RadarTower.cs` |
| `spawnpoint` | `Code/Structures/SpawnPointStructure.cs` |
| `drug_lab` / `meth_lab` | `Code/Structures/DrugLab.cs` |
| `bigbomb` | `Code/Structures/BigBomb.cs` |
| `entities/weapons/*` | `Code/Weapons/WeaponDefinitions.cs`, `Code/Weapons/PlayerWeaponInventory.cs` |
| `cl_init.lua`, `cl_menu.lua`, `cl_scoreboard.lua` | `Code/UI/BaseWarsHud.razor`, `Code/UI/BuyMenu.razor`, `Code/UI/Scoreboard.razor` |

## Replacing Placeholder Visuals

All structures and players use built-in `models/dev/box.vmdl` with color-coded tints so the gamemode is playable immediately without external Source 1 (CS:S / TF2) assets. You can replace them with Source 2 `.vmdl` models or custom Prefabs directly in the s&box Editor (e.g., assigning a custom `PlayerPrefab` on `BaseWarsGameManager`).
