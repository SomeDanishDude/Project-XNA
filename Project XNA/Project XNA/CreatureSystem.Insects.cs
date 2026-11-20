using System;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    /// <summary>
    /// Butterflies (day, over flowers) and fireflies (night, blinking, additive glow).
    /// Butterfly fields: Home/PerchTile = flower, Target = hover goal, RetargetTimer = new-home timer,
    /// FleeTimer, AnimTimer/AnimFrame = wing flap. Firefly fields: Home = leash centre, Desired = wanted
    /// velocity, RetargetTimer = heading timer, FleeTimer, Blink* = async blink cycle.
    /// </summary>
    public partial class CreatureSystem
    {
        // --- BUTTERFLY STATES ---
        public const int ButterflyHover = 0;
        public const int ButterflyToRest = 1;
        public const int ButterflyRest = 2;
        public const int ButterflyFlee = 3;
        public const int ButterflyLeave = 4;    // fluttering away while fading (home destroyed / disturbed)

        // =========================================================
        //  BUTTERFLIES
        // =========================================================

        /// <summary>Spawn attempt: a flower on the ground line of a random band column seeds 1-3 butterflies.</summary>
        private void TrySpawnButterflies()
        {
            int tx = RandomBandColumn();
            int surf;
            if (!FindSurface(tx, out surf)) return;
            if (world.GetTile(tx, surf - 1) != BlockID.Flower) return;

            int n = 1 + rng.Next(3);
            for (int k = 0; k < n; k++)
            {
                if (CountOf(CreatureType.Butterfly) >= GameConfig.Fauna.MaxButterflies) break;

                // First one homes on the found flower; the others try other flowers within +-4 tiles
                Point flower = new Point(tx, surf - 1);
                if (k > 0)
                {
                    for (int a = 0; a < 4; a++)
                    {
                        int ox = tx + rng.Next(-4, 5);
                        int s2;
                        if (FindSurface(ox, out s2) && world.GetTile(ox, s2 - 1) == BlockID.Flower)
                        {
                            flower = new Point(ox, s2 - 1);
                            break;
                        }
                    }
                }

                Vector2 pos = new Vector2(flower.X * tileSize + 6 + Rand(-10f, 10f), flower.Y * tileSize - 6 + Rand(-8f, 4f));
                SpawnButterfly(pos, flower);
            }
        }

        private Creature SpawnButterfly(Vector2 pos, Point homeTile)
        {
            Creature c = Allocate(CreatureType.Butterfly);
            if (c == null) return null;
            c.Position = pos;
            SetButterflyHome(c, homeTile.X, homeTile.Y);
            c.Phase = Rand() * MathHelper.TwoPi;
            c.Variant = rng.Next(CreatureRenderer.ButterflyPaletteCount);
            c.RetargetTimer = Rand(GameConfig.Fauna.ButterflyRetargetMin, GameConfig.Fauna.ButterflyRetargetMax);
            c.FadeInTime = GameConfig.Fauna.ButterflyFadeIn;
            c.FadeOutTime = GameConfig.Fauna.ButterflyFadeOut;
            c.State = ButterflyHover;
            return c;
        }

        /// <summary>Leaves broken by day: a butterfly was hiding there. Homes on a nearby flower or just flutters off.</summary>
        private void SpawnDisturbedButterfly(int tileX, int tileY)
        {
            if (CountOf(CreatureType.Butterfly) >= GameConfig.Fauna.MaxButterflies) return;

            Point home = new Point(-1, -1);
            for (int ox = -6; ox <= 6; ox++)
            {
                int x = tileX + ox;
                if (x < 1 || x >= world.Width - 1) continue;
                int surf = world.GetSurfaceHeight(x);
                if (world.GetTile(x, surf - 1) == BlockID.Flower)
                {
                    if (home.X < 0 || Math.Abs(ox) < Math.Abs(home.X - tileX)) home = new Point(x, surf - 1);
                }
            }

            Vector2 pos = new Vector2(tileX * tileSize + 6, tileY * tileSize + 6);
            if (home.X >= 0)
            {
                Creature c = SpawnButterfly(pos, home);
                if (c != null) c.Fade = 0.5f;
            }
            else
            {
                // No flower near: it escapes up and away and fades out
                Creature c = SpawnButterfly(pos, new Point(tileX, tileY));
                if (c == null) return;
                c.State = ButterflyLeave;
                c.Velocity = new Vector2(RandSign() * 35f, -35f);
                c.Fade = 1f;
                c.FadeOutTime = 2.0f;
                StartDying(c);
            }
        }

        private void SetButterflyHome(Creature c, int tileX, int tileY)
        {
            c.PerchTile = new Point(tileX, tileY);
            c.Home = new Vector2(tileX * tileSize + 8, tileY * tileSize + 4);
        }

        private void UpdateButterfly(Creature c)
        {
            if (c.State != ButterflyLeave)
            {
                // Night falls: fade out in place
                if (sunlight < GameConfig.Fauna.ButterflyMinSunlight && !c.Dying) StartDying(c);

                // Home tile gone (player broke the flower): flutter up and away
                int homeTile = world.GetTile(c.PerchTile.X, c.PerchTile.Y);
                if (homeTile != BlockID.Flower && homeTile != BlockID.TallGrass)
                {
                    c.State = ButterflyLeave;
                    c.Velocity = new Vector2(RandSign() * 35f, -35f);
                    StartDying(c);
                }
            }

            // Flee from the player in any state except leaving
            if (c.State != ButterflyLeave && c.State != ButterflyFlee &&
                DistSq(c.Position, playerCenter) < GameConfig.Fauna.ButterflyFleeRadius * GameConfig.Fauna.ButterflyFleeRadius)
            {
                c.State = ButterflyFlee;
                c.FleeTimer = GameConfig.Fauna.ButterflyFleeTime;
                c.Target = c.Position + AwayFrom(c.Position, playerCenter) * 60f + new Vector2(0f, -30f);
            }

            float T = c.Age;
            switch (c.State)
            {
                case ButterflyHover:
                    c.Target = c.Home + new Vector2(
                        (float)Math.Sin(T * 0.7f + c.Phase) * 28f,
                        (float)Math.Sin(T * 1.3f + c.Phase * 1.7f) * 10f - 14f);
                    SteerTo(c, c.Target, 2f, 3f, GameConfig.Fauna.ButterflyHoverSpeed);
                    c.Position += c.Velocity * dt;
                    c.Position.X += wind * GameConfig.Fauna.ButterflyWindPush * dt;

                    c.RetargetTimer -= dt;
                    if (c.RetargetTimer <= 0f)
                    {
                        c.RetargetTimer = Rand(GameConfig.Fauna.ButterflyRetargetMin, GameConfig.Fauna.ButterflyRetargetMax);
                        ButterflyRetarget(c);
                        if (Rand() < GameConfig.Fauna.ButterflyRestChance &&
                            DistSq(c.Position, playerCenter) > GameConfig.Fauna.ButterflyRestPlayerDist * GameConfig.Fauna.ButterflyRestPlayerDist)
                        {
                            c.State = ButterflyToRest;
                            c.StateTimer = 0f;
                        }
                    }
                    break;

                case ButterflyToRest:
                    SteerTo(c, c.Home, 2f, 3f, GameConfig.Fauna.ButterflyHoverSpeed);
                    c.Position += c.Velocity * dt;
                    c.StateTimer += dt;
                    if (DistSq(c.Position, c.Home) < 4f)
                    {
                        c.State = ButterflyRest;
                        c.StateTimer = Rand(2f, 5f);
                        c.Position = new Vector2(c.PerchTile.X * tileSize + 6, c.PerchTile.Y * tileSize + 1);
                        c.Velocity = Vector2.Zero;
                    }
                    else if (c.StateTimer > 6f)
                    {
                        c.State = ButterflyHover;   // wind kept pushing it off; give up
                    }
                    break;

                case ButterflyRest:
                    c.StateTimer -= dt;
                    if (c.StateTimer <= 0f)
                    {
                        c.State = ButterflyHover;
                        c.Velocity = new Vector2(0f, -20f);
                    }
                    break;

                case ButterflyFlee:
                    SteerTo(c, c.Target, 2f, 3f, GameConfig.Fauna.ButterflyFleeSpeed);
                    c.Position += c.Velocity * dt;
                    c.FleeTimer -= dt;
                    if (c.FleeTimer <= 0f) c.State = ButterflyHover;
                    break;

                case ButterflyLeave:
                    c.Position += c.Velocity * dt;
                    c.Position.X += wind * GameConfig.Fauna.ButterflyWindPush * dt;
                    break;
            }

            // Wing flap: fast in the air, slow while resting
            float flapPeriod = c.State == ButterflyRest ? GameConfig.Fauna.ButterflyFlapResting : GameConfig.Fauna.ButterflyFlapFlying;
            c.AnimTimer += dt;
            if (c.AnimTimer >= flapPeriod)
            {
                c.AnimTimer -= flapPeriod;
                c.AnimFrame ^= 1;
            }
        }

        /// <summary>Tests up to 12 random columns within +-12 tiles for another Flower (fallback TallGrass); keeps the old home if none.</summary>
        private void ButterflyRetarget(Creature c)
        {
            int cx = TileOf(c.Position.X);
            int fallbackX = -1, fallbackY = -1;
            for (int a = 0; a < 12; a++)
            {
                int tx = cx + rng.Next(-12, 13);
                if (tx < 1 || tx >= world.Width - 1) continue;
                int surf = world.GetSurfaceHeight(tx);
                int above = world.GetTile(tx, surf - 1);
                if (above == BlockID.Flower)
                {
                    SetButterflyHome(c, tx, surf - 1);
                    return;
                }
                if (above == BlockID.TallGrass && fallbackX < 0)
                {
                    fallbackX = tx;
                    fallbackY = surf - 1;
                }
            }
            if (fallbackX >= 0) SetButterflyHome(c, fallbackX, fallbackY);
        }

        // =========================================================
        //  FIREFLIES
        // =========================================================

        /// <summary>Spawn attempt: 2-4 fireflies over a dark patch of ground, preferring grass, flowers and trees.</summary>
        private void TrySpawnFireflies()
        {
            int tx = RandomBandColumn();
            int surf;
            if (!FindSurface(tx, out surf)) return;
            if (world.GetLight(tx, surf - 1) > GameConfig.Fauna.FireflyMaxSpawnLight) return;   // torch-lit: glow would not read

            // Weight x2 for meadow / tree spots: plain ground only succeeds half the time
            int above = world.GetTile(tx, surf - 1);
            bool good = above == BlockID.TallGrass || above == BlockID.Flower;
            if (!good)
            {
                for (int ox = -3; ox <= 3 && !good; ox++)
                    for (int oy = -3; oy <= 3; oy++)
                        if (world.GetTile(tx + ox, surf - 1 + oy) == BlockID.Leaves) { good = true; break; }
            }
            if (!good && rng.Next(2) == 0) return;

            int n = 2 + rng.Next(3);
            for (int k = 0; k < n; k++)
            {
                if (CountOf(CreatureType.Firefly) >= GameConfig.Fauna.MaxFireflies) break;
                Vector2 home = new Vector2(tx * tileSize + 8 + Rand(-24f, 24f), surf * tileSize - 8 - Rand() * 24f);
                if (IsSolidAtPx(home.X, home.Y)) continue;
                SpawnFirefly(home);
            }
        }

        private void SpawnFirefly(Vector2 home)
        {
            Creature c = Allocate(CreatureType.Firefly);
            if (c == null) return;
            c.Position = home;
            c.Home = home;
            c.FadeInTime = GameConfig.Fauna.FireflyFadeIn;
            c.FadeOutTime = GameConfig.Fauna.FireflyFadeOut;
            c.BlinkLit = false;
            c.BlinkTimer = Rand() * GameConfig.Fauna.FireflyOffMax;   // desynchronise from the start
            c.BlinkOff = Rand(GameConfig.Fauna.FireflyOffMin, GameConfig.Fauna.FireflyOffMax);
            c.RetargetTimer = 0f;
        }

        private void UpdateFirefly(Creature c)
        {
            // Dawn: fade out
            if (sunlight >= GameConfig.Fauna.FireflyDespawnSunlight && !c.Dying) StartDying(c);

            // --- FLEE / GO DARK ---
            bool fleeing = c.FleeTimer > 0f;
            if (!fleeing && DistSq(c.Position, playerCenter) < GameConfig.Fauna.FireflyFleeRadius * GameConfig.Fauna.FireflyFleeRadius)
            {
                fleeing = true;
                c.FleeTimer = GameConfig.Fauna.FireflyFleeTime;
                c.Desired = AwayFrom(c.Position, playerCenter) * GameConfig.Fauna.FireflyFleeSpeed;
                c.BlinkLit = false;
                c.BlinkTimer = 0f;
                c.BlinkOff = Rand(GameConfig.Fauna.FireflyOffMin, GameConfig.Fauna.FireflyOffMax);
            }
            if (fleeing) c.FleeTimer -= dt;

            // --- BLINK (async per creature) ---
            c.BlinkTimer += dt;
            if (c.BlinkLit)
            {
                float remaining = c.BlinkOn - c.BlinkTimer;
                float ramp = Math.Min(c.BlinkTimer, remaining) / GameConfig.Fauna.FireflyBlinkRamp;
                c.BlinkIntensity = MathHelper.Clamp(ramp, 0f, 1f);
                if (remaining <= 0f)
                {
                    c.BlinkLit = false;
                    c.BlinkTimer = 0f;
                    c.BlinkOff = Rand(GameConfig.Fauna.FireflyOffMin, GameConfig.Fauna.FireflyOffMax);
                    c.BlinkIntensity = 0f;
                }
            }
            else
            {
                c.BlinkIntensity = 0f;
                if (!fleeing && c.BlinkTimer >= c.BlinkOff)
                {
                    c.BlinkLit = true;
                    c.BlinkTimer = 0f;
                    c.BlinkOn = Rand(GameConfig.Fauna.FireflyOnMin, GameConfig.Fauna.FireflyOnMax);
                }
            }
            if (fleeing) c.BlinkIntensity = 0f;
            if (c.BlinkIntensity > 0.01f) glowCount++;

            // --- MOTION ---
            if (!fleeing)
            {
                c.RetargetTimer -= dt;
                if (c.RetargetTimer <= 0f)
                {
                    c.RetargetTimer = Rand(GameConfig.Fauna.FireflyHeadingMin, GameConfig.Fauna.FireflyHeadingMax);
                    float angle = Rand() * MathHelper.TwoPi;
                    float speed = Rand(GameConfig.Fauna.FireflySpeedMin, GameConfig.Fauna.FireflySpeedMax);
                    c.Desired = new Vector2((float)Math.Cos(angle) * speed, (float)Math.Sin(angle) * speed);
                }
            }
            float lerp = 2f * dt;
            if (lerp > 1f) lerp = 1f;
            c.Velocity = Vector2.Lerp(c.Velocity, c.Desired, lerp);

            // Soft leash around Home
            if (!fleeing)
            {
                float dx = c.Position.X - c.Home.X;
                float dy = c.Position.Y - c.Home.Y;
                if (Math.Abs(dx) > GameConfig.Fauna.FireflyLeashX || dy < -GameConfig.Fauna.FireflyLeashUp || dy > GameConfig.Fauna.FireflyLeashDown)
                    c.Velocity += (c.Home - c.Position) * GameConfig.Fauna.FireflyLeashPull * dt;
            }

            // Never enter solids: negate the offending axis
            Vector2 next = c.Position + c.Velocity * dt;
            next.X += wind * GameConfig.Fauna.FireflyWindPush * dt;
            if (IsSolidAtPx(next.X, c.Position.Y))
            {
                c.Velocity.X = -c.Velocity.X;
                c.Desired.X = -c.Desired.X;
                next.X = c.Position.X;
            }
            if (IsSolidAtPx(next.X, next.Y))
            {
                c.Velocity.Y = -c.Velocity.Y;
                c.Desired.Y = -c.Desired.Y;
                next.Y = c.Position.Y;
            }
            c.Position = next;
        }
    }
}
