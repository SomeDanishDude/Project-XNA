using Microsoft.Xna.Framework;

namespace Project_XNA
{
    /// <summary>
    /// Tunables for the living-world module: random-tick ecology, cave ambience, biome bands,
    /// cave carving and generated ground clutter. Chances are "1 in N per tick" unless noted.
    /// A tile inside the tick window is visited roughly every 7 seconds, so a chance of 30 means
    /// "about three and a half minutes on average".
    /// </summary>
    public static partial class GameConfig
    {
        public static class Ecology
        {
            // --- TICK ENGINE ---
            public const int TicksPerFrame = 24;             // random tiles visited per frame (hard cap on CPU)
            public const int TickRadiusX = 64;               // half-width of the tick window around the player (tiles)
            public const int TickRadiusY = 40;               // half-height of the tick window (tiles)
            public const int MaxLightUpdatesPerFrame = 2;    // budget for LightingEngine.UpdateLighting calls

            // --- GRASS ---
            public const int GrassMinLight = 8;              // dirt only greens at this light or more (night sun is 4)
            public const int GrassMaxDepthBelowSurface = 6;  // torch-lit tunnel floors deeper than this stay bare
            public const int GrassSpreadChance = 4;          // dirt next to grass
            public const int GrassLoneSpreadChance = 16;     // isolated dirt clod
            public const int GrassDieChance = 2;             // grass covered by an opaque block

            // --- MEADOW ---
            public const int TallGrassMinLight = 10;
            public const int TallGrassSproutChance = 30;     // next to an existing patch
            public const int TallGrassLoneSproutChance = 240;
            public const int TallGrassMaxPerRow7 = 4;        // max tall grass + flowers in a 7-wide window
            public const int FlowerMinLight = 12;
            public const int FlowerBloomChance = 300;
            public const int FlowerWiltChance = 500;
            public const float MeadowGrowthMult = 0.5f;      // multiplies the chance divisor (lower = more often)
            public const float HighlandGrowthMult = 3f;

            // --- TREES ---
            public const int AcornFallChance = 400;
            public const int MaxFallingAcorns = 6;
            public const int AcornSproutChance = 3;          // landed acorn becomes a sapling 1 in N
            public const int AcornItemChance = 4;            // otherwise becomes a pickup 1 in N
            public const float AcornGravity = 200f;          // px/s^2
            public const float AcornMaxFallSpeed = 160f;     // px/s
            public const float AcornMaxAirTime = 6f;         // seconds before a stray acorn is discarded
            public const int LeafDecayChance = 2;            // orphan leaf (no trunk within 3 tiles)
            public const float LeafDecayMinDelay = 0.3f;     // chopped canopy: seconds before the first leaf drops
            public const float LeafDecayDelayRange = 4.7f;   // ... and the spread of the rest
            public const int MaxDecayingLeaves = 400;
            public const int LeafFallChance = 40;            // living canopy sheds a leaf particle
            public const int LeafFallGustChance = 15;
            public const float GustWindThreshold = 0.7f;

            // --- VINES ---
            public const int VineSpawnChance = 500;
            public const int VineGrowChance = 20;
            public const int VineMaxLength = 6;
            public const int VineMinLight = 3;
            public const int VineMaxLight = 13;

            // --- MUSHROOMS ---
            public const int MushroomSpawnChance = 320;
            public const int MushroomMaxLight = 6;
            public const int MushroomSpacing = 4;            // no other mushroom within +/- this many columns ...
            public const int MushroomSpacingY = 2;           // ... and +/- this many rows
        }

        public static class CaveAmbient
        {
            public const int SamplesPerFrame = 40;           // random visible tiles inspected per frame
            public const int DustChance = 8;
            public const int DustMinLight = 2;
            public const int DustMaxLight = 7;
            public const int DustMinDepth = 3;               // tiles below the surface line
            public const float DustMinLife = 3f;
            public const float DustMaxLife = 6f;
            public const float DustAlpha = 0.6f;             // spawn alpha (fades linearly over its life)
            public const float DustSize = 1.5f;              // px (ParticleSystem rounds up to 2)
            public const int DripChance = 3;
            public const int MaxDrips = 24;
            public const int DripWetSpotMod = 7;             // Hash % this == 0 marks a permanently wet ceiling tile
            public const int DripMinDepth = 4;
            public const int DripMaxFall = 14;               // tiles a drip may fall before it is not spawned
            public const float DripStartSpeed = 40f;         // px/s
            public const float DripGravity = 300f;
            public const float DripMaxSpeed = 220f;
        }

        public static class Biomes
        {
            public const float BandScale = 0.0008f;          // noise frequency: bands roughly 600-1500 tiles wide
            public const float BandEdge = 0.15f;             // |noise| below this is pure forest
            public const float BandWidth = 0.3f;             // width of the meadow/forest and forest/highland blends
            public const int HighlandDirtReduction = 9;      // dirt layer thins by this many tiles in full highland
            public const float HighlandOutcropThreshold = 0.35f; // per-column noise above this bares stone at the surface

            public static readonly Color MeadowGrass = new Color(80, 190, 70);
            public static readonly Color ForestGrass = new Color(50, 140, 50);
            public static readonly Color HighlandGrass = new Color(130, 150, 60);
        }

        public static class Caves
        {
            public const int MinDepth = 6;                   // no carving closer than this to the surface (except overhang notches)
            public const int MaxDepth = 600;                 // carving band below the surface (perf bound)
            public const float WormScale = 0.05f;
            public const float WormWidth = 0.05f;            // |noise| below this is tunnel
            public const float WormWidenDepth = 400f;        // tunnels widen linearly over this many tiles ...
            public const float WormWidenMax = 0.05f;         // ... by at most this much
            public const float ChamberScale = 0.03f;
            public const float ChamberThreshold = 0.72f;
            public const int OverhangMaxDepth = 5;           // notches are carved at depth 1..this under sloped ground
            public const int OverhangSlope = 4;              // |surface(x+3) - surface(x-3)| needed for a notch
            public const float OverhangScale = 0.09f;
            public const float OverhangThreshold = 0.5f;
            public const int SpawnPadHalfWidth = 2;
            public const int SpawnPadDepth = 10;
        }

        public static class Decor
        {
            public const float PebbleLo = 0.75f;
            public const float PebbleHi = 0.80f;
            public const float PebbleHighlandWiden = 0.20f;  // highland pebble band starts this much lower
            public const float BushLo = 0.80f;
            public const float BushHi = 0.85f;
            public const float ReedNoiseMin = 0.1f;
            public const int ReedHollowDepth = 2;            // column must sit this far below both sides ...
            public const int ReedHollowReach = 6;            // ... sampled this many tiles away
        }
    }
}
