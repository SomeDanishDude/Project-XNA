namespace Project_XNA
{
    public static partial class GameConfig
    {
        /// <summary>
        /// Tunables for the screen-space sky stage (SkyRenderer) and the wind field / cloud layers in Atmosphere.
        /// Pixel values are authored at 720p; SkyRenderer scales cloud heights by vpH / 720.
        /// </summary>
        public static class Sky
        {
            // --- LAYOUT / VERTICAL PARALLAX ---
            /// <summary>Horizon line the menus pass in (fraction of vpH).</summary>
            public const float MenuHorizonFrac = 0.78f;
            /// <summary>
            /// "Rest" horizon the vertical parallax is measured from: at this fraction of vpH every layer's base line
            /// coincides with the horizon (the typical in-game value when the player stands on the average surface).
            /// </summary>
            public const float RestHorizonFrac = 0.50f;
            /// <summary>Minimum gap (px) kept between a far layer's base line and the next nearer one so far layers never sink behind near ones.</summary>
            public const int LayerMinGap = 4;
            /// <summary>How much of the horizon's screen movement each layer follows (1 = glued to the horizon line).</summary>
            public const float CelestialYFactor = 0.30f;
            public const float BackMountainYFactor = 0.50f;
            public const float FrontMountainYFactor = 0.70f;
            public const float ForestYFactor = 1.00f;
            /// <summary>Flat "foot" of a mountain layer sits this far below its base line so it is always hidden by nearer layers.</summary>
            public const int BackMountainCoverDrop = 80;
            public const int FrontMountainCoverDrop = 64;

            // --- GRADIENT ---
            public const int GradientBandHeight = 8;
            public const float GradientCurve = 1.6f;
            /// <summary>Fraction of vpH below the celestial horizon line where the gradient reaches the pure horizon colour.</summary>
            public const float GradientHorizonExtend = 0.10f;

            // --- STARS ---
            public const int TwinkleStarCount = 180;
            public const int BandStarCount = 70;
            public const float StarParallax = 0.02f;
            public const float BandStarAlpha = 0.28f;
            public const float StarFieldHeightFrac = 0.72f;
            public const float ShootingStarMeanInterval = 22f;
            public const float ShootingStarLife = 0.7f;
            public const int ShootingStarTrail = 12;

            // --- SUN ---
            public const float SunArcTopFrac = 0.12f;
            public const int SunHaloOuterRadius = 110;
            public const int SunHaloMidRadius = 72;
            public const int SunHaloInnerRadius = 44;
            public const int SunBodyRadius = 24;
            public const int SunCoreRadius = 17;
            /// <summary>Fraction of the arc over which the sun/halos fade in at rise and out at set (avoids pops).</summary>
            public const float SunArcFade = 0.06f;
            /// <summary>Concentric discs per soft glow (equal alpha steps hide the binary edge of the circle texture).</summary>
            public const int GlowSteps = 6;
            /// <summary>Peak accumulated alpha of the sun halo (spread over GlowSteps discs).</summary>
            public const float SunHaloPeakAlpha = 0.34f;
            public const float SunInnerHaloPeakAlpha = 0.30f;
            public const float HorizonGlowMaxElevation = 0.25f;
            public const float HorizonGlowAlpha = 0.35f;

            // --- MOON ---
            public const float MoonArcTopFrac = 0.16f;
            public const int MoonPhaseDays = 8;
            /// <summary>Added to DayCount before the phase lookup so a fresh session (DayCount 0) starts at a full moon.</summary>
            public const int MoonPhaseOffsetDays = 4;
            public const float MoonHaloPeakAlpha = 0.24f;
            public const int MoonRadius = 22;
            public const int MoonHaloOuterRadius = 64;
            public const int MoonHaloInnerRadius = 38;
            public const float MoonShadowTravel = 92f;

            // --- MOUNTAINS ---
            public const float BackMountainParallax = 0.2f;
            public const float FrontMountainParallax = 0.4f;
            /// <summary>Equal to MountainSampleScale: narrower columns would re-draw the same height sample.</summary>
            public const int MountainColumnWidth = 8;
            public const float MountainSampleScale = 8f;
            public const float BackMountainHaze = 0.58f;
            public const float FrontMountainHaze = 0.38f;
            public const float MistHazeBonus = 0.35f;

            // --- CLOUDS ---
            public const int FarCloudCount = 6;
            public const int NearCloudCount = 15;
            public const int ReserveCloudCount = 16;
            public const float FarCloudParallax = 0.30f;
            public const float NearCloudParallax = 0.55f;
            /// <summary>Clouds never come closer than this (px, at 720p) to the celestial horizon line.</summary>
            public const float CloudHorizonClearance = 140f;
            public const float FarCloudAlpha = 0.55f;
            public const float CloudBaseDrift = 6f;
            public const float CloudWindDrift = 20f;
            public const float ReserveCloudCoverStart = 0.5f;
            public const float OvercastDeckStart = 0.6f;
            public const int DeckBlobCount = 40;
            public const float DeckDriftSpeed = 14f;
            public const float DeckParallax = 0.5f;

            // --- CLOUD SHADOWS ---
            public const int CloudShadowMinSunlight = 10;
            public const float CloudShadowMinOpacity = 0.3f;
            public const float CloudShadowStrength = 0.6f;
            public const float CloudShadowEdgePx = 20f;
            public const float CloudShadowSunShift = 0.15f;

            // --- GOD RAYS ---
            public const int GodRayCount = 9;
            public const float GodRaySpread = 0.16f;
            public const float GodRayLengthFrac = 1.4f;
            public const float GodRayAlpha = 0.045f;
            public const int GodRayBloomRadius = 150;

            // --- FOREST SILHOUETTE ---
            public const float ForestParallax = 0.6f;
            public const int ForestSlotSpacing = 28;
            /// <summary>Ground ripple slope is under 0.1 px/px, so 8-px columns are visually identical to 4-px ones at half the draws.</summary>
            public const int ForestColumnWidth = 8;
            public const float ForestHaze = 0.22f;
            public const float ForestSwayAmp = 1.5f;

            // --- WIND FIELD (Atmosphere) ---
            public const int MaxGusts = 4;
            public const float GustIntervalCalm = 12f;
            public const float GustIntervalWindy = 3f;
            public const float GustMinWind = 0.15f;
            public const float GustMinWidth = 250f;
            public const float GustWidthRange = 300f;
            public const float GustBaseSpeed = 140f;
            public const float GustWindSpeed = 120f;
            public const float GustBaseStrength = 0.5f;
            public const float GustWindStrength = 0.9f;
            /// <summary>Lower bound of a gust's lifetime; the real limit is the time it needs to cross the view plus GustTailFade.</summary>
            public const float GustMaxLife = 14f;
            /// <summary>Seconds over which a dying gust's bump fades to zero (no pop when it is culled).</summary>
            public const float GustTailFade = 2f;
            public const float WindRippleAmp = 0.18f;
            public const float WindRippleFreq = 0.012f;
            public const float WindRippleSpeed = 2.0f;
            public const float WindClamp = 2.5f;
        }
    }
}
