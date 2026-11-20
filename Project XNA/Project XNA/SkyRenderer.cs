using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// Screen-space backdrop drawn behind the world: sky gradient, stars, moon, sun, mountains, clouds, god rays
    /// (DrawBackdrop) and the nearest forest-silhouette layer (DrawForeground). Also converts the near cloud
    /// layer into per-column ground shade (FillCloudShade).
    ///
    /// LAYOUT: every distance layer is anchored to horizonScreenY, the screen Y of the world's average surface
    /// line. Layers rise above it and are filled down to the bottom of the screen, so they are always visible
    /// above the terrain. Each layer follows the horizon's vertical movement by its own factor (celestial 0.3,
    /// back mountains 0.5, front 0.7, forest 1.0), which gives a small vertical parallax for free.
    ///
    /// All art is procedural: 1x1 pixel rects and the 64x64 circle texture. No per-frame allocations.
    /// </summary>
    public class SkyRenderer
    {
        // =========================================================
        //  PUBLIC PER-FRAME STATE (refreshed by DrawBackdrop)
        // =========================================================

        /// <summary>Screen position of the sun centre (valid when SunVisible).</summary>
        public Vector2 SunScreenPos;
        /// <summary>0..1, sine of the sun's arc angle; 0 while the sun is down.</summary>
        public float SunElevation;
        public bool SunVisible;
        /// <summary>Screen position of the moon centre (valid when MoonVisible).</summary>
        public Vector2 MoonScreenPos;
        public bool MoonVisible;

        // =========================================================
        //  PRIVATE STATE
        // =========================================================

        private struct Star
        {
            public float Fx, Fy, Phase, Speed;
            public byte Size;
            public Color Tint;
            public bool Bright, Band;
        }

        private int seed;
        private Random rng;
        private Star[] stars;

        // shooting star
        private bool shootActive;
        private Vector2 shootPos, shootVel;
        private float shootLife;
        private float lastGlobalTime = -1f;

        // per-frame layout (set by ComputeLayout / ComputeCelestial / frame setup)
        private float celestialHorizonY, backBaseY, frontBaseY, forestBaseY, gradientBottom;
        private Color zenith, horizon;
        private float skyDim = 1f, skyBrightness = 1f, sunFade;
        private float lastCloudCover;

        // --- PALETTE ---
        private static readonly Color SunHaloColor = new Color(255, 220, 140);
        private static readonly Color SunHaloInnerColor = new Color(255, 235, 170);
        private static readonly Color SunLowColor = new Color(255, 150, 60);
        private static readonly Color SunHighColor = new Color(255, 244, 190);
        private static readonly Color SunCoreColor = new Color(255, 255, 235);
        private static readonly Color HorizonGlowColor = new Color(255, 150, 70);
        private static readonly Color MoonHaloColor = new Color(190, 200, 255);
        private static readonly Color MoonBodyColor = new Color(228, 228, 242);
        private static readonly Color MoonCraterColor = new Color(200, 200, 220);
        private static readonly Color BackMountainBase = new Color(40, 50, 70);
        private static readonly Color FrontMountainBase = new Color(60, 80, 60);
        private static readonly Color ForestBase = new Color(34, 66, 58);
        private static readonly Color OvercastGrey = new Color(95, 100, 118);
        private static readonly Color CloudUnderside = new Color(120, 130, 160);
        private static readonly Color DeckColor = new Color(128, 134, 150);
        private static readonly Color RayLowColor = new Color(255, 170, 90);
        private static readonly Color RayHighColor = new Color(255, 238, 180);
        private static readonly Color BloomColor = new Color(255, 240, 200);
        private static readonly Color ShootingStarColor = new Color(255, 255, 230);
        private static readonly Color StarWarmTint = new Color(255, 236, 200);
        private static readonly Color StarCoolTint = new Color(196, 210, 255);

        // =========================================================
        //  CONSTRUCTION
        // =========================================================

        public SkyRenderer(int seed)
        {
            this.seed = seed;
            rng = new Random(seed);
            BuildStars();
        }

        /// <summary>
        /// Re-seeds the forest silhouette and shooting-star randomness for a new/loaded world (one-off allocation,
        /// call from StartNewWorld/LoadWorld). The star field is deliberately the same sky for every world.
        /// </summary>
        public void Reseed(int seed)
        {
            this.seed = seed;
            rng = new Random(seed);
            shootActive = false;
        }

        /// <summary>Precomputes the star field once (fractional screen coordinates, so it survives resizes).</summary>
        private void BuildStars()
        {
            Random r = new Random(31);
            int nT = GameConfig.Sky.TwinkleStarCount;
            int nB = GameConfig.Sky.BandStarCount;
            stars = new Star[nT + nB];

            for (int i = 0; i < nT; i++)
            {
                Star s = new Star();
                s.Fx = (float)r.NextDouble();
                s.Fy = (float)r.NextDouble() * GameConfig.Sky.StarFieldHeightFrac;
                s.Size = (byte)(r.NextDouble() < 0.85 ? 1 : 2);
                s.Speed = 0.8f + 2.7f * (float)r.NextDouble();
                s.Phase = (float)(r.NextDouble() * MathHelper.TwoPi);
                double tintRoll = r.NextDouble();
                s.Tint = tintRoll < 0.70 ? Color.White : (tintRoll < 0.88 ? StarWarmTint : StarCoolTint);
                s.Bright = (i % 14) == 13;
                s.Band = false;
                stars[i] = s;
            }
            // Milky Way: a faint diagonal band of tiny non-twinkling stars
            for (int i = 0; i < nB; i++)
            {
                Star s = new Star();
                s.Fx = (float)r.NextDouble();
                s.Fy = 0.15f + 0.35f * s.Fx + ((float)r.NextDouble() - 0.5f) * 0.12f;
                s.Size = 1;
                s.Tint = Color.White;
                s.Band = true;
                stars[nT + i] = s;
            }
        }

        // =========================================================
        //  BACKDROP (everything behind the world)
        // =========================================================

        /// <summary>
        /// Clears the device and draws everything BEHIND the world in screen space: gradient bands, stars + shooting
        /// star, moon (phase from dn.DayCount) + halo, sun halos + horizon glow, back and front mountains with aerial
        /// perspective, clouds (multi-blob, weather-tinted) + overcast deck, god rays. Does its own Begin/End.
        /// </summary>
        public void DrawBackdrop(SpriteBatch sb, GraphicsDevice gd, Texture2D pixel, Texture2D circle,
            int vpW, int vpH, float camX, float horizonScreenY, DayNightCycle dn, Atmosphere atmo,
            float weatherIntensity, float cloudCover, float skyDim, float mistIntensity, float globalTime, int sunlightLevel)
        {
            // --- FRAME SETUP ---
            float dt = lastGlobalTime < 0f ? 0f : MathHelper.Clamp(globalTime - lastGlobalTime, 0f, 0.1f);
            lastGlobalTime = globalTime;

            this.skyDim = MathHelper.Clamp(skyDim, 0f, 1f);
            skyBrightness = ComputeSkyBrightness(dn, sunlightLevel);
            zenith = dn.GetZenithColor();
            horizon = dn.GetHorizonColor();
            lastCloudCover = cloudCover;

            ComputeLayout(vpH, horizonScreenY);
            ComputeCelestial(vpW, vpH, dn.TimeOfDay);

            gd.Clear(Dim(zenith, this.skyDim));
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);

            DrawGradient(sb, pixel, vpW, vpH);
            DrawStars(sb, pixel, vpW, vpH, camX, dn, cloudCover, globalTime, dt);
            DrawMoon(sb, circle, pixel, dn, cloudCover);
            DrawSun(sb, circle, vpW, vpH, weatherIntensity, globalTime);
            DrawMountains(sb, pixel, vpW, vpH, camX, atmo, mistIntensity, weatherIntensity, sunlightLevel, dn.TimeOfDay, globalTime);
            DrawClouds(sb, circle, vpW, vpH, camX, atmo, cloudCover);
            DrawOvercastDeck(sb, pixel, circle, vpW, vpH, camX, atmo, cloudCover);
            DrawGodRays(sb, pixel, circle, vpH, weatherIntensity, globalTime);

            sb.End();
        }

        // --- LAYOUT ---

        /// <summary>Derives each layer's base line from the horizon line via its vertical-parallax factor.</summary>
        private void ComputeLayout(int vpH, float horizonScreenY)
        {
            float rest = vpH * GameConfig.Sky.RestHorizonFrac;
            float delta = horizonScreenY - rest;
            celestialHorizonY = rest + delta * GameConfig.Sky.CelestialYFactor;
            backBaseY = rest + delta * GameConfig.Sky.BackMountainYFactor;
            frontBaseY = rest + delta * GameConfig.Sky.FrontMountainYFactor;
            forestBaseY = rest + delta * GameConfig.Sky.ForestYFactor;
            // when the horizon rises above the rest line the far layers would sink below the near ones: never allow it
            float gap = GameConfig.Sky.LayerMinGap;
            if (frontBaseY > forestBaseY - gap) frontBaseY = forestBaseY - gap;
            if (backBaseY > frontBaseY - gap) backBaseY = frontBaseY - gap;
            if (celestialHorizonY > backBaseY) celestialHorizonY = backBaseY;
            gradientBottom = celestialHorizonY + vpH * GameConfig.Sky.GradientHorizonExtend;
            if (gradientBottom < 1f) gradientBottom = 1f;
        }

        /// <summary>Sun and moon arcs (same timing as before: sun 4:30-19:30, moon 19:30-4:30), anchored to the celestial horizon.</summary>
        private void ComputeCelestial(int vpW, int vpH, float timeOfDay)
        {
            float dawn = GameConfig.DayNight.DawnStart;
            float night = GameConfig.DayNight.NightStart;

            // sun
            SunVisible = timeOfDay >= dawn && timeOfDay < night;
            if (SunVisible)
            {
                float sunT = (timeOfDay - dawn) / (night - dawn);
                float angle = MathHelper.Pi * sunT;
                SunElevation = (float)Math.Sin(angle);
                if (SunElevation < 0f) SunElevation = 0f;
                float amp = celestialHorizonY - vpH * GameConfig.Sky.SunArcTopFrac;
                SunScreenPos = new Vector2(vpW * 0.1f + vpW * 0.8f * sunT, celestialHorizonY + 8f - SunElevation * amp);
                float edge = Math.Min(sunT, 1f - sunT);
                sunFade = MathHelper.Clamp(edge / GameConfig.Sky.SunArcFade, 0f, 1f);
            }
            else
            {
                SunElevation = 0f;
                sunFade = 0f;
                SunScreenPos = new Vector2(vpW * 0.5f, celestialHorizonY + vpH);
            }

            // moon (arc wraps midnight)
            float moonTime = timeOfDay < 12f ? timeOfDay + 24f : timeOfDay;
            float moonEnd = dawn + 24f;
            MoonVisible = moonTime >= night && moonTime < moonEnd;
            if (MoonVisible)
            {
                float moonT = (moonTime - night) / (moonEnd - night);
                float angle = MathHelper.Pi * moonT;
                float amp = celestialHorizonY - vpH * GameConfig.Sky.MoonArcTopFrac;
                MoonScreenPos = new Vector2(vpW * 0.1f + vpW * 0.8f * moonT, celestialHorizonY + 8f - (float)Math.Sin(angle) * amp);
            }
            else
            {
                MoonScreenPos = new Vector2(vpW * 0.5f, celestialHorizonY + vpH);
            }
        }

        /// <summary>Sky-only brightness: the smooth day curve, capped by the effective (weather-penalised) sunlight level.</summary>
        private static float ComputeSkyBrightness(DayNightCycle dn, int sunlightLevel)
        {
            float f = dn.GetSunlightLevelFloat();
            float cap = sunlightLevel + 1f;
            if (f > cap) f = cap;
            return MathHelper.Clamp(f / GameConfig.Lighting.MaxLightLevel, 0f, 1f);
        }

        // --- GRADIENT ---

        private void DrawGradient(SpriteBatch sb, Texture2D pixel, int vpW, int vpH)
        {
            int bandH = GameConfig.Sky.GradientBandHeight;
            for (int y = 0; y < vpH; y += bandH)
                sb.Draw(pixel, new Rectangle(0, y, vpW, bandH), SampleSky(y + bandH * 0.5f));
        }

        /// <summary>Opaque sky colour at a screen Y: zenith at the top, horizon colour at the celestial horizon line.</summary>
        private Color SampleSky(float y)
        {
            float t = MathHelper.Clamp(y / gradientBottom, 0f, 1f);
            t = (float)Math.Pow(t, GameConfig.Sky.GradientCurve);
            return Dim(Color.Lerp(zenith, horizon, t), skyDim);
        }

        // --- STARS ---

        private void DrawStars(SpriteBatch sb, Texture2D pixel, int vpW, int vpH, float camX,
            DayNightCycle dn, float cloudCover, float globalTime, float dt)
        {
            float night = 1f - MathHelper.Clamp((dn.GetSunlightLevelFloat() - GameConfig.DayNight.NightSunlight) / 8f, 0f, 1f);
            float starAlpha = night * (1f - 0.9f * cloudCover) * skyDim;
            if (starAlpha <= 0.01f) { shootActive = false; return; }

            float parX = camX * GameConfig.Sky.StarParallax;
            for (int i = 0; i < stars.Length; i++)
            {
                float sxf = (stars[i].Fx * vpW - parX) % vpW;
                if (sxf < 0f) sxf += vpW;
                int sx = (int)sxf;
                int sy = (int)(stars[i].Fy * vpH);

                float a;
                if (stars[i].Band)
                    a = starAlpha * GameConfig.Sky.BandStarAlpha;
                else
                    a = starAlpha * (0.55f + 0.45f * (float)Math.Sin(globalTime * stars[i].Speed + stars[i].Phase));

                sb.Draw(pixel, new Rectangle(sx, sy, stars[i].Size, stars[i].Size), stars[i].Tint * a);
                if (stars[i].Bright)
                {
                    Color sparkle = stars[i].Tint * (a * 0.45f);
                    sb.Draw(pixel, new Rectangle(sx - 1, sy, 3, 1), sparkle);
                    sb.Draw(pixel, new Rectangle(sx, sy - 1, 1, 3), sparkle);
                }
            }

            // --- SHOOTING STAR ---
            if (!shootActive && starAlpha > 0.6f && dt > 0f && rng.NextDouble() < dt / GameConfig.Sky.ShootingStarMeanInterval)
            {
                shootActive = true;
                shootPos = new Vector2((float)rng.NextDouble() * vpW, (float)rng.NextDouble() * vpH * 0.35f);
                float dirX = rng.NextDouble() < 0.5 ? -1f : 1f;
                shootVel = new Vector2(dirX * (500f + 200f * (float)rng.NextDouble()), 250f + 100f * (float)rng.NextDouble());
                shootLife = GameConfig.Sky.ShootingStarLife;
            }
            if (shootActive)
            {
                shootPos += shootVel * dt;
                shootLife -= dt;
                if (shootLife <= 0f)
                {
                    shootActive = false;
                }
                else
                {
                    int trail = GameConfig.Sky.ShootingStarTrail;
                    float lifeFrac = shootLife / GameConfig.Sky.ShootingStarLife;
                    for (int k = 0; k < trail; k++)
                    {
                        Vector2 p = shootPos - shootVel * (k * 0.012f);
                        int size = k == 0 ? 3 : 2;
                        float a = (1f - k / (float)trail) * lifeFrac * starAlpha;
                        sb.Draw(pixel, new Rectangle((int)p.X, (int)p.Y, size, size), ShootingStarColor * a);
                    }
                }
            }
        }

        // --- MOON ---

        private void DrawMoon(SpriteBatch sb, Texture2D circle, Texture2D pixel, DayNightCycle dn, float cloudCover)
        {
            if (!MoonVisible) return;

            int days = GameConfig.Sky.MoonPhaseDays;
            // offset so a fresh session (DayCount 0, not persisted) starts at a full moon instead of an invisible new one
            int dayIdx = (dn.DayCount + GameConfig.Sky.MoonPhaseOffsetDays) % days;
            if (dayIdx < 0) dayIdx += days;
            float phase = dayIdx / (float)days;                     // 0 new, 0.5 full
            float fullness = 1f - Math.Abs(phase - 0.5f) * 2f;
            float cloudFade = 1f - 0.7f * cloudCover;
            float haloMul = (0.2f + 0.8f * fullness) * cloudFade * skyDim;
            float mx = MoonScreenPos.X, my = MoonScreenPos.Y;

            int r = GameConfig.Sky.MoonRadius;
            DrawUtil.DrawCircle(sb, circle, mx, my, r, MoonBodyColor * cloudFade);
            Color crater = MoonCraterColor * cloudFade;
            int ix = (int)mx, iy = (int)my;
            sb.Draw(pixel, new Rectangle(ix - 6, iy - 4, 5, 4), crater);
            sb.Draw(pixel, new Rectangle(ix + 4, iy + 2, 3, 3), crater);
            sb.Draw(pixel, new Rectangle(ix - 2, iy + 7, 4, 2), crater);

            // Phase shadow: an opaque sky-coloured disc slides across the body (0 = covered, +/-46 = clear).
            // Being sky-coloured it also hides stars behind the dark limb.
            float off = phase <= 0.5f ? -phase * GameConfig.Sky.MoonShadowTravel : (1f - phase) * GameConfig.Sky.MoonShadowTravel;
            if (Math.Abs(off) < r * 2 + 1)
                DrawUtil.DrawCircle(sb, circle, mx + off, my, r + 1, SampleSky(my));

            // halos last: translucent, so they read as one continuous glow over body, shadow limb and sky alike
            DrawSoftGlow(sb, circle, mx, my, GameConfig.Sky.MoonHaloOuterRadius, GameConfig.Sky.MoonHaloInnerRadius,
                MoonHaloColor, GameConfig.Sky.MoonHaloPeakAlpha * haloMul, GameConfig.Sky.GlowSteps);
        }

        // --- SUN ---

        private void DrawSun(SpriteBatch sb, Texture2D circle, int vpW, int vpH, float weatherIntensity, float globalTime)
        {
            if (!SunVisible || sunFade <= 0f) return;
            float sx = SunScreenPos.X, sy = SunScreenPos.Y;

            // horizon glow: a wide flat ellipse behind the ridge line while the sun is low
            if (SunElevation < GameConfig.Sky.HorizonGlowMaxElevation)
            {
                float g = GameConfig.Sky.HorizonGlowAlpha * (1f - SunElevation / GameConfig.Sky.HorizonGlowMaxElevation)
                    * skyDim * sunFade * (1f - 0.5f * weatherIntensity);
                // four nested ellipses with equal alpha steps: a soft glow instead of one hard-edged disc
                float gy = celestialHorizonY + vpH * 0.02f;
                Color gc = HorizonGlowColor * (g * 0.25f);
                for (int k = 4; k >= 1; k--)
                    DrawUtil.DrawEllipse(sb, circle, sx, gy, vpW * 0.45f * (0.4f + 0.15f * k), vpH * 0.175f * (0.4f + 0.15f * k), gc);
            }

            // soft halos: outer breathing glow plus a tighter warm one round the body
            float haloMul = (1f - weatherIntensity) * sunFade;
            float rOuter = GameConfig.Sky.SunHaloOuterRadius + (float)Math.Sin(globalTime * 0.8) * 4f;
            DrawSoftGlow(sb, circle, sx, sy, rOuter, GameConfig.Sky.SunHaloInnerRadius, SunHaloColor,
                GameConfig.Sky.SunHaloPeakAlpha * haloMul, GameConfig.Sky.GlowSteps);
            DrawSoftGlow(sb, circle, sx, sy, GameConfig.Sky.SunHaloInnerRadius, GameConfig.Sky.SunBodyRadius, SunHaloInnerColor,
                GameConfig.Sky.SunInnerHaloPeakAlpha * haloMul, 4);

            // body: orange when low, pale gold at noon; a rainy-day sun is a pale disc behind cloud
            float bodyA = (1f - 0.6f * weatherIntensity) * sunFade;
            Color body = Color.Lerp(SunLowColor, SunHighColor, MathHelper.Clamp(SunElevation / 0.25f, 0f, 1f));
            DrawUtil.DrawCircle(sb, circle, sx, sy, GameConfig.Sky.SunBodyRadius, body * bodyA);
            DrawUtil.DrawCircle(sb, circle, sx, sy, GameConfig.Sky.SunCoreRadius, SunCoreColor * bodyA);
        }

        // --- MOUNTAINS ---

        private void DrawMountains(SpriteBatch sb, Texture2D pixel, int vpW, int vpH, float camX, Atmosphere atmo,
            float mistIntensity, float weatherIntensity, int sunlightLevel, float timeOfDay, float globalTime)
        {
            float mistHaze = GameConfig.Sky.MistHazeBonus * mistIntensity;

            // back ridge: heavily hazed; wobbles by a pixel in midday heat
            if (atmo.MountainHeights1 != null && atmo.MountainHeights1.Length > 0)
            {
                Color c = Dim(BackMountainBase, skyBrightness);
                c = Color.Lerp(c, horizon, MathHelper.Clamp(GameConfig.Sky.BackMountainHaze + mistHaze, 0f, 1f));
                c = Dim(c, skyDim);
                bool shimmer = sunlightLevel >= GameConfig.DayNight.DaySunlight && weatherIntensity < 0.2f
                    && timeOfDay > 11f && timeOfDay < 15f;
                DrawMountainLayer(sb, pixel, atmo.MountainHeights1, vpW, vpH, camX * GameConfig.Sky.BackMountainParallax,
                    backBaseY, GameConfig.Sky.BackMountainCoverDrop, c, shimmer ? globalTime : -1f);
            }

            // front ridge: less haze
            if (atmo.MountainHeights2 != null && atmo.MountainHeights2.Length > 0)
            {
                Color c = Dim(FrontMountainBase, skyBrightness);
                c = Color.Lerp(c, horizon, MathHelper.Clamp(GameConfig.Sky.FrontMountainHaze + mistHaze, 0f, 1f));
                c = Dim(c, skyDim);
                DrawMountainLayer(sb, pixel, atmo.MountainHeights2, vpW, vpH, camX * GameConfig.Sky.FrontMountainParallax,
                    frontBaseY, GameConfig.Sky.FrontMountainCoverDrop, c, -1f);
            }
        }

        /// <summary>
        /// One ridge: 4-px columns whose tops follow the height profile above baseY and which are filled to the
        /// bottom of the screen. Heights below -coverDrop are clamped, which keeps the flat foot hidden behind nearer layers.
        /// </summary>
        private static void DrawMountainLayer(SpriteBatch sb, Texture2D pixel, float[] heights, int vpW, int vpH,
            float offset, float baseY, int coverDrop, Color color, float shimmerTime)
        {
            int len = heights.Length;
            int colW = GameConfig.Sky.MountainColumnWidth;
            for (int mx = 0; mx < vpW; mx += colW)
            {
                int idx = (int)Math.Floor((mx + offset) / GameConfig.Sky.MountainSampleScale) % len;
                if (idx < 0) idx += len;
                float mh = heights[idx];
                if (mh < -coverDrop) mh = -coverDrop;
                int top = (int)(baseY - mh);
                if (shimmerTime >= 0f) top += (int)(Math.Sin(shimmerTime * 4.0 + mx * 0.08) * 1.2);
                if (top >= vpH) continue;
                if (top < 0) top = 0;
                sb.Draw(pixel, new Rectangle(mx, top, colW, vpH - top), color);
            }
        }

        // --- CLOUDS ---

        /// <summary>Wraps a parallaxed cloud X into [-width, vpW + width) so every cloud is always somewhere on screen.</summary>
        private static float WrapScreenX(float x, float width, int vpW)
        {
            float span = vpW + width * 2f;
            x = ((x % span) + span) % span;
            return x - width;
        }

        private void DrawClouds(SpriteBatch sb, Texture2D circle, int vpW, int vpH, float camX, Atmosphere atmo, float cloudCover)
        {
            Atmosphere.Cloud[] clouds = atmo.Clouds;
            if (clouds == null) return;

            float yScale = vpH / 720f;

            // colour: white at noon, warm undersides at dawn/dusk, grey when overcast, dark at night
            float low = 1f - SunElevation;
            Color cloudColor = Color.Lerp(Color.White, horizon, low * low * 0.6f);
            cloudColor = Dim(cloudColor, skyBrightness);
            cloudColor = Color.Lerp(cloudColor, OvercastGrey, cloudCover * cloudCover);
            cloudColor = Dim(cloudColor, skyDim);
            Color underColor = Color.Lerp(cloudColor, Dim(CloudUnderside, skyBrightness * skyDim), 0.5f);
            float highlightA = skyBrightness * skyDim * (1f - cloudCover);

            float lightX = SunVisible ? SunScreenPos.X : MoonScreenPos.X;
            bool lightRight = lightX > vpW * 0.5f;
            float reserveAlpha = MathHelper.Clamp((cloudCover - GameConfig.Sky.ReserveCloudCoverStart) * 2f, 0f, 1f);
            // cloud heights are authored against the menu horizon; squeeze them toward the top as the horizon rises
            float horizonScale = celestialHorizonY / (vpH * GameConfig.Sky.MenuHorizonFrac);
            if (horizonScale > 1f) horizonScale = 1f;
            float maxCy = celestialHorizonY - GameConfig.Sky.CloudHorizonClearance * yScale;

            for (int i = 0; i < clouds.Length; i++)
            {
                int layer = clouds[i].Layer;
                float alphaMul = layer == 0 ? GameConfig.Sky.FarCloudAlpha : (layer == 2 ? reserveAlpha : 1f);
                if (alphaMul <= 0.01f) continue;
                float par = layer == 0 ? GameConfig.Sky.FarCloudParallax : GameConfig.Sky.NearCloudParallax;

                float w = clouds[i].Width, h = clouds[i].Height;
                float cx = WrapScreenX(clouds[i].X - camX * par, w, vpW);
                if (cx + w + h < 0f || cx - h > vpW) continue;      // blob extent fully off-screen
                float cy = clouds[i].Y * yScale * horizonScale;
                if (cy > maxCy) cy = maxCy;
                float op = clouds[i].Opacity * alphaMul;

                // flat shaded underside
                DrawUtil.DrawEllipse(sb, circle, cx + w * 0.5f, cy + h * 0.72f, w * 0.42f, h * 0.22f, underColor * (op * 0.6f));

                // puffs: overlapping soft discs pile up into a bright centre with soft edges
                Atmosphere.Blob[] blobs = clouds[i].Blobs;
                Color puff = cloudColor * (op * 0.55f);
                for (int b = 0; b < blobs.Length; b++)
                {
                    float r = blobs[b].R;
                    sb.Draw(circle, new Rectangle((int)(cx + blobs[b].Dx - r), (int)(cy + blobs[b].Dy - r), (int)(r * 2f), (int)(r * 2f)), puff);
                }

                // sunlit highlights on the two highest puffs, offset toward the light
                if (highlightA > 0.02f)
                {
                    Color hl = Color.White * (op * 0.4f * highlightA);
                    int nh = blobs.Length < 2 ? blobs.Length : 2;
                    for (int k = 0; k < nh; k++)
                    {
                        float r = blobs[k].R;
                        float hr = r * 0.6f;
                        float ox = lightRight ? r * 0.15f : -r * 0.15f;
                        sb.Draw(circle, new Rectangle((int)(cx + blobs[k].Dx + ox - hr), (int)(cy + blobs[k].Dy - r * 0.2f - hr), (int)(hr * 2f), (int)(hr * 2f)), hl);
                    }
                }
            }
        }

        /// <summary>Overcast deck: three soft strips across the top plus hash-placed lumps so it is not a flat bar.</summary>
        private void DrawOvercastDeck(SpriteBatch sb, Texture2D pixel, Texture2D circle, int vpW, int vpH, float camX, Atmosphere atmo, float cloudCover)
        {
            if (cloudCover <= GameConfig.Sky.OvercastDeckStart) return;
            float k = MathHelper.Clamp((cloudCover - GameConfig.Sky.OvercastDeckStart) / (1f - GameConfig.Sky.OvercastDeckStart), 0f, 1f);
            float yScale = vpH / 720f;
            Color deck = Dim(DeckColor, skyBrightness * skyDim);

            sb.Draw(pixel, new Rectangle(0, 0, vpW, (int)(70 * yScale)), deck * (0.8f * k));
            sb.Draw(pixel, new Rectangle(0, (int)(50 * yScale), vpW, (int)(60 * yScale)), deck * (0.5f * k));
            sb.Draw(pixel, new Rectangle(0, (int)(95 * yScale), vpW, (int)(50 * yScale)), deck * (0.3f * k));

            float span = vpW + 300f;
            Color lump = deck * (0.25f * k);
            for (int i = 0; i < GameConfig.Sky.DeckBlobCount; i++)
            {
                int h = MixHash(i + 5000);
                float w = 120f + (h & 0xFF) * (100f / 255f);
                float bx = ((h >> 8) & 0xFFF) * (span / 4096f) + atmo.DeckDrift - camX * GameConfig.Sky.DeckParallax;
                float sx = WrapScreenX(bx, w, vpW);
                float y = ((h >> 20) & 0x7F) * (130f / 127f) * yScale;
                DrawUtil.DrawEllipse(sb, circle, sx + w * 0.5f, y, w * 0.5f, 20f * yScale, lump);
            }
        }

        // --- GOD RAYS ---

        /// <summary>Fan of soft rays pointing down from the sun; strongest when the sun is low, gone in rain.</summary>
        private void DrawGodRays(SpriteBatch sb, Texture2D pixel, Texture2D circle, int vpH, float weatherIntensity, float globalTime)
        {
            if (!SunVisible) return;
            float strength = MathHelper.Clamp(1f - weatherIntensity * 2.5f, 0f, 1f)
                * MathHelper.Clamp((0.9f - SunElevation) / 0.7f, 0.35f, 1f) * sunFade;
            if (strength <= 0.01f) return;

            Color rayC = Color.Lerp(RayLowColor, RayHighColor, MathHelper.Clamp(SunElevation / 0.3f, 0f, 1f));
            float length = vpH * GameConfig.Sky.GodRayLengthFrac;
            DrawSoftGlow(sb, circle, SunScreenPos.X, SunScreenPos.Y, GameConfig.Sky.GodRayBloomRadius,
                GameConfig.Sky.GodRayBloomRadius * 0.4f, BloomColor, 0.06f * strength, 4);

            int n = GameConfig.Sky.GodRayCount;
            int half = n / 2;
            for (int i = 0; i < n; i++)
            {
                float angle = MathHelper.PiOver2 + (i - half) * GameConfig.Sky.GodRaySpread + (float)Math.Sin(globalTime * 0.15 + i) * 0.03f;
                float width = 18f + ((i * 7) % 4) * 12f;
                float a = GameConfig.Sky.GodRayAlpha * strength * (0.65f + 0.35f * (float)Math.Sin(globalTime * 0.6 + i * 1.3));
                Vector2 end = SunScreenPos + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * length;
                DrawUtil.DrawLine(sb, pixel, SunScreenPos, end, width, rayC * a);
                DrawUtil.DrawLine(sb, pixel, SunScreenPos, end, width * 0.5f, rayC * (a * 0.7f));
            }
        }

        // =========================================================
        //  FOREGROUND (forest silhouette, in front of the sky, behind the tiles)
        // =========================================================

        /// <summary>
        /// Nearest distance layer: a procedural forest silhouette on rolling ground, generated from an integer hash so
        /// it costs no memory. Drawn AFTER the weather's sky pass and BEFORE the world tiles. Own Begin/End.
        /// </summary>
        public void DrawForeground(SpriteBatch sb, Texture2D pixel, Texture2D circle, int vpW, int vpH, float camX,
            float horizonScreenY, DayNightCycle dn, Atmosphere atmo, float skyDim, float mistIntensity, float globalTime, int sunlightLevel)
        {
            ComputeLayout(vpH, horizonScreenY);
            float dim = MathHelper.Clamp(skyDim, 0f, 1f);
            float bright = ComputeSkyBrightness(dn, sunlightLevel);
            Color hz = dn.GetHorizonColor();

            Color treeC = Dim(ForestBase, bright);
            treeC = Color.Lerp(treeC, hz, MathHelper.Clamp(GameConfig.Sky.ForestHaze + GameConfig.Sky.MistHazeBonus * mistIntensity, 0f, 1f));
            treeC = Dim(treeC, dim);
            Color groundC = Dim(treeC, 0.9f);

            int spacing = GameConfig.Sky.ForestSlotSpacing;
            float layerX = camX * GameConfig.Sky.ForestParallax;
            int layerXi = (int)Math.Floor(layerX);
            int s0 = (int)Math.Floor((layerX - 64f) / spacing);
            int s1 = (int)Math.Floor((layerX + vpW + 64f) / spacing);
            int baseLine = (int)forestBaseY;
            float wind = atmo.WindSpeed * GameConfig.Sky.ForestSwayAmp;

            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);

            // --- TREES ---
            for (int s = s0; s <= s1; s++)
            {
                int h = MixHash(s);
                if ((h & 3) == 0) continue;                                   // 75% of slots hold a tree
                int sx = s * spacing - layerXi + ((h >> 2) & 15) - 8;
                int baseY = baseLine + GroundRipple(s);
                int trunkH = 18 + ((h >> 6) & 31);
                int sway = (int)(wind * Math.Sin(globalTime * 1.2 + s));

                if (((h >> 11) & 1) == 0)
                {
                    // conifer: three stacked tiers narrowing upward, the top tier sways
                    int segH = (int)(trunkH * 0.45f);
                    if (segH < 3) segH = 3;
                    int tierBottom = baseY - (int)(trunkH * 0.6f);
                    sb.Draw(pixel, new Rectangle(sx - 13, tierBottom - segH, 26, segH), treeC);
                    sb.Draw(pixel, new Rectangle(sx - 9, tierBottom - segH * 2, 18, segH), treeC);
                    sb.Draw(pixel, new Rectangle(sx - 5 + sway, tierBottom - segH * 3, 10, segH), treeC);
                    sb.Draw(pixel, new Rectangle(sx - 1, tierBottom - 2, 3, baseY + 6 - (tierBottom - 2)), treeC);
                }
                else
                {
                    // broadleaf: two overlapping discs on a trunk, the upper disc sways
                    int r1 = 12 + ((h >> 12) & 7);
                    int cy1 = baseY - trunkH - r1 / 2;
                    int r2 = (int)(r1 * 0.8f);
                    DrawUtil.DrawCircle(sb, circle, sx, cy1, r1, treeC);
                    DrawUtil.DrawCircle(sb, circle, sx + 8 + sway, cy1 - 6, r2, treeC);
                    sb.Draw(pixel, new Rectangle(sx - 1, cy1, 3, baseY + 6 - cy1), treeC);
                }
            }

            // --- ROLLING GROUND (drawn last so it cleanly cuts the trunks) ---
            int colW = GameConfig.Sky.ForestColumnWidth;
            for (int mx = 0; mx < vpW; mx += colW)
            {
                float sf = (mx + layerX) / spacing;
                int top = baseLine + GroundRipple(sf);
                if (top >= vpH) continue;
                if (top < 0) top = 0;
                sb.Draw(pixel, new Rectangle(mx, top, colW, vpH - top), groundC);
            }

            sb.End();
        }

        /// <summary>Gentle two-frequency ripple (+/- 14 px) of the forest floor, in slot units.</summary>
        private static int GroundRipple(float slot)
        {
            return (int)(Math.Sin(slot * 0.35) * 6.0 + Math.Sin(slot * 0.11) * 8.0);
        }

        /// <summary>Murmur-style integer mix of a slot index with the world seed; non-negative result.</summary>
        private int MixHash(int s)
        {
            unchecked
            {
                int h = s * 73856093 ^ seed;
                h ^= h >> 13;
                h *= (int)0x5bd1e995;
                h ^= h >> 15;
                return h & 0x7fffffff;
            }
        }

        // =========================================================
        //  CLOUD SHADOWS
        // =========================================================

        /// <summary>
        /// Fills shade[i] in 0..1 for visible tile columns startX..endX-1 (i = x - startX) from the near cloud layer,
        /// 0 when sunlightLevel is below CloudShadowMinSunlight. Uses the same screen mapping as DrawClouds so the
        /// shade glides exactly under its cloud. shade.Length >= endX - startX is the caller's guarantee.
        /// </summary>
        public void FillCloudShade(float[] shade, int startX, int endX, int tileSize, Camera2D camera, int vpW, int vpH, Atmosphere atmo, int sunlightLevel)
        {
            int n = endX - startX;
            for (int i = 0; i < n; i++) shade[i] = 0f;
            if (sunlightLevel < GameConfig.Sky.CloudShadowMinSunlight || atmo.Clouds == null || n <= 0) return;

            Atmosphere.Cloud[] clouds = atmo.Clouds;
            float zoom = camera.Zoom;
            float camX = camera.Position.X;
            float halfViewW = (vpW * 0.5f) / zoom;
            float sunShift = SunVisible ? (SunScreenPos.X - vpW * 0.5f) * GameConfig.Sky.CloudShadowSunShift : 0f;
            float reserveAlpha = MathHelper.Clamp((lastCloudCover - GameConfig.Sky.ReserveCloudCoverStart) * 2f, 0f, 1f);
            float dayRamp = MathHelper.Clamp((sunlightLevel - (GameConfig.Sky.CloudShadowMinSunlight - 1)) / 6f, 0f, 1f);
            float edgePx = GameConfig.Sky.CloudShadowEdgePx;

            for (int c = 0; c < clouds.Length; c++)
            {
                int layer = clouds[c].Layer;
                if (layer == 0) continue;
                float mul = layer == 2 ? reserveAlpha : 1f;
                float op = clouds[c].Opacity * mul;
                if (op < GameConfig.Sky.CloudShadowMinOpacity) continue;

                float w = clouds[c].Width;
                float s0 = WrapScreenX(clouds[c].X - camX * GameConfig.Sky.NearCloudParallax, w, vpW) + sunShift;
                float s1 = s0 + w;
                // screen span -> world tile columns
                float w0 = camX - halfViewW + s0 / zoom;
                float w1 = camX - halfViewW + s1 / zoom;
                int t0 = Math.Max(startX, (int)Math.Floor(w0 / tileSize));
                int t1 = Math.Min(endX - 1, (int)Math.Floor(w1 / tileSize));
                float strength = op * GameConfig.Sky.CloudShadowStrength * dayRamp;

                for (int x = t0; x <= t1; x++)
                {
                    float sx = (x * tileSize + tileSize * 0.5f - camX + halfViewW) * zoom;
                    float d = Math.Min(sx - s0, s1 - sx);
                    float edge = MathHelper.Clamp(d / edgePx, 0f, 1f);
                    float v = strength * edge;
                    int i = x - startX;
                    if (v > shade[i]) shade[i] = v;
                }
            }
        }

        // =========================================================
        //  HELPERS
        // =========================================================

        /// <summary>
        /// Soft radial glow from the hard-edged circle texture: 'steps' concentric discs from rOuter down to rInner,
        /// each adding peakAlpha / steps, so the alpha ramps in small equal steps and the centre accumulates peakAlpha.
        /// </summary>
        private static void DrawSoftGlow(SpriteBatch sb, Texture2D circle, float x, float y, float rOuter, float rInner,
            Color color, float peakAlpha, int steps)
        {
            if (peakAlpha <= 0.002f || steps < 1) return;
            Color c = color * (peakAlpha / steps);
            for (int k = 0; k < steps; k++)
            {
                float r = rOuter - (rOuter - rInner) * (k / (float)steps);
                DrawUtil.DrawCircle(sb, circle, x, y, r, c);
            }
        }

        /// <summary>Opaque colour scaled by a 0..1 brightness (unlike Color * f this keeps alpha at 255).</summary>
        private static Color Dim(Color c, float f)
        {
            if (f > 1f) f = 1f;
            if (f < 0f) f = 0f;
            return new Color((int)(c.R * f), (int)(c.G * f), (int)(c.B * f));
        }
    }
}
