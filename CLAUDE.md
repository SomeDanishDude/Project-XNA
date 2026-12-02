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
├── build.ps1                          # Builds the game with csc.exe (no XNA Game Studio needed); also what CI runs
├── generate_sprites.ps1               # PowerShell script to generate tile sprites
├── .github/
│   ├── workflows/build.yml            # CI: compiles Debug + Release on every PR and push to Alpha
│   └── csc-problem-matcher.json       # Turns compiler errors into annotations on the PR diff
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
    │   ├── EnemySystem.cs             # Hostile mobs: slime AI, contact damage, melee hits, night spawns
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
    │   ├── SaveManager.cs             # GZip binary save/load: temp file + swap, backup, damage checks
    │   ├── AutosaveSystem.cs          # Periodic save on a worker thread, save notice under the clock
    │   ├── TileVariant.cs             # Position-hash tile variation (shade, leaf tints)
    │   ├── DrawUtil.cs                # Line / circle / ellipse SpriteBatch helpers
    │   ├── SkyRenderer.cs             # Gradient sky, sun/moon, stars, clouds, god rays, treeline
    │   ├── WeatherSystem.cs           # Clear/Overcast/Rain/Storm cycle, rain, lightning, rainbow
    │   ├── GroundMist.cs              # Dawn / after-rain valley fog
    │   ├── AmbientParticleSystem.cs   # Falling leaves, pollen motes, grass seeds
    │   ├── CreatureSystem*.cs         # Pooled fauna (partial class): insects, birds, ground, bats, sky flocks
    │   ├── CreatureRenderer.cs        # Rect compositions for every creature
    │   ├── EcologySystem.cs           # Random-tick ecology, canopy decay, acorns, vines, fungus, cave drips
    │   ├── FloraRenderer.cs           # Decor blocks, grass tops, trunk details, moss, backwall, fungus glow
    │   ├── PlayerFeel.cs              # Landing/footstep dust, blink, squash, grass rustle, mining events
    │   ├── CameraController.cs        # Smooth follow, look-ahead, dead-zone, landing dip, trauma shake
    │   ├── ItemEntityRenderer.cs      # Outlined, bobbing, spinning item drops
    │   ├── TorchGlow.cs               # Torch flicker / warm tint buffers and additive halos
    │   └── GameConfig.<Module>.cs     # Per-module tunables (GameConfig is a partial class)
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

Use the .NET 4.0 MSBuild (`C:/Windows/Microsoft.NET/Framework/v4.0.30319/MSBuild.exe`, the one Visual Studio 2010 uses). Newer MSBuilds (VS 2017+) stop with "Your installation of XNA Game Studio does not support this project" because the XNA 4.0 targets only accept the VS2010-era toolchain.

```bash
# Debug build
msbuild "Project XNA.sln" /p:Configuration=Debug /p:Platform=x86

# Release build
msbuild "Project XNA.sln" /p:Configuration=Release /p:Platform=x86
```

### Without XNA Game Studio (fallback)

If the XNA Game Studio MSBuild targets are not installed (MSB4226 on `Microsoft.Xna.GameStudio.targets`), the game still compiles with the plain C# 5 compiler against the XNA 4.0 assemblies in the GAC. Only the XNA Framework Redistributable 4.0 has to be installed. `build.ps1` in the repository root does this:

```powershell
.\build.ps1                          # Debug
.\build.ps1 -Configuration Release
powershell -ExecutionPolicy Bypass -File build.ps1   # if the execution policy blocks scripts
```

The script reads every `<Compile Include>` from `Project XNA.csproj` (so the project file stays the single list of sources), finds `Microsoft.Xna.Framework.dll`, `Microsoft.Xna.Framework.Game.dll` and `Microsoft.Xna.Framework.Graphics.dll` in the GAC (or under `-XnaPath <folder>`), writes a response file to `obj\x86\<Configuration>\csc.rsp` and runs `C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe` with the same defines and optimisation settings as the project file. It does not build the content project. The exe runs without the Content folder (textures fall back to procedural drawing).

### Continuous Integration

`.github/workflows/build.yml` runs on every pull request and on every push to `Alpha`. It installs the XNA Framework Redistributable 4.0 on a Windows runner (pinned by SHA-256 and checked for a valid Microsoft signature), then runs `build.ps1` for Debug and Release with Windows PowerShell 5.1 and uploads the Release exe as an artifact. Because it uses the real C# 5 compiler, it also enforces the language-level rule below. A red check means the branch does not compile: fix it before merging.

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
| **Combat** | `EnemySystem.cs`, `Player.cs` | Slimes that spawn off-screen on dark grass/dirt at night, hop AI, contact damage with invincibility frames and knockback, melee on left click, health regen, respawn |
| **Environment** | `DayNightCycle.cs`, `LightingEngine.cs`, `TreeSystem.cs`, `ParticleSystem.cs` | Lighting (15 levels), day/night, trees, particles |
| **UI** | `MenuScreens.cs`, `InventoryUI.cs` | Menus, settings, HUD, inventory screen |
| **Persistence** | `SaveManager.cs`, `AutosaveSystem.cs` | GZip-compressed binary save/load for world, player, inventory; autosave every 5 minutes, save on window close, backup of the previous save |
| **Sky & Weather** | `SkyRenderer.cs`, `WeatherSystem.cs`, `GroundMist.cs`, `Atmosphere.cs` | Gradient sky, celestial bodies, clouds + shadows, wind gust field, weather cycle, lightning, mist |
| **Fauna** | `CreatureSystem*.cs`, `CreatureRenderer.cs` | 48-slot creature pool around the camera: butterflies, fireflies, birds, rabbits, grasshoppers, worms, bats, sky flocks |
| **Ecology** | `EcologySystem.cs`, `FloraRenderer.cs`, `TileVariant.cs` | Random ticks near the player (grass spread, blooms, canopy decay, acorns, vines, fungus), decor rendering, backwall |
| **Player Feel** | `PlayerFeel.cs`, `CameraController.cs`, `ItemEntityRenderer.cs`, `TorchGlow.cs` | Body animation events, dust, grass rustle, mining feedback, camera smoothing/shake, item drop look, torch glow |
| **Ambient FX** | `AmbientParticleSystem.cs`, `ParticleSystem.cs`, `DrawUtil.cs` | Leaves/pollen/seeds, general particles with gravity/wind scale and tile collision |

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
| 14 | Grass (dirt with a living top; drops Dirt) | 17 | Reed |
| 15 | Bush | 18 | Vine |
| 16 | Pebble (drops Stone) | 19 | Mushroom (glows, light 7) |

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
- **CI** — GitHub Actions compiles Debug and Release on every PR and push to `Alpha` (see Continuous Integration above). It only compiles: the game is never run in CI, so behaviour still needs a manual playtest
- **No linting/formatting** — No `.editorconfig`, StyleCop, or analyzer configuration
- **Content pipeline:** Textures are compiled from PNG → XNB via XNA Content Pipeline (TextureImporter/TextureProcessor)
- **Structure:** the codebase was split from a monolithic `Game1.cs` into ~50 focused files (living-world overhaul, September 2026) — maintain this modular structure
- **Block IDs:** All block/item IDs are defined as named constants in `BlockID` static class — never use raw integer IDs
- **Save format:** GZip-compressed binary via `SaveManager` — saves to `Saves/world.sav` next to the exe (SaveVersion 2: run-length encoded tiles, day count, end marker; version 1 files still load; the living-world systems are transient and rebuild on load, legacy dirt surfaces are converted to Grass by `EcologySystem.GreenExposedSurface`). A new field means a new SaveVersion plus a `version >= N` branch in `SaveManager.ReadBody`, so older saves keep loading
- **Save safety:** a save is written to `world.sav.tmp`, flushed and swapped in, and the save it replaces stays as `world.sav.bak`. `SaveManager.Load` returns a `SaveLoadStatus`: a damaged save falls back to the backup (the damaged file moves to `world.damaged.sav`), while a save from a newer build or a locked file is reported and left alone. The game has one save slot, so the create-world screen asks for a second click before a new world may replace a saved one
- **Autosave:** `AutosaveSystem` saves every `GameConfig.Saving.AutosaveIntervalSeconds` of play. `SaveManager.Serialize` runs on the game thread and only reads state; `SaveManager.WriteToDisk` runs on a worker thread and only touches the returned buffer. Keep that split: never read game state from the worker. Save and Quit and closing the window (`MasterControl.OnExiting`) save through `AutosaveSystem.SaveNow`, which waits for a running autosave first
- **Language level:** the code must compile with the C# 5 compiler (VS2010/XNA era): no string interpolation, null-conditional operators, expression-bodied members, `nameof`, tuples, `out var` or pattern matching
- **Living-world wiring:** `MasterControl.WireWorldSystems()` creates the per-world systems and plugs them into `WorldRenderer`'s public fields; `WorldRenderer.DrawWorld` is a fixed layer order (sky, weather sky, treeline, backwall, flora, tiles/darkness, shadow, creatures, player, items, ambient, mist, particles, ecology effects, rain, cursor, additive glow)
- **Tunables:** each module keeps its constants in `GameConfig.<Module>.cs` (`GameConfig` is `partial`); default camera zoom is 2x
- **Debug keys (DEBUG builds):** F1 fast time, F2 skip 1 h, F3 overlay, F4 spawn tree, F6 player colours, F7 hitbox, F8 particles, F9 wind override, F10 cycle weather, F11 force mist
- **Block metadata:** `BlockData.IsDecor` marks non-solid decoration that placing a block overwrites; `BlockData.LightEmission` feeds the lighting engine (torch 15, mushroom 7). `World.GetSurfaceHeight(x)` is the ground line per column and `World.LightSources` the emitter registry; both are kept current by `World.SetTile` and rebuilt by `World.RebuildCaches()` after generation/load
- **Performance rule:** nothing may iterate the whole world per frame; systems work inside the visible tile rect (`Camera2D.GetVisibleTileBounds`) or a radius around the player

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
