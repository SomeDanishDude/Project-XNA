using Microsoft.Xna.Framework;

namespace Project_XNA
{
    public static partial class GameConfig
    {
        /// <summary>Tunables for WeatherSystem: state machine, rain, lightning, rainbow.</summary>
        public static class Weather
        {
            // --- STATE MACHINE (seconds) ---
            public const float ClearMinDuration = 240f;
            public const float ClearMaxDuration = 600f;
            public const float OvercastMinDuration = 60f;
            public const float OvercastMaxDuration = 180f;
            public const float OvercastToRainChance = 0.65f;
            public const float RainMinDuration = 90f;
            public const float RainMaxDuration = 240f;
            public const float RainToStormChance = 0.25f;
            public const float StormMinDuration = 50f;
            public const float StormMaxDuration = 110f;
            /// <summary>Overcast entered from rain lasts this long, then always clears.</summary>
            public const float TaperMinDuration = 40f;
            public const float TaperMaxDuration = 80f;
            /// <summary>Clear-state timer used on world start / load (shorter so the player sees weather soon).</summary>
            public const float StartMinDuration = 60f;
            public const float StartMaxDuration = 200f;

            // --- TARGETS (set on state entry, approached linearly per second) ---
            public const float IntensityRampPerSecond = 0.08f;
            public const float CloudCoverRampPerSecond = 0.05f;
            public const float ClearIntensity = 0f;
            public const float OvercastIntensity = 0.35f;
            public const float RainIntensity = 0.7f;
            public const float StormIntensity = 1f;
            public const float ClearCloudCover = 0.3f;
            public const float OvercastCloudCover = 0.85f;
            public const float RainCloudCover = 0.95f;
            public const float StormCloudCover = 1f;
            /// <summary>SkyDim = 1 - SkyDimPerIntensity * Intensity.</summary>
            public const float SkyDimPerIntensity = 0.45f;
            public const int ClearSunlightPenalty = 0;
            public const int OvercastSunlightPenalty = 1;
            public const int RainSunlightPenalty = 2;
            public const int StormSunlightPenalty = 3;
            /// <summary>RecentRainTimer starts here when rain ends (the ground mist reads it).</summary>
            public const float RecentRainSeconds = 90f;
            /// <summary>Rainbow window: armed on Clear entry after a shower, counts down from here.</summary>
            public const float RainbowSeconds = 60f;

            // --- WIND COUPLING ---
            public const float RainWindMin = 0.5f;
            public const float RainWindRange = 0.3f;
            public const float StormWindMin = 0.9f;
            public const float StormWindRange = 0.1f;
            /// <summary>Atmosphere.GustFrequencyMult during storms (lower = more gust fronts).</summary>
            public const float StormGustFrequencyMult = 0.3f;

            // --- RAIN ---
            public const int MaxDrops = 600;
            public const int MaxSplashes = 128;
            /// <summary>No drops until Intensity reaches this (overcast stays dry).</summary>
            public const float SpawnIntensityThreshold = 0.4f;
            public const float SpawnPerSecondPerIntensity = 260f;
            public const float StormExtraSpawnPerSecond = 200f;
            /// <summary>Spawn rate is scaled by (view width + margin) / this so density per world px is zoom-independent.</summary>
            public const float SpawnReferenceWidth = 1440f;
            public const float SpawnWidthScaleMin = 0.7f;
            public const float SpawnWidthScaleMax = 2f;
            public const int MaxSpawnsPerFrame = 80;
            /// <summary>Extra horizontal spawn band (world px) beyond the view so wind-blown rain still covers the edges.</summary>
            public const float SpawnMarginX = 160f;
            public const float SpawnAboveView = 24f;
            public const float DropFallSpeedMin = 420f;
            public const float DropFallSpeedRange = 80f;
            /// <summary>A drop never advances more than this many px between tile checks (sub-stepped on frame hitches so it cannot tunnel through 1-tile roofs).</summary>
            public const float DropMaxStepPx = 12f;
            /// <summary>UpdateRain clamps dt to this so a long stall does not cost thousands of sub-steps.</summary>
            public const float RainMaxFrameDt = 0.1f;
            /// <summary>Horizontal drop speed = wind * this (px/s).</summary>
            public const float DropWindFactor = 90f;
            public const float DropWindFollowRate = 2f;
            public const float DropLengthBase = 9f;
            public const float DropLengthPerIntensity = 6f;
            public const float StormDropLength = 15f;
            /// <summary>Chance a drop is stopped when it enters a Leaves tile (canopies shelter).</summary>
            public const float LeafShelterChance = 0.6f;
            public const float CullMarginX = 200f;
            public const float CullMarginY = 40f;
            public static readonly Color RainColor = new Color(170, 195, 235);
            public const float RainAlpha = 0.55f;
            public static readonly Color StormRainColor = new Color(200, 215, 240);
            public const float StormRainAlpha = 0.7f;
            /// <summary>Streaks never darken below this fraction of full light (so night storm rain still reads).</summary>
            public const float RainMinLightFactor = 0.5f;

            // --- SPLASHES ---
            public const int SplashesPerHit = 3;
            public const float SplashLife = 0.22f;
            public const float SplashGravity = 300f;
            public const float SplashVelX = 90f;
            public const float SplashVelYMin = 40f;
            public const float SplashVelYRange = 30f;
            public static readonly Color SplashColor = new Color(200, 220, 245);

            // --- LIGHTNING ---
            public const float LightningMinInterval = 5f;
            public const float LightningMaxInterval = 16f;
            /// <summary>Storm entry waits at least this long before the first strike (lets the sky darken first).</summary>
            public const float FirstLightningDelayMin = 3f;
            public const float FirstLightningDelayMax = 8f;
            public const float FlashAlpha = 0.8f;
            public const float SecondFlickerAlpha = 0.5f;
            public const float SecondFlickerDelay = 0.12f;
            public const float FlashDecayPerSecond = 3.5f;
            public static readonly Color FlashColor = new Color(225, 235, 255);
            public const float BoltLife = 0.22f;
            /// <summary>Second flicker re-lights the bolt for this long.</summary>
            public const float BoltFlickerLife = 0.14f;
            public const int BoltMinSegments = 10;
            public const int BoltMaxSegments = 14;
            /// <summary>Bolt spans this fraction of the viewport height.</summary>
            public const float BoltHeightFraction = 0.55f;
            public const float BoltJitterX = 76f;
            public const float BoltStartXMin = 0.2f;
            public const float BoltStartXRange = 0.6f;
            public const float BranchChance = 0.4f;
            public const int BranchSegments = 3;
            public const float BranchStepY = 25f;
            public const float BranchStepXMin = 20f;
            public const float BranchStepXRange = 20f;
            public const float BoltGlowWidth = 7f;
            public const float BoltCoreWidth = 2f;
            public const float BranchGlowWidth = 3f;
            public const float BranchCoreWidth = 1f;
            public static readonly Color BoltGlowColor = new Color(190, 205, 255);
            public const float BoltGlowAlpha = 0.35f;
            /// <summary>Soft disc of cloud-lit glow at the strike origin.</summary>
            public const float BoltOriginGlowRadius = 120f;
            public const float BoltOriginGlowAlpha = 0.25f;

            // --- RAINBOW ---
            public static readonly bool RainbowEnabled = true;
            /// <summary>Full strength while the rainbow timer is above this many seconds, fading out below it.</summary>
            public const float RainbowFadeSeconds = 20f;
            public const float RainbowMinSunElevation = 0.05f;
            public const float RainbowMaxSunElevation = 0.6f;
            public const float RainbowMaxIntensity = 0.25f;
            /// <summary>Rainbow fades in as CloudCover drops from this value ...</summary>
            public const float RainbowCloudCoverStart = 0.6f;
            /// <summary>... over this range of cover.</summary>
            public const float RainbowCloudCoverRange = 0.3f;
            public const float RainbowRadiusFraction = 0.62f;
            public const float RainbowCenterYFraction = 0.98f;
            public const float RainbowBandWidth = 5f;
            public const float RainbowAlpha = 0.22f;
            /// <summary>Angular step (radians) of the arc polyline; ~38 segments per band at 0.08 (~36 px chords at 720p, still smooth with a 5.5 px line).</summary>
            public const float RainbowAngleStep = 0.08f;
            public const float RainbowAngleMargin = 0.05f;
        }

        /// <summary>Tunables for GroundMist: dawn valley fog and after-rain ground fog.</summary>
        public static class Mist
        {
            // --- INTENSITY CURVE (in-game hours) ---
            public const float DawnStartHour = 4.5f;
            public const float DawnPeakHour = 6.0f;
            public const float DawnEndHour = 8.5f;
            /// <summary>Peak mist from a recent shower (fraction of full dawn mist).</summary>
            public const float AfterRainFactor = 0.7f;
            /// <summary>Mist thins by this fraction at weather Intensity 1 (it is still raining).</summary>
            public const float RainThinning = 0.5f;
            /// <summary>No mist at or below this sunlight level (no night fog).</summary>
            public const int NoMistSunlight = 4;
            /// <summary>Exponential approach rate of Intensity toward its target (per second).</summary>
            public const float IntensityFollowRate = 1.5f;

            // --- SHAPE ---
            /// <summary>Half width (columns) of the rolling ridge-line window.</summary>
            public const int RidgeRadius = 20;
            /// <summary>Extra fog thickness (tiles) per tile of depth below the local ridge.</summary>
            public const float ThicknessPerDepth = 0.5f;
            public const float MinThicknessTiles = 1f;
            public const float MaxThicknessTiles = 6f;
            public const float AlphaFalloffPower = 1.4f;
            public const float MaxAlpha = 0.30f;

            // --- LOOK ---
            public static readonly Color Tint = new Color(235, 240, 250);
            /// <summary>Lerp from the horizon colour toward Tint (0 = pure horizon colour).</summary>
            public const float TintLerp = 0.55f;
            public const int RectWidth = 24;
            public const int RectOffsetX = -4;
            public const int RectOffsetY = 2;
            public const float WobbleAmplitude = 3f;
            public const float WobbleSpeed = 0.35f;
            public const float WobbleColumnPhase = 0.27f;
            public const float WobbleLayerPhase = 0.9f;
            public const float WindLean = 4f;
            public const int WispEveryColumns = 6;
            public const int WispWidth = 56;
            public const int WispHeight = 3;
            public const int WispSpacingY = 9;
            public const float WispAlpha = 0.12f;
            public const float WispWrap = 96f;
            public const float WispWindSpeed = 8f;
            /// <summary>Hard cap on fog rectangles per frame (safety at minimum zoom).</summary>
            public const int MaxRectsPerFrame = 1200;
        }
    }
}
