# Project XNA

A **Terraria-inspired 2D sandbox game** built from scratch with C# and Microsoft XNA Framework 4.0. Explore procedurally generated worlds, mine resources, craft items, and build — all rendered with retro 16x16 pixel-art tiles.

## Features

- **Procedural World Generation** — Perlin noise-driven terrain with caves, ore veins, and varied surface features
- **Mining & Block Destruction** — Break blocks with durability-based mining; different block types have different hardness
- **Crafting System** — Recipe-based crafting with workbench requirements (torches, platforms, workbenches, dirt walls, and more)
- **Dynamic Lighting** — 15-level per-tile lighting engine with torch light sources and sunlight propagation
- **Day/Night Cycle** — Full 24-minute cycle affecting sky color, ambient light, and atmosphere
- **Inventory Management** — 50-slot inventory with 10-slot hotbar, item stacking (up to 999), drag-and-drop UI
- **Flora & Trees** — Procedural tree generation with sapling growth, acorn drops, grass, and flowers
- **Atmosphere** — Animated sky with procedural clouds and wind system
- **Particle Effects** — Visual particles for mining and environmental effects
- **Save/Load System** — GZip-compressed binary saves preserving world state, player, inventory, and all entities
- **Settings Menu** — In-game settings for camera zoom and particle effects
- **Player Physics** — Gravity, acceleration, jumping, and tile-based collision detection

## Tech Stack

| Component | Technology |
|-----------|------------|
| Language | C# (.NET Framework 4.0 Client Profile) |
| Engine | Microsoft XNA Framework 4.0 (Reach profile) |
| Platform | Windows x86 (32-bit) |
| IDE | Visual Studio 2010+ |
| Tile Size | 16x16 pixels |
| Resolution | 1280x720 (resizable) |

## Getting Started

### Prerequisites

- Windows OS
- Visual Studio 2010 or later
- [XNA Game Studio 4.0 SDK](https://www.microsoft.com/en-us/download/details.aspx?id=23714)
- .NET Framework 4.0

### Building

```bash
# Debug build
msbuild "Project XNA.sln" /p:Configuration=Debug /p:Platform=x86

# Release build
msbuild "Project XNA.sln" /p:Configuration=Release /p:Platform=x86
```

### Running

After building, the executable is located at:
```
Project XNA/Project XNA/bin/x86/Debug/Project XNA.exe
```

## Controls

| Action | Key |
|--------|-----|
| Move Left | `A` / `Left Arrow` |
| Move Right | `D` / `Right Arrow` |
| Jump | `W` / `Up Arrow` / `Space` |
| Mine Block | `Left Click` (hold) |
| Place Block | `Right Click` |
| Open Inventory | `I` |
| Hotbar Selection | `1` - `0` |
| Scroll Hotbar | `Mouse Wheel` |
| Zoom In/Out | `Ctrl` + `Mouse Wheel` |
| Smart Cursor | `Left Ctrl` |
| Pause | `Escape` |

## Block & Item Types

| ID | Name | Description |
|----|------|-------------|
| 1 | Dirt | Common surface block |
| 2 | Stone | Hard underground block |
| 3 | Copper Ore | Ore found in shallow caves |
| 4 | Iron Ore | Ore found in deeper caves |
| 5 | Torch | Placeable light source |
| 6 | Wood | Harvested from trees |
| 7 | Leaves | Tree canopy blocks |
| 8 | Acorn | Plantable sapling from trees |
| 9 | Tall Grass | Decorative surface flora |
| 10 | Flower | Decorative surface flora |
| 11 | Platform | Walk-through surface |
| 12 | Workbench | Crafting station for advanced recipes |
| 13 | Dirt Wall | Background wall block |

## Project Structure

```
Project-XNA/
├── Project XNA.sln              # Visual Studio solution
├── generate_sprites.ps1         # Procedural tile sprite generator
└── Project XNA/
    ├── Project XNA/             # Game source code (25+ C# files)
    │   ├── MasterControl.cs     # Main game orchestrator
    │   ├── World.cs             # Tile grid and collision
    │   ├── WorldGenerator.cs    # Procedural terrain
    │   ├── BlockRegistry.cs     # Data-driven block definitions
    │   ├── Player.cs            # Player physics and movement
    │   ├── Inventory.cs         # Inventory management
    │   ├── CraftingSystem.cs    # Recipe-based crafting
    │   ├── LightingEngine.cs    # Dynamic per-tile lighting
    │   ├── SaveManager.cs       # Save/load system
    │   └── ...                  # And more
    └── Project XNAContent/      # Content pipeline (tile PNGs)
        └── Tiles/               # 16x16 pixel-art sprites
```

## Sprite Generation

Tile sprites are procedurally generated via the `generate_sprites.ps1` PowerShell script using `System.Drawing`. Each 16x16 PNG is created with seeded randomization for reproducible textures including color variation, edge darkening, and type-specific patterns (wood grain, ore veins, leaf clusters, etc.).

## Architecture

The game follows a modular architecture with clear separation of concerns:

- **MasterControl** — Central XNA game class orchestrating all subsystems via a state machine
- **BlockRegistry** — Data-driven block/item metadata with named `BlockID` constants (no magic numbers)
- **GameConfig** — Centralized constants for physics, mining, lighting, and all tunable parameters
- **SaveManager** — Binary serialization with GZip compression for efficient save files

See [CLAUDE.md](CLAUDE.md) for detailed architecture documentation.

## Development

- **Primary branch:** `Alpha`
- **Commit style:** Conventional commits (`feat:`, `fix:`, `refactor:`, `chore:`)

## License

This project is for educational and personal use.
