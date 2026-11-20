namespace Project_XNA
{
    public static partial class GameConfig
    {
        /// <summary>
        /// Tuning for AmbientParticleSystem: falling leaves, sunlit pollen and wind-blown grass seeds.
        /// Speeds are px/s, times are seconds, chances are 0..1 per sampled tile.
        /// </summary>
        public static class Ambient
        {
            // --- POOL & SAMPLING ---
            public const int PoolSize = 192;
            public const int MaxLeaves = 40;
            public const int MaxPollen = 60;
            public const int MaxSeeds = 16;
            /// <summary>Random tile probes per frame inside the (expanded) view rect. Spawn cost is independent of world size.</summary>
            public const int SamplesPerFrame = 8;
            /// <summary>The view rect is grown by this many tiles for sampling so leaves can drift in from just off-screen.</summary>
            public const int SampleMarginTiles = 4;
            /// <summary>Particles further than this outside the view rect are recycled so a fast camera never drags a dead pool along.</summary>
            public const int CullMarginTiles = 12;
            /// <summary>Longest simulation step accepted (protects against a hitch flinging everything through walls).</summary>
            public const float MaxStep = 0.1f;

            // --- LEAVES ---
            /// <summary>Base chance a sampled canopy-bottom tile sheds a leaf; scaled by (1 + |wind|).</summary>
            public const float LeafSpawnChance = 0.22f;
            /// <summary>|wind| above this counts as a gust and multiplies the shed rate.</summary>
            public const float LeafGustWind = 1.0f;
            public const float LeafGustMult = 2.5f;
            public const float LeafFallSpeedMin = 14f;
            public const float LeafFallSpeedRange = 10f;
            public const float LeafMaxFallSpeed = 26f;
            public const float LeafFallAccel = 12f;
            /// <summary>Horizontal speed a leaf settles toward per unit of wind.</summary>
            public const float LeafWindFollow = 18f;
            public const float LeafFlutterAmp = 22f;
            public const float LeafFlutterFreq = 4.5f;
            public const float LeafTumbleFreqMin = 5f;
            public const float LeafTumbleFreqRange = 2f;
            public const float LeafLifeMin = 5f;
            public const float LeafLifeRange = 3f;
            /// <summary>Once a leaf lands it rests for at most this long, fading out.</summary>
            public const float LeafLandedFade = 1.5f;
            /// <summary>Airborne leaves fade over their last second so they never pop out mid-air.</summary>
            public const float LeafFadeOut = 1.0f;
            /// <summary>Per-channel random offset applied to the canopy tint so one tree drops slightly varied leaves.</summary>
            public const int LeafColorVary = 10;
            /// <summary>Fraction of leaves that are dried out (blended toward brown) regardless of canopy colour.</summary>
            public const float LeafDryChance = 0.15f;

            // --- POLLEN ---
            public const int PollenMinSunlight = 12;
            public const float PollenMaxWeather = 0.3f;
            /// <summary>Only air tiles at least this bright host pollen (open sunlit air, not shade).</summary>
            public const int PollenMinTileLight = 13;
            public const int PollenMaxHeightTiles = 6;      // motes hang in the sunlit air just above the ground
            public const float PollenPerSecond = 3f;
            /// <summary>Random placement attempts per pollen spawn before giving up this frame.</summary>
            public const int PollenPlacementTries = 4;
            public const float PollenWindFollow = 10f;
            public const float PollenBrownianAccel = 30f;
            public const float PollenMaxSpeed = 14f;
            public const float PollenLifeMin = 3f;
            public const float PollenLifeRange = 3f;
            public const float PollenHaloAlpha = 0.15f;

            // --- SEEDS (dandelion fluff from tall grass) ---
            /// <summary>|wind| needed to pull seeds off tall grass. Only reached during gust fronts.</summary>
            public const float SeedWindThreshold = 1.2f;
            /// <summary>Chance per sampled tall-grass tile while the wind is strong enough.</summary>
            public const float SeedSpawnChance = 0.4f;
            public const float SeedWindFollow = 30f;
            /// <summary>Initial upward kick (negative = up) as the seed leaves the grass.</summary>
            public const float SeedLaunchSpeed = -12f;
            public const float SeedBobAmp = 8f;
            public const float SeedBobFreq = 3f;
            /// <summary>Slow terminal descent the vertical speed relaxes toward.</summary>
            public const float SeedSettleSpeed = 6f;
            public const float SeedLifeMin = 4f;
            public const float SeedLifeRange = 2f;
            public const float SeedLandedFade = 1.2f;
        }
    }
}
