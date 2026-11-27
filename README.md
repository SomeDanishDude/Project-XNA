# Project XNA

[![Build](https://github.com/SomeDanishDude/Project-XNA/actions/workflows/build.yml/badge.svg?branch=Alpha)](https://github.com/SomeDanishDude/Project-XNA/actions/workflows/build.yml)

A **Terraria-inspired 2D sandbox game** built from scratch with C# and Microsoft XNA Framework 4.0. Explore procedurally generated worlds, mine resources, craft items, and build — all rendered with retro 16x16 pixel-art tiles.

## Features

- **Procedural World Generation** — Noise-driven terrain with biome bands (meadow, forest, highland), caves, chambers, overhangs, ore veins, bushes, pebbles and reeds
- **Mining & Block Destruction** — Break blocks with durability-based mining; different block types have different hardness
- **Crafting System** — Recipe-based crafting with workbench requirements (torches, platforms, workbenches, dirt walls, and more)
- **Dynamic Lighting** — 15-level per-tile lighting engine with torch light sources and sunlight propagation
- **Day/Night Cycle** — Full 24-minute cycle affecting sky color, ambient light, and atmosphere
- **Inventory Management** — 50-slot inventory with 10-slot hotbar, item stacking (up to 999), drag-and-drop UI
- **Flora & Trees** — Procedural tree generation with sapling growth, acorn drops, grass, and flowers
- **Living Sky** — Gradient sky, layered sun and moon (with phases), twinkling stars and shooting stars, multi-layer clouds with drifting shadows, god rays, a parallax treeline, and a wind field with travelling gusts
- **Weather** — Overcast, rain with splashes and sheltering canopies, storms with lightning, rainbows after showers, dawn mist in the valleys
- **Fauna** — Butterflies over flowers, fireflies at night, bird flocks that scatter when you approach or swing, rabbits that freeze and bolt, grasshoppers and worms flushed from the ground, bats in dark tunnels, distant migrating flocks
- **Living Ecology** — Grass heals dug pits, meadows bloom and wilt, felled canopies decay leaf by leaf, acorns fall and sprout, vines grow from ledges, glowing fungus colonises caves, ceilings drip
- **Game Feel** — A breathing, blinking, leaning character with landing squash, footstep dust, grass that parts around you, a mining swing toward the cursor, chips and bouncing debris, a smooth look-ahead camera with landing dips and shake, flickering torch light with warm halos
- **Particle Effects** — Pooled particles with gravity/wind scaling and tile collision for debris, dust, leaves, pollen, sparks and smoke
- **Save/Load System** — GZip-compressed binary saves preserving world state, player, inventory, and all entities. The game autosaves every 5 minutes and when the window is closed, keeps the previous save as a backup, and falls back to it if a save is damaged
- **Settings Menu** — In-game settings for camera zoom and particle effects
- **Player Physics** — Gravity, acceleration, jumping, and tile-based collision detection
- **Enemies & Combat** — Slimes spawn on the surface at night, hop toward you and hurt on contact; strike them with a left click, with knockback, invincibility frames, slow health regeneration and respawn at the world spawn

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

The quickest way needs only the [XNA Framework Redistributable 4.0](https://www.microsoft.com/en-us/download/details.aspx?id=20914), not XNA Game Studio. From the repository root:

```powershell
.\build.ps1                          # Debug
.\build.ps1 -Configuration Release
```

`build.ps1` compiles the sources listed in the project file with the C# compiler that ships with the .NET Framework. The game runs without the content folder (textures fall back to procedural drawing). Every pull request and every push to `Alpha` is compiled the same way by GitHub Actions.

With Visual Studio 2010 and XNA Game Studio 4.0 installed you can also build the solution with MSBuild:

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
| Attack Enemy | `Left Click` on a nearby enemy |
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
| 14 | Grass | Dirt with a living grass top (spreads over exposed dirt, drops Dirt) |
| 15 | Bush | Surface shrub with berries |
| 16 | Pebble | Small rocks, drop Stone |
| 17 | Reed | Cattails in hollows |
| 18 | Vine | Hangs from canopies and ledges, grows over time |
| 19 | Mushroom | Bioluminescent cave fungus (light source) |

## Project Structure

```
Project-XNA/
├── Project XNA.sln              # Visual Studio solution
├── build.ps1                    # Builds the game without XNA Game Studio
├── generate_sprites.ps1         # Procedural tile sprite generator
└── Project XNA/
    ├── Project XNA/             # Game source code (~50 C# files)
    │   ├── MasterControl.cs     # Main game orchestrator
    │   ├── World.cs             # Tile grid and collision
    │   ├── WorldGenerator.cs    # Procedural terrain
    │   ├── BlockRegistry.cs     # Data-driven block definitions
    │   ├── Player.cs            # Player physics and movement
    │   ├── Inventory.cs         # Inventory management
    │   ├── CraftingSystem.cs    # Recipe-based crafting
    │   ├── LightingEngine.cs    # Dynamic per-tile lighting
    │   ├── SaveManager.cs       # Save/load system
    │   ├── AutosaveSystem.cs    # Autosave on a worker thread
    │   ├── SkyRenderer.cs       # Sky, clouds, celestial bodies, treeline
    │   ├── WeatherSystem.cs     # Weather cycle, rain, lightning
    │   ├── CreatureSystem*.cs   # Ambient fauna
    │   ├── EcologySystem.cs     # Living-world random ticks
    │   ├── PlayerFeel.cs        # Game-feel events and effects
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
- **SaveManager** — Binary serialization with GZip compression; every save goes to a temp file first and is swapped in, with the previous save kept as a backup

See [CLAUDE.md](CLAUDE.md) for detailed architecture documentation.

## Development

- **Primary branch:** `Alpha`
- **Commit style:** Conventional commits (`feat:`, `fix:`, `refactor:`, `chore:`)

## License

This project is for educational and personal use.
