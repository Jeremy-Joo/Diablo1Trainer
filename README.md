# Diablo 1 & DevilutionX Trainer — Item Option Generator & Save Editor

A portable **.NET 8 WPF** tool for **Original Diablo 1 (1.00 ~ 1.09b)** and **DevilutionX (1.5 / 1.6+)**, implementing authentic Diablo 1 item generation, real-time memory editing, and visual `.sv`/`.hsv` character save editing.

## Features

- **Authentic Item Option Generator (`GetItemBonus` / `GetItemPower` / `GetBookSpell` / `CheckUnique`)**
  - Exact Diablo 1 Borland LCG PRNG (`0x015A4E35 * seed + 1`) and `ItemCreateFlags` (`CF_*`) bit layout.
  - 157 base items, 83 prefixes, 95 suffixes, 90 uniques, and 37 spells extracted directly from original Diablo 1 / `devilution` data.
  - Supports **Legit Random Roll**, **Manual Affix / Book / Gold Builder** (with legit PLIType & Good/Evil filter), and **Unique Item Browser**.
  - Toggle between **Original Diablo 1** and **DevilutionX** rule modes.
  - Exports JSON, 19-byte `ItemPack` Hex, and 368-byte native `ItemStruct` Hex.

- **Diablo 1 In-Game UI Style Save Editor (`.sv` / `.hsv`)**
  - Pure C# MPQ + custom Diablo 1 SHA-1 codec reader/writer with automatic `.bak` backup on save.
  - **Character Sheet (`C`)**: Name, Class, Level (1–50), Experience / Next Level EXP, Unspent Stat Points, Gold, Base Str/Mag/Dex/Vit (with class max & live Base AC / To Hit / Dmg Bonus), Life / Mana (`1/64` fixed-point), Town Warps (`Catacombs` / `Caves` / `Hell`), Diablo Kill Rank, and **Spell Book** (`pSplLvl[1..36]` + `pMemSpells` with original English spell names).
  - **Proportional Auto-Scaling (`DiabloHeroRules`)**: Automatically scales EXP (`ExpLvlsTbl`), Stat Points (`+5/level`), Life, and Mana proportionally using exact `player.cpp` class formulas when Level, Vitality, Magic, or Class changes (with toggle for manual override).
  - **Visual Inventory (`I`)**: 7-slot Equipment Paperdoll, 10×4 `InvGrid` (exact multi-cell item footprints; click empty cells to choose exact drop coordinates), and 8-slot Belt bar.

- **Original `Diablo.exe` Real-Time Memory Trainer**
  - Win32 `ReadProcessMemory` / `WriteProcessMemory` support with 1.00 / 1.08 presets and automatic pattern scan for 1.09/1.09b.
  - Live HP/Mana restore, Gold edit, and direct item injection into Inventory, Equipment, or Cursor (`HoldItem`).

- **DevilutionX Integration**
  - **Legit Seed Finder**: Searches valid PRNG seeds matching desired base + prefix + suffix for 100% legit saves & multiplayer.
  - Debug commands, 19-byte `ItemPack`, and **DevilutionX 1.6+ Lua Mod** exporter.

- **9-Language UI & Portable Settings**
  - Languages: Korean, English, Japanese, Simplified Chinese, Traditional Chinese, Spanish, Russian, German, French.
  - Zero hardcoded paths: automatically discovers Diablo 1 / DevilutionX save folders and remembers last-used paths in `%AppData%\Diablo1Trainer\settings.json`.

## Build & Run

Requires [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows:

```powershell
dotnet build Diablo1Trainer.csproj
dotnet run --project Diablo1Trainer.csproj
```
