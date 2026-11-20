namespace Project_XNA
{
    public static partial class GameConfig
    {
        public static class Display
        {
            public const int DefaultWindowWidth = 1280;
            public const int DefaultWindowHeight = 720;
            public const int TileSize = 16;
        }

        public static class PlayerConfig
        {
            public const float MaxMoveSpeed = 2f;
            public const float JumpForce = -5f;
            public const float Gravity = 0.25f;
            public const float AccelRate = 8f;
            public const float DecelRate = 12f;
            public const int DefaultHealth = 200;
            public const int BoundsWidth = 12;
            public const int BoundsHeight = 24;
            public const int SpawnYOffset = 4;
            public const float VelocityDeadzone = 0.05f;
            public const float DirectionThreshold = 0.1f;
            public const float InvincibilityDuration = 0.8f;
            public const float KnockbackX = 3.5f;
            public const float KnockbackY = -3.5f;
            public const float HealthRegenInterval = 5f;
            public const int HealthRegenAmount = 1;
            public const int MeleeDamage = 30;
            public const float MeleeRange = 36f;
            public const float MeleeCooldown = 0.35f;
        }

        public static class Enemies
        {
            public const int MaxConcurrent = 6;
            public const float SpawnInterval = 4f;
            public const float SpawnEdgeMargin = 240f;
            public const float Gravity = 0.3f;
            public const float MaxFallSpeed = 6f;
            public const int SlimeWidth = 18;
            public const int SlimeHeight = 14;
            public const int SlimeMaxHealth = 50;
            public const int SlimeContactDamage = 12;
            public const float SlimeAggroRange = 200f;
            public const float SlimeHopSpeedX = 1.4f;
            public const float SlimeHopSpeedY = -3.2f;
            public const float SlimeHopCooldownMin = 0.6f;
            public const float SlimeHopCooldownMax = 1.4f;
            public const float HurtFlashDuration = 0.12f;
            public const float DeathFadeDuration = 0.4f;
        }

        public static class Mining
        {
            public const float PickaxeCooldown = 0.25f;
            public const int PickaxeDamage = 25;
            public const float BlockHealDelay = 2.0f;
            public const int DefaultBlockHealth = 50;
        }

        public static class Items
        {
            public const int DefaultMaxStack = 999;
            public const float ItemGravity = 0.125f;
            public const float ItemMaxFallSpeed = 4f;
            public const float ItemFriction = 0.95f;
            public const float MagnetizeRange = 48f;
            public const float CollectRange = 12f;
            public const float MagnetizeSpeed = 2.5f;
            public const float DespawnTime = 300f;
            public const float PickupDelay = 0.5f;
        }

        public static class WorldGen
        {
            public const int DirtLayerDepth = 15;
            public const int IronMinDepth = 40;
            public const float CopperThreshold = 0.65f;
            public const float IronThreshold = 0.70f;
            public const float SurfaceHeightBase = 0.28f;
            public const int MacroAmplitude = 40;
            public const int MicroAmplitude = 5;
            public const float TreeDensityThreshold = 0.55f;
            public const int TreeMinSpacing = 4;
        }

        public static class DayNight
        {
            public const float FullCycleSeconds = 1440f;
            public const float DayStart = 7.5f;
            public const float DayEnd = 17.5f;
            public const float NightStart = 19.5f;
            public const float DawnStart = 4.5f;
            public const int DaySunlight = 15;
            public const int NightSunlight = 4;
        }

        public static class Interaction
        {
            public const float InteractionRange = 5.5f;
            public const int SmartCursorSearchRadius = 6;
        }

        public static class Trees
        {
            public const float SaplingGrowthTime = 60f;
            public const int AcornDropChance = 10;
            public const int MinTrunkHeight = 4;
            public const int TrunkHeightVariation = 4;
        }

        public static class Lighting
        {
            public const int MaxLightLevel = 15;
            public const int LightUpdateRadius = 16;
            public const int OpaqueReduction = 2;
            public const int TransparentReduction = 1;
        }

        public static class Particles
        {
            public const int MaxParticles = 2048;
            public const float ParticleGravity = 10f;
            public const float WindMultiplier = 5f;
        }

        public static class Camera
        {
            public const float DefaultZoom = 2f;
            public const float MinZoom = 0.5f;
            public const float MaxZoom = 4f;
            public const float ZoomStep = 0.25f;
        }

        public static class Atmosphere
        {
            public const int MaxClouds = 15;
            public const float DefaultWindSpeed = 0.5f;
            public const float WindLerpRate = 0.3f;
            public const float MinWindChangeTime = 8f;
            public const float WindChangeTimeRange = 12f;
        }

        public static class Inventory
        {
            public const int TotalSlots = 50;
            public const int HotbarSize = 10;
        }
    }
}
