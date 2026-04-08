# CLAUDE.md — Project-XNA

## Project Overview

A **Terraria-style 2D sandbox game** built with **C#** and **Microsoft XNA Framework 4.0** targeting Windows (x86). Features procedural world generation, mining, crafting, dynamic lighting, day/night cycles, and inventory management.

- **Language:** C# (.NET Framework 4.0 Client Profile)
- **Engine:** XNA Framework 4.0 (Reach profile)
- **Platform:** Windows x86 (32-bit)
- **Namespace:** `Project_XNA`
- **Tile size:** 16×16 pixels
- **Window:** 1280×720 (resizable)

## Repository Structure

```
Project-XNA/
├── CLAUDE.md                          # This file
├── README.md                          # Project README
├── Project XNA.sln                    # Visual Studio 2010 solution
├── generate_sprites.ps1               # PowerShell script to generate tile sprites
└── Project XNA/
    ├── Project XNA/                   # Main game project (C# source)
    │   ├── Properties/
    │   │   └── AssemblyInfo.cs
    │   ├── Project XNA.csproj         # MSBuild project file
    │   ├── MasterControl.cs           # Main game class (orchestrator)
    │   ├── Program.cs                 # Entry point
    │   ├── GameState.cs               # Game state enum
    │   ├── GameConfig.cs              # Centralized game constants
    │   ├── World.cs                   # Tile grid and collision
    │   ├── WorldGenerator.cs          # Procedural terrain generation
    │   ├── WorldRenderer.cs           # World rendering pipeline
    │   ├── Player.cs                  # Player entity and physics
    │   ├── PlayerRenderer.cs          # Player sprite rendering
    │   ├── Camera2D.cs                # 2D camera with zoom
    │   ├── Inventory.cs               # Inventory data (50 slots)
    │   ├── InventoryUI.cs             # Inventory UI rendering
    │   ├── Item.cs                    # Item struct definition
    │   ├── ItemEntity.cs              # Dropped items in world
    │   ├── Recipe.cs                  # Crafting recipe definition
    │   ├── CraftingSystem.cs          # Crafting logic
    │   ├── MiningSystem.cs            # Block mining with durability
    │   ├── TreeSystem.cs              # Procedural tree generation
    │   ├── LightingEngine.cs          # Dynamic per-tile lighting
    │   ├── DayNightCycle.cs           # Time and light cycle
    │   ├── Atmosphere.cs              # Sky, clouds, background
    │   ├── ParticleSystem.cs          # Visual particle effects
    │   ├── BlockProperties.cs         # Block metadata (delegates to BlockRegistry)
    │   ├── BlockRegistry.cs           # Data-driven block/item definitions
    │   ├── NoiseGenerator.cs          # Perlin noise for terrain
    │   ├── PixelFont.cs               # Custom pixel font rendering
    │   ├── MenuScreens.cs             # Main menu, settings, and UI screens
    │   └── SaveManager.cs             # GZip binary save/load system
    └── Project XNAContent/            # Content pipeline project
        ├── Project XNAContent.contentproj
        └── Tiles/                     # 16×16 tile sprites (PNG)
            ├── dirt.png
            ├── stone.png
            ├── grass_top.png
            ├── copper_ore.png
            ├── iron_ore.png
            ├── wood.png
            ├── leaves.png
            └── torch.png
```

## Build Instructions

### Prerequisites

- Visual Studio 2010+ with XNA Game Studio 4.0 SDK installed
- .NET Framework 4.0
- MSBuild

### Build Commands

```bash
# Debug build
msbuild "Project XNA.sln" /p:Configuration=Debug /p:Platform=x86

# Release build
msbuild "Project XNA.sln" /p:Configuration=Release /p:Platform=x86
```

### Output Locations

- **Debug:** `Project XNA/Project XNA/bin/x86/Debug/Project XNA.exe`
- **Release:** `Project XNA/Project XNA/bin/x86/Release/Project XNA.exe`

### Sprite Generation

The `generate_sprites.ps1` PowerShell script procedurally generates all 16×16 tile PNGs using System.Drawing. Note: the output path is currently hardcoded to a Windows-specific path and may need updating.

## Architecture

### Game Loop

`MasterControl` (inherits `Microsoft.Xna.Framework.Game`) is the central orchestrator. It owns all subsystems and manages the XNA game loop (`Initialize` → `LoadContent` → `Update` → `Draw`).

### State Machine

The `GameState` enum controls game flow:
- `MainMenu` — Title screen and options
- `WorldCreation` — New world setup
- `Playing` — Active gameplay
- `Inventory` — Inventory/crafting screen open
- `Paused` — Game paused
- `Settings` — Settings screen (accessible from main menu and pause menu)

### System Breakdown

| System | Files | Responsibility |
|--------|-------|----------------|
| **Core** | `MasterControl.cs`, `Program.cs`, `GameState.cs`, `GameConfig.cs` | Game loop, state management, input, constants |
| **World** | `World.cs`, `WorldGenerator.cs`, `NoiseGenerator.cs` | Tile grid, procedural terrain, Perlin noise |
| **Block Data** | `BlockRegistry.cs`, `BlockProperties.cs` | Data-driven block definitions, `BlockID` constants, metadata lookups |
| **Rendering** | `WorldRenderer.cs`, `PlayerRenderer.cs`, `Atmosphere.cs`, `PixelFont.cs` | All visual output |
| **Player** | `Player.cs`, `Camera2D.cs` | Physics, movement, health, camera tracking |
| **Inventory & Items** | `Inventory.cs`, `InventoryUI.cs`, `Item.cs`, `ItemEntity.cs` | 50-slot inventory, item stacking (max 999) |
| **Crafting** | `CraftingSystem.cs`, `Recipe.cs` | Recipe-based crafting with workbench |
| **Mining** | `MiningSystem.cs` | Block destruction with durability |
| **Environment** | `DayNightCycle.cs`, `LightingEngine.cs`, `TreeSystem.cs`, `ParticleSystem.cs` | Lighting (15 levels), day/night, trees, particles |
| **UI** | `MenuScreens.cs`, `InventoryUI.cs` | Menus, settings, HUD, inventory screen |
| **Persistence** | `SaveManager.cs` | GZip-compressed binary save/load for world, player, inventory |

### Item IDs

| ID | Item | ID | Item |
|----|------|----|------|
| 0 | Empty | 7 | Leaves |
| 1 | Dirt | 8 | Acorn |
| 2 | Stone | 9 | Tall Grass |
| 3 | Copper Ore | 10 | Flower |
| 4 | Iron Ore | 11 | Platform |
| 5 | Torch | 12 | Workbench |
| 6 | Wood | 13 | Dirt Wall |

## Code Conventions

### Naming

- **Classes/Structs:** PascalCase — `MasterControl`, `WorldGenerator`, `Item`
- **Methods:** PascalCase — `GetTile()`, `AddItem()`, `CheckCollision()`
- **Properties:** PascalCase — `Position`, `Velocity`, `Health`
- **Local variables:** camelCase — `targetVelX`, `dt`, `tileX`
- **Private fields:** camelCase — `graphics`, `spriteBatch`, `camera`
- **Constants:** camelCase — `debugTimeMultiplier`

### Patterns

- Single namespace: `Project_XNA` (underscore replaces space)
- Factory methods for creation: `Item.Create()`
- Static `Empty` properties for null objects: `Item.Empty`
- Defensive bounds checking in world access methods
- Section headers in long files: `// --- HORIZONTAL MOVEMENT ---`
- XML doc comments (`/// <summary>`) on key public methods

### Commit Style

Uses **conventional commits**:
- `feat:` — New features
- `refactor:` — Code restructuring
- `fix:` — Bug fixes
- `chore:` — Maintenance tasks
- `WIP:` — Work in progress

## Development Notes

- **Primary branch:** `Alpha` (main development branch)
- **No test suite** — No unit tests or test framework configured
- **No CI/CD** — No GitHub Actions, Azure Pipelines, or other CI configured
- **No linting/formatting** — No `.editorconfig`, StyleCop, or analyzer configuration
- **Content pipeline:** Textures are compiled from PNG → XNB via XNA Content Pipeline (TextureImporter/TextureProcessor)
- **Recent refactor:** The codebase was split from a monolithic 2865-line `Game1.cs` into 25+ focused files — maintain this modular structure
- **Block IDs:** All block/item IDs are defined as named constants in `BlockID` static class — never use raw integer IDs
- **Save format:** GZip-compressed binary via `SaveManager` — saves to `%AppData%/ProjectXNA/`

## Key Guidance for AI Assistants

1. **Preserve modularity** — Keep systems in separate files. Don't merge classes back into `MasterControl.cs`.
2. **Follow existing naming** — PascalCase for public API, camelCase for locals/privates. Use the `Project_XNA` namespace.
3. **XNA patterns** — This is XNA 4.0, not MonoGame. Use `Microsoft.Xna.Framework` types (`Vector2`, `Rectangle`, `Color`, `SpriteBatch`, etc.).
4. **Tile-based world** — All world coordinates are tile-based (16px per tile). Respect the existing coordinate systems in `World.cs`.
5. **Item system** — Items are value-type structs. Use `Item.Create()` and `Item.Empty`. Max stack size is 999.
6. **No external dependencies** — The project only uses XNA Framework assemblies. Don't introduce NuGet packages or external libraries without discussion.
7. **Content pipeline** — New textures go in `Project XNAContent/Tiles/` as PNG files and must be registered in `Project XNAContent.contentproj`.
8. **Windows-only** — This targets Windows x86 with XNA 4.0. Don't add cross-platform abstractions unless migrating to MonoGame.
9. **Use BlockID constants** — Always use `BlockID.Dirt`, `BlockID.Stone`, etc. instead of raw integer IDs. New blocks must be registered in `BlockRegistry`.
10. **Always create a PR** — After EVERY change, commit, and push, ALWAYS create a pull request. Every set of changes must have an associated PR targeting the `Alpha` branch. No exceptions — do not leave changes on a branch without a PR.
