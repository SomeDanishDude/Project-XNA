using System;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    /// <summary>
    /// Ground fauna driven by MoveGround: rabbits (hop, look, bolt) and the reactive micro-critters
    /// flushed by mining and walking (grasshoppers, worms).
    /// Rabbit fields: Dir = hop heading, StateTimer = state clock, IdleTimer = next nibble/twitch,
    /// AnimTimer = nibble remaining, AnimTimer2 = ear twitch remaining, AuxTimer = alert cooldown,
    /// Lifetime = off-screen expiry. Grasshopper: Counter = hops left, StateTimer = landing pause.
    /// Worm: Dir = crawl direction, StateTimer = crawl time / burrow time.
    /// </summary>
    public partial class CreatureSystem
    {
        // --- RABBIT STATES ---
        public const int RabbitIdle = 0;
        public const int RabbitHop = 1;
        public const int RabbitAlert = 2;
        public const int RabbitFlee = 3;
        public const int RabbitLeave = 4;    // dusk: bolts away from the camera and is removed off-screen

        // --- GRASSHOPPER / WORM STATES ---
        public const int HopperAir = 0;
        public const int HopperGround = 1;
        public const int WormCrawl = 0;
        public const int WormBurrow = 1;

        // Hitboxes (offset within the sprite box, size)
        private const int RabbitHbX = 1, RabbitHbY = 2, RabbitHbW = 8, RabbitHbH = 6;
        private const int HopperHbX = 0, HopperHbY = 1, HopperHbW = 6, HopperHbH = 3;
        private const int WormHbW = 2, WormHbH = 2;

        // =========================================================
        //  RABBITS
        // =========================================================

        /// <summary>Spawn attempt: an off-screen meadow column (tall grass within +-6 tiles) gets one rabbit, sometimes a pair.</summary>
        private void TrySpawnRabbits()
        {
            // Crepuscular: full weight at dawn/dusk light, half weight in full day
            if (sunlight > GameConfig.Fauna.RabbitCrepuscularMax && rng.Next(2) == 0) return;

            int tx = RandomOffscreenBandColumn();
            int surf;
            if (!FindSurface(tx, out surf)) return;
            int above = world.GetTile(tx, surf - 1);
            if (above != BlockID.Air && above != BlockID.TallGrass) return;

            bool meadow = false;
            for (int ox = -6; ox <= 6 && !meadow; ox++)
            {
                int x = tx + ox;
                if (x < 1 || x >= world.Width - 1) continue;
                int s2 = world.GetSurfaceHeight(x);
                if (world.GetTile(x, s2 - 1) == BlockID.TallGrass) meadow = true;
            }
            if (!meadow) return;

            SpawnRabbit(tx, surf);
            if (Rand() < GameConfig.Fauna.RabbitPairChance)
            {
                int tx2 = tx + RandSign() * (2 + rng.Next(2));
                int s3;
                if (FindSurface(tx2, out s3))
                {
                    int above2 = world.GetTile(tx2, s3 - 1);
                    if (above2 == BlockID.Air || above2 == BlockID.TallGrass) SpawnRabbit(tx2, s3);
                }
            }
        }

        private void SpawnRabbit(int tx, int surf)
        {
            if (CountOf(CreatureType.Rabbit) >= GameConfig.Fauna.MaxRabbits) return;
            Creature c = Allocate(CreatureType.Rabbit);
            if (c == null) return;
            c.Position = new Vector2(tx * tileSize + 3, surf * tileSize - 8);
            c.Variant = Rand() < GameConfig.Fauna.RabbitWhiteChance ? 2 : rng.Next(2);
            c.Lifetime = Rand(GameConfig.Fauna.RabbitLifeMin, GameConfig.Fauna.RabbitLifeMax);
            c.State = RabbitIdle;
            c.StateTimer = Rand(1f, 4f);
            c.IdleTimer = Rand(2f, 4f);
            c.FacingRight = rng.Next(2) == 0;
            c.Dir = c.FacingRight ? 1 : -1;
            c.Grounded = true;
            c.FadeInTime = 0.3f;
        }

        private void UpdateRabbit(Creature c)
        {
            Vector2 center = new Vector2(c.Position.X + 5f, c.Position.Y + 4f);
            float dsq = DistSq(center, playerCenter);

            // --- LIFECYCLE ---
            c.Lifetime -= dt;
            if (c.Lifetime <= 0f && !InView(c.Position, 16f)) { Remove(c); return; }
            if (c.State == RabbitLeave && !InView(c.Position, 24f)) { Remove(c); return; }
            if (sunlight < GameConfig.Fauna.RabbitMinSunlight && c.State != RabbitLeave)
            {
                c.State = RabbitLeave;
                c.Dir = c.Position.X >= camX ? 1 : -1;
                c.StateTimer = 0f;
            }

            // --- THREAT ASSESSMENT: freeze and look at 10 tiles, bolt at 5 ---
            if (c.State != RabbitLeave)
            {
                if (c.State != RabbitFlee && dsq < GameConfig.Fauna.RabbitFleeRadius * GameConfig.Fauna.RabbitFleeRadius)
                    StartRabbitFlee(c, playerCenter.X);
                else if (c.State == RabbitIdle && c.AuxTimer <= 0f && dsq < GameConfig.Fauna.RabbitAlertRadius * GameConfig.Fauna.RabbitAlertRadius)
                {
                    c.State = RabbitAlert;
                    c.StateTimer = Rand(0.4f, 1.0f);
                    c.FacingRight = playerCenter.X > center.X;
                    c.AnimTimer = 0f;
                }
            }
            if (c.AuxTimer > 0f) c.AuxTimer -= dt;

            // --- IDLE ANIMATION CLOCKS ---
            if (c.AnimTimer > 0f) c.AnimTimer -= dt;
            if (c.AnimTimer2 > 0f) c.AnimTimer2 -= dt;
            if (c.State == RabbitIdle || c.State == RabbitAlert)
            {
                c.IdleTimer -= dt;
                if (c.IdleTimer <= 0f)
                {
                    c.IdleTimer = Rand(2f, 4f);
                    if (c.State == RabbitIdle && Rand() < 0.7f) c.AnimTimer = 0.3f;   // nibble
                    else c.AnimTimer2 = 0.1f;                                         // ear twitch
                }
            }

            // --- STATE MACHINE ---
            switch (c.State)
            {
                case RabbitIdle:
                    MoveGround(c, RabbitHbX, RabbitHbY, RabbitHbW, RabbitHbH, GameConfig.Fauna.GroundMaxFall);
                    c.StateTimer -= dt;
                    if (c.StateTimer <= 0f && c.Grounded)
                    {
                        if (Rand() < 0.3f) c.FacingRight = !c.FacingRight;
                        c.Dir = c.FacingRight ? 1 : -1;
                        StartRabbitHop(c, GameConfig.Fauna.RabbitHopVX, GameConfig.Fauna.RabbitHopVY, false);
                    }
                    break;

                case RabbitHop:
                    MoveGround(c, RabbitHbX, RabbitHbY, RabbitHbW, RabbitHbH, GameConfig.Fauna.GroundMaxFall);
                    c.StateTimer += dt;
                    if (c.Grounded && c.StateTimer > 0.05f)
                    {
                        c.Velocity.X = 0f;
                        c.State = RabbitIdle;
                        c.StateTimer = Rand(1f, 4f);
                    }
                    break;

                case RabbitAlert:
                    MoveGround(c, RabbitHbX, RabbitHbY, RabbitHbW, RabbitHbH, GameConfig.Fauna.GroundMaxFall);
                    c.StateTimer -= dt;
                    if (c.StateTimer <= 0f)
                    {
                        c.State = RabbitIdle;
                        c.StateTimer = Rand(1f, 4f);
                        c.AuxTimer = GameConfig.Fauna.RabbitAlertCooldown;
                    }
                    break;

                case RabbitFlee:
                case RabbitLeave:
                    MoveGround(c, RabbitHbX, RabbitHbY, RabbitHbW, RabbitHbH, GameConfig.Fauna.GroundMaxFall);
                    if (c.Grounded)
                    {
                        c.StateTimer -= dt;
                        if (c.StateTimer <= 0f)
                        {
                            if (c.State == RabbitFlee && dsq > GameConfig.Fauna.RabbitCalmRadius * GameConfig.Fauna.RabbitCalmRadius)
                            {
                                c.Velocity.X = 0f;
                                c.State = RabbitIdle;
                                c.StateTimer = Rand(1f, 4f);
                                c.AuxTimer = GameConfig.Fauna.RabbitAlertCooldown;
                            }
                            else
                            {
                                if (c.State == RabbitFlee) c.Dir = center.X >= playerCenter.X ? 1 : -1;
                                StartRabbitHop(c, GameConfig.Fauna.RabbitFleeVX, GameConfig.Fauna.RabbitFleeVY, true);
                                c.StateTimer = GameConfig.Fauna.RabbitFleeRehop;
                            }
                        }
                    }
                    break;
            }
        }

        private void StartRabbitFlee(Creature c, float threatX)
        {
            c.State = RabbitFlee;
            c.Dir = (c.Position.X + 5f) >= threatX ? 1 : -1;
            c.StateTimer = 0f;
            c.AnimTimer = 0f;
        }

        /// <summary>
        /// Launches a hop in c.Dir after the step / wall / cliff checks: a 1-tile step gets a higher hop,
        /// a wall flips the rabbit, and a calm rabbit will not hop off a 3-tile drop.
        /// </summary>
        private void StartRabbitHop(Creature c, float vx, float vy, bool fleeing)
        {
            int dir = c.Dir;
            int feetY = TileOf(c.Position.Y + RabbitHbY + RabbitHbH - 1);
            int frontX = TileOf(c.Position.X + RabbitHbX + (dir > 0 ? RabbitHbW - 1 : 0));
            int aheadX = frontX + dir;

            if (world.IsTileSolidAt(aheadX, feetY))
            {
                bool stepFree = !world.IsTileSolidAt(aheadX, feetY - 1) && !world.IsTileSolidAt(frontX, feetY - 1);
                if (stepFree) vy = GameConfig.Fauna.RabbitStepVY;
                else dir = -dir;
            }
            else if (!fleeing)
            {
                int cx = frontX + 2 * dir;
                if (!world.IsTileSolidAt(cx, feetY + 1) && !world.IsTileSolidAt(cx, feetY + 2) && !world.IsTileSolidAt(cx, feetY + 3))
                    dir = -dir;
            }

            c.Dir = dir;
            c.FacingRight = dir > 0;
            c.Velocity = new Vector2(dir * vx, vy);
            c.Grounded = false;
            if (c.State != RabbitFlee && c.State != RabbitLeave)
            {
                c.State = RabbitHop;
                c.StateTimer = 0f;
            }
        }

        // =========================================================
        //  GRASSHOPPERS
        // =========================================================

        /// <summary>Pops a grasshopper out at a world position, hopping away from threatX.</summary>
        private void SpawnGrasshopper(Vector2 at, float threatX)
        {
            if (ReactiveCount >= GameConfig.Fauna.MaxReactive) return;
            Creature c = Allocate(CreatureType.Grasshopper);
            if (c == null) return;
            c.Position = new Vector2(at.X - 3f, at.Y - 2f);
            c.Dir = at.X >= threatX ? 1 : -1;
            c.FacingRight = c.Dir > 0;
            c.Velocity = new Vector2(c.Dir * GameConfig.Fauna.GrasshopperHopVX, GameConfig.Fauna.GrasshopperHopVY);
            c.Counter = 1 + rng.Next(3);          // hops remaining after this one (2-4 total)
            c.State = HopperAir;
            c.Fade = 1f;
            c.FadeOutTime = GameConfig.Fauna.GrasshopperFadeOut;
        }

        private void UpdateGrasshopper(Creature c)
        {
            bool wasGrounded = c.Grounded;
            MoveGround(c, HopperHbX, HopperHbY, HopperHbW, HopperHbH, GameConfig.Fauna.GroundMaxFall);
            if (c.BlockedX) c.Dir = -c.Dir;
            if (c.Dying) return;

            if (!c.Grounded)
            {
                c.State = HopperAir;
                return;
            }

            if (!wasGrounded || c.State == HopperAir)
            {
                c.State = HopperGround;
                c.Velocity.X = 0f;
                c.StateTimer = Rand(0.1f, 0.4f);
                c.Counter--;
            }

            c.StateTimer -= dt;
            if (c.StateTimer > 0f) return;

            bool chased = c.Age < 12f &&
                DistSq(c.Position, playerCenter) < GameConfig.Fauna.GrasshopperChaseRadius * GameConfig.Fauna.GrasshopperChaseRadius;
            if (c.Counter > 0 || chased)
            {
                if (chased) c.Dir = c.Position.X >= playerCenter.X ? 1 : -1;
                c.FacingRight = c.Dir > 0;
                c.Velocity = new Vector2(c.Dir * GameConfig.Fauna.GrasshopperHopVX, GameConfig.Fauna.GrasshopperHopVY);
                c.Grounded = false;
                c.State = HopperAir;
            }
            else
            {
                StartDying(c);   // vanishes into the grass
            }
        }

        // =========================================================
        //  WORMS
        // =========================================================

        /// <summary>A worm tumbles out of broken dirt at a world position.</summary>
        private void SpawnWorm(Vector2 at)
        {
            if (ReactiveCount >= GameConfig.Fauna.MaxReactive) return;
            Creature c = Allocate(CreatureType.Worm);
            if (c == null) return;
            c.Position = new Vector2(at.X - 1f, at.Y - 1f);
            c.Velocity = new Vector2(Rand(-30f, 30f), -60f);
            c.Dir = c.Velocity.X >= 0f ? 1 : -1;
            c.State = WormCrawl;
            c.StateTimer = Rand(2.5f, 4f);
            c.Counter = 3;                        // visible segments
            c.Fade = 1f;
        }

        private void UpdateWorm(Creature c)
        {
            MoveGround(c, 0, 0, WormHbW, WormHbH, GameConfig.Fauna.WormMaxFall);

            if (c.State == WormCrawl)
            {
                if (c.Grounded)
                {
                    if (c.BlockedX) c.Dir = -c.Dir;
                    c.Velocity.X = c.Dir * GameConfig.Fauna.WormCrawlSpeed;
                    c.StateTimer -= dt;
                    if (c.StateTimer <= 0f)
                    {
                        c.State = WormBurrow;
                        c.StateTimer = GameConfig.Fauna.WormBurrowTime;
                        c.Velocity.X = 0f;
                    }
                }
                else if (c.Age > 10f)
                {
                    Remove(c);   // fell down a shaft and never landed
                }
            }
            else
            {
                c.Velocity.X = 0f;
                c.StateTimer -= dt;
                // Tail, then body, then head disappear into the ground
                c.Counter = (int)Math.Ceiling(c.StateTimer / (GameConfig.Fauna.WormBurrowTime / 3f));
                if (c.StateTimer <= 0f) Remove(c);
            }
        }
    }
}
