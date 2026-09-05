namespace Project_XNA
{
    public static partial class GameConfig
    {
        /// <summary>
        /// Tunables for the player-feel layer: body life, camera spring, mining/placing feedback,
        /// dust, grass rustle, torch glow and item-drop presentation. Timers are seconds, speeds that
        /// mention "frame" are the Player's px-per-frame units, everything else is pixels.
        /// </summary>
        public static class Feel
        {
            // --- LANDING (thresholds in px/frame; a plain jump lands at exactly 5.0) ---
            public const float LandingDustMinSpeed = 3.5f;   // below this a landing is silent
            public const float SquashHeavySpeed = 6f;        // 2 px squash instead of 1
            public const float SquashLightTime = 0.10f;
            public const float SquashHeavyTime = 0.13f;
            public const float DipMinSpeed = 4f;             // camera dip starts here
            public const float DipMaxPx = 6f;
            public const float TraumaLandHeavySpeed = 6f;
            public const float TraumaLandHeavy = 0.25f;
            public const float TraumaLandHardSpeed = 9f;
            public const float TraumaLandHard = 0.45f;
            public const int LandingDustMin = 4;
            public const int LandingDustMax = 12;

            // --- BODY LIFE ---
            public const float BreathRate = 2.0f;            // rad/s -> ~3.1 s period
            public const float BlinkMin = 2.5f;
            public const float BlinkRange = 3.5f;
            public const float BlinkDuration = 0.12f;
            public const float DoubleBlinkChance = 0.25f;
            public const float DoubleBlinkDelay = 0.25f;
            public const float IdleFaceMouseDelay = 0.4f;    // idle seconds before the player turns toward the cursor
            public const float EyeTrackDeadzonePx = 48f;     // cursor must be this far above/below to move the eye
            public const float HairWindMin = 0.35f;          // |wind| needed for the tuft
            public const float HairRunSpeed = 1.2f;          // |vx| (px/frame) at which the tuft trails behind

            // --- FOOTSTEPS ---
            public const float FootstepMinSpeed = 1.0f;      // px/frame
            public const float FootstepDustAlpha = 0.8f;

            // --- MINING / PLACING FEEDBACK ---
            public const int ChipsPerHit = 3;
            public const int DebrisPerBreak = 12;
            public const int FlecksPerBreak = 6;             // soft flecks for leaves / grass / flowers
            public const int PlaceRingCount = 6;
            public const float HitFlashTime = 0.06f;
            public const float PlacePopTime = 0.12f;
            public const float DebrisGravity = 40f;          // x ParticleGravity (10) = 400 px/s^2
            public const float FleckGravity = 3f;
            public const int ChipColorVary = 18;
            public const int DebrisColorVary = 25;
            public const float TraumaBlockBreak = 0.06f;     // subliminal
            public const float AimLinger = 0.12f;            // arm stays raised this long after the button is released

            // --- TREE FALL ---
            public const int ChipsPerWoodTile = 2;
            public const int MaxTreeChips = 24;
            public const float TraumaTreeBase = 0.2f;
            public const float TraumaTreePerWood = 0.03f;
            public const float TreeDipPx = 2f;
            public const int TreeStumpScanRows = 10;
            public const int TreeGrassSplashRadius = 3;
            public const int TreeStumpDust = 8;

            // --- ITEM PICKUP ---
            public const float PickupFlashTime = 0.08f;
            public const int PickupSparkles = 6;

            // --- GRASS RUSTLE ---
            public const int GrassSlots = 16;
            public const float GrassBendPx = 4f;
            public const float GrassSettleRate = 2.5f;       // 1/GrassSettleRate = wobble lifetime (0.4 s)
            public const float GrassWobbleRate = 14f;        // rad/s of the damped cosine
            public const float GrassBaseStrength = 0.6f;
            public const float GrassSpeedStrength = 0.2f;    // added per px/frame of |vx|, capped at +0.4

            // --- CAMERA CONTROLLER ---
            public const float CamFollowLerpX = 8f;
            public const float CamFollowLerpY = 6f;
            public const float CamGroundedSettleLerp = 2f;   // slow re-centre of the dead-zone gap while standing
            public const float CamDeadZoneY = 20f;
            public const float CamLookAheadVel = 28f;        // px of lead per px/frame of velocity
            public const float CamLookAheadMax = 48f;
            public const float CamLookAheadLerp = 3f;
            public const float CamMouseLookFactor = 0.12f;
            public const float CamMouseLookMaxX = 40f;
            public const float CamMouseLookMaxY = 24f;
            public const float CamTraumaDecay = 1.8f;        // per second
            public const float CamMaxShakePx = 16f;         // screen px at trauma 1; amplitude = trauma^2 * this (heavy landing ~1 px, tree ~2.3 px, hard landing ~3.2 px)
            public const float CamShakeFreqX = 47.3f;
            public const float CamShakeFreqY = 39.1f;
            public const float CamDipFreq = 12f;             // rad/s of the landing half-bounce
            public const float CamDipDecay = 6f;             // exponential damping of the dip

            // --- TORCH GLOW ---
            public const int TorchMaxVisible = 48;
            public const int TorchMargin = 6;                // tiles scanned beyond the visible rect
            public const int TorchFlickerRadius = 6;         // tiles; 13 x 13 stamp
            public const float TorchFlickerAmpSlow = 0.06f;
            public const float TorchFlickerAmpFast = 0.04f;  // slow + fast = 0.10 max, keep <= 0.10 to avoid strobing
            public const float TorchWarmthPerTile = 0.5f;
            public const float TorchHaloRadius = 40f;
            public const float TorchHaloBreath = 60f;        // radius change per unit flicker
            public const float TorchHaloAlpha = 0.10f;       // total alpha at the centre of the stacked halo
            public const float TorchHaloAlphaBreath = 0.3f;
            public const int TorchHaloRings = 4;             // concentric discs faking a soft falloff (the circle texture is hard-edged)
            public const float TorchHaloRingStep = 0.2f;     // radius shrink per ring
            public const float TorchInnerHaloRadius = 14f;
            public const float TorchInnerHaloAlpha = 0.08f;

            // --- ITEM DROPS ---
            public const float ItemBobPx = 1.5f;
            public const float ItemBobRate = 3f;             // rad/s -> ~2 s hover cycle
            public const float ItemShadowAlpha = 0.22f;
            public const int ItemShadowScanRows = 3;
            public const float ItemSpinRate = 0.15f;         // rad per px/frame of horizontal speed while airborne
            public const float ItemSpinBias = 0.05f;         // rad/frame in the travel direction
            public const float ItemSpinSettle = 0.2f;        // lerp toward the nearest upright each frame at rest
            public const float ItemMagnetEaseMin = 0.5f;     // x MagnetizeSpeed at the edge of the range
            public const float ItemMagnetEaseGain = 2.2f;    // added as the item closes in
        }
    }
}
