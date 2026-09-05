namespace Project_XNA
{
    public static partial class GameConfig
    {
        /// <summary>
        /// Tunables for the ambient creature layer (CreatureSystem and its partial files).
        /// Distances are world pixels, speeds are px/s, times are seconds, light levels are 0..15.
        /// </summary>
        public static class Fauna
        {
            // --- POOL / SCHEDULER ---
            public const int MaxCreatures = 48;             // preallocated pool size (hard cap on everything)
            public const float SpawnInterval = 0.5f;        // one bounded spawn attempt per interval
            public const float BandMarginPx = 320f;         // activity band extends this far beyond the view (x)
            public const float BandMarginYPx = 240f;        // ... and this far beyond the view (y)
            public const float DespawnBandMult = 1.5f;      // creatures beyond band * this are removed
            public const float OffscreenSpawnMarginPx = 32f; // large critters spawn at least this far outside the view
            public const float MaxFrameDt = 0.05f;          // simulation step clamp (prevents tunnelling after a hitch)

            // --- CAPS PER TYPE ---
            public const int MaxButterflies = 12;
            public const int MaxFireflies = 24;
            public const int MaxBirds = 10;
            public const int MaxRabbits = 5;
            public const int MaxBats = 6;
            public const int MaxReactive = 8;               // grasshoppers + worms

            // --- BUTTERFLIES ---
            public const int ButterflyMinSunlight = 12;
            public const float ButterflyFleeRadius = 40f;
            public const float ButterflyHoverSpeed = 40f;
            public const float ButterflyFleeSpeed = 80f;
            public const float ButterflyFleeTime = 1.5f;
            public const float ButterflyFadeIn = 0.8f;
            public const float ButterflyFadeOut = 1.0f;
            public const float ButterflyRetargetMin = 6f;
            public const float ButterflyRetargetMax = 15f;
            public const float ButterflyRestChance = 0.25f;
            public const float ButterflyRestPlayerDist = 96f;
            public const float ButterflyWindPush = 8f;
            public const float ButterflyFlapFlying = 0.12f;
            public const float ButterflyFlapResting = 1.2f;

            // --- FIREFLIES ---
            public const int FireflyMaxSunlight = 8;        // spawn only at or below this sunlight
            public const int FireflyDespawnSunlight = 10;   // fade out at or above this sunlight
            public const int FireflyMaxSpawnLight = 8;      // not under torch light (glow must read)
            public const float FireflyFleeRadius = 32f;
            public const float FireflyFleeSpeed = 40f;
            public const float FireflyFleeTime = 1.5f;
            public const float FireflySpeedMin = 12f;
            public const float FireflySpeedMax = 25f;
            public const float FireflyHeadingMin = 0.8f;
            public const float FireflyHeadingMax = 2.0f;
            public const float FireflyBlinkRamp = 0.15f;
            public const float FireflyOnMin = 0.5f;
            public const float FireflyOnMax = 1.2f;
            public const float FireflyOffMin = 1.0f;
            public const float FireflyOffMax = 2.5f;
            public const float FireflyLeashX = 40f;
            public const float FireflyLeashUp = 40f;
            public const float FireflyLeashDown = 8f;
            public const float FireflyLeashPull = 0.8f;
            public const float FireflyWindPush = 6f;
            public const float FireflyFadeIn = 1.5f;
            public const float FireflyFadeOut = 2.0f;

            // --- BIRDS ---
            public const int BirdMinSunlight = 9;
            public const int BirdDuskSunlight = 8;          // at or below: every bird leaves for the world edge
            public const float BirdFleeRadius = 96f;
            public const float BirdBreakRadius = 160f;
            public const float BirdPerchMin = 10f;
            public const float BirdPerchMax = 30f;
            public const float BirdTakeOffTime = 0.5f;
            public const float BirdFlySpeedMin = 90f;
            public const float BirdFlySpeedMax = 120f;
            public const float BirdLeaveSpeed = 100f;
            public const float BirdFollowMaxSpeed = 130f;
            public const float BirdLandSpeed = 80f;
            public const float BirdLandCheckInterval = 2f;
            public const float BirdLandChance = 0.3f;
            public const float BirdLandPlayerDist = 240f;
            public const float BirdWindPush = 10f;
            public const float BirdCascadeRadius = 64f;
            public const float BirdCascadeDelayMax = 0.35f;
            public const float BirdSeparationPx = 7f;
            public const float BirdSeparationSpeed = 30f;
            public const float BirdFlyingPairChance = 0.2f;
            public const float BirdGroundPerchChance = 0.2f;

            // --- REACTIVE MICRO-CRITTERS ---
            public const float GroundGravity = 600f;         // px/s^2 for everything using MoveGround
            public const float GroundMaxFall = 400f;
            public const float GrasshopperHopVX = 90f;
            public const float GrasshopperHopVY = -170f;
            public const float GrasshopperChaseRadius = 48f; // keeps hopping while the player is this close
            public const float GrasshopperFadeOut = 0.5f;
            public const float GrasshopperBreakChance = 0.5f;
            public const float GrassWalkHopperChance = 0.12f;
            public const float GrassWalkGnatChance = 0.08f;
            public const float WormChance = 0.2f;
            public const float WormMaxFall = 240f;
            public const float WormCrawlSpeed = 6f;
            public const float WormBurrowTime = 0.6f;
            public const float LeafButterflyChance = 0.2f;

            // --- RABBITS ---
            public const int RabbitMinSunlight = 8;
            public const int RabbitCrepuscularMax = 12;      // spawn weight x2 while 8 <= sunlight <= 12
            public const float RabbitAlertRadius = 160f;
            public const float RabbitFleeRadius = 80f;
            public const float RabbitBreakRadius = 96f;
            public const float RabbitCalmRadius = 200f;
            public const float RabbitHopVX = 70f;
            public const float RabbitHopVY = -150f;
            public const float RabbitStepVY = -190f;
            public const float RabbitFleeVX = 110f;
            public const float RabbitFleeVY = -160f;
            public const float RabbitFleeRehop = 0.05f;
            public const float RabbitLifeMin = 90f;
            public const float RabbitLifeMax = 150f;
            public const float RabbitPairChance = 0.3f;
            public const float RabbitWhiteChance = 0.1f;
            public const float RabbitAlertCooldown = 3f;

            // --- BATS ---
            public const float BatWakeRadius = 80f;
            public const float BatBreakRadius = 128f;
            public const int BatMaxRoostLight = 4;           // spawn ceilings must be this dark
            public const int BatRoostSeekLight = 6;          // re-roost accepts slightly brighter spots
            public const float BatSwoopTime = 1.5f;
            public const float BatSwoopSpeed = 150f;
            public const float BatSpeedMin = 110f;
            public const float BatSpeedMax = 150f;
            public const float BatRoostSpeed = 100f;
            public const float BatFlyMin = 4f;
            public const float BatFlyMax = 9f;
            public const float BatSpontaneousPerSec = 0.05f;
            public const float BatGiveUpTime = 30f;
            public const float BatLookaheadPx = 24f;
            public const int BatUndergroundScan = 20;         // tiles above the player's head checked for a roof

            // --- DISTANT SKY FLOCKS (screen space) ---
            public const int SkyMaxFlocks = 2;
            public const int SkyMinSunlight = 10;
            public const int SkyFlockMin = 5;
            public const int SkyFlockMax = 9;
            public const float SkySpeedMin = 25f;
            public const float SkySpeedMax = 40f;
            public const float SkyIntervalMin = 60f;
            public const float SkyIntervalMax = 180f;
            public const float SkyParallax = 0.15f;
            public const float SkyWindPush = 15f;
            public const float SkyBandTop = 0.12f;            // fraction of viewport height
            public const float SkyBandBottom = 0.35f;
            public const float SkyDuskStart = 17.5f;
            public const float SkyDuskEnd = 18.5f;
            public const float SkyDuskGap = 20f;
            public const float SkyEdgeMargin = 80f;
        }
    }
}
