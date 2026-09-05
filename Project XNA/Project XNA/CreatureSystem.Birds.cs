using System;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    /// <summary>
    /// Perching birds that scatter, in mini-flocks. Fields: PerchTile/Home = perch, OnGround = ground
    /// perch, GroupId = flock, Dir = heading, TargetAlt = cruise altitude, NoLand = leaving at dusk,
    /// TakeoffDelay = staggered scatter, RetargetTimer = landing check, AnimTimer = flap clock (also the
    /// hop timer while perched), AuxTimer = idle action timer, Counter/IdleTimer = peck cycles,
    /// BlockedTimer = time spent flying into terrain.
    /// </summary>
    public partial class CreatureSystem
    {
        // --- BIRD STATES ---
        public const int BirdPerched = 0;
        public const int BirdTakeOff = 1;
        public const int BirdFlying = 2;
        public const int BirdLanding = 3;

        private static readonly int[] canopyOffsets = new int[] { 1, -1, 2, -2, 3, -3 };

        // =========================================================
        //  SPAWNING
        // =========================================================

        /// <summary>Spawn attempt: mostly a perched group on an off-screen tree, sometimes a flying pair entering the band.</summary>
        private void TrySpawnBirds()
        {
            if (Rand() < GameConfig.Fauna.BirdFlyingPairChance) TrySpawnFlyingPair();
            else TrySpawnPerchedGroup();
        }

        private void TrySpawnPerchedGroup()
        {
            int tx = RandomOffscreenBandColumn();

            // Ground perch: one or two birds pecking on open ground
            if (Rand() < GameConfig.Fauna.BirdGroundPerchChance)
            {
                int surf;
                if (!FindSurface(tx, out surf)) return;
                if (world.GetTile(tx, surf - 1) != BlockID.Air) return;
                int gid = nextGroupId++;
                int n = 1 + rng.Next(2);
                for (int k = 0; k < n; k++)
                    SpawnPerchedBird(new Point(tx, surf), k * 7, gid, true);
                return;
            }

            // Canopy perch: 2-4 birds on the same tree
            Point perch;
            if (!FindCanopyPerch(tx, out perch)) return;
            int groupId = nextGroupId++;
            int want = 2 + rng.Next(3);
            int placed = 0;
            if (SpawnPerchedBird(perch, 0, groupId, false) != null) placed++;

            for (int i = 0; i < canopyOffsets.Length && placed < want; i++)
            {
                Point p2;
                if (FindCanopyPerchNear(perch.X + canopyOffsets[i], perch.Y, out p2))
                {
                    if (SpawnPerchedBird(p2, 0, groupId, false) != null) placed++;
                }
            }
            // Lone canopy tile: share it with x offsets
            int share = 4;
            while (placed < want && share <= 8)
            {
                if (SpawnPerchedBird(perch, share, groupId, false) != null) placed++;
                if (placed < want && SpawnPerchedBird(perch, -share, groupId, false) != null) placed++;
                share += 4;
            }
        }

        private Creature SpawnPerchedBird(Point perchTile, int xOffset, int groupId, bool ground)
        {
            if (CountOf(CreatureType.Bird) >= GameConfig.Fauna.MaxBirds) return null;
            Creature c = Allocate(CreatureType.Bird);
            if (c == null) return null;
            c.PerchTile = perchTile;
            c.Position = new Vector2(perchTile.X * tileSize + 3 + xOffset, perchTile.Y * tileSize - 5);
            c.Home = c.Position;
            c.State = BirdPerched;
            c.StateTimer = Rand(GameConfig.Fauna.BirdPerchMin, GameConfig.Fauna.BirdPerchMax);
            c.Variant = rng.Next(CreatureRenderer.BirdPaletteCount);
            c.FacingRight = rng.Next(2) == 0;
            c.AuxTimer = Rand(2f, 5f);
            c.OnGround = ground;
            c.GroupId = groupId;
            c.Dir = c.FacingRight ? 1 : -1;
            c.FadeInTime = 0.3f;
            return c;
        }

        /// <summary>A pair entering from the off-screen band edge, heading across the view.</summary>
        private void TrySpawnFlyingPair()
        {
            int side = RandSign();
            float x = camX + side * (halfViewW + GameConfig.Fauna.OffscreenSpawnMarginPx + Rand() * 160f);
            int tx = ClampColumn(TileOf(x));
            int surf;
            if (!FindSurface(tx, out surf)) return;
            float alt = (surf - 12 - Rand() * 8f) * tileSize;
            if (alt < 32f) alt = 32f;
            int dir = -side;
            int gid = nextGroupId++;
            int variant = rng.Next(CreatureRenderer.BirdPaletteCount);

            for (int k = 0; k < 2; k++)
            {
                if (CountOf(CreatureType.Bird) >= GameConfig.Fauna.MaxBirds) return;
                Creature c = Allocate(CreatureType.Bird);
                if (c == null) return;
                c.Position = new Vector2(tx * tileSize - dir * k * 14, alt + k * 8);
                c.State = BirdFlying;
                c.Dir = dir;
                c.FacingRight = dir > 0;
                c.Velocity = new Vector2(dir * Rand(GameConfig.Fauna.BirdFlySpeedMin, GameConfig.Fauna.BirdFlySpeedMax), 0f);
                c.TargetAlt = alt;
                c.Variant = variant;
                c.GroupId = gid;
                c.RetargetTimer = GameConfig.Fauna.BirdLandCheckInterval;
                c.AnimTimer = Rand();
                c.FadeInTime = 0.3f;
            }
        }

        // =========================================================
        //  BEHAVIOUR
        // =========================================================

        private void UpdateBird(Creature c)
        {
            switch (c.State)
            {
                case BirdPerched: UpdateBirdPerched(c); break;
                case BirdTakeOff: UpdateBirdTakeOff(c); break;
                case BirdFlying: UpdateBirdFlight(c); break;
                case BirdLanding: UpdateBirdLanding(c); break;
            }
        }

        private void UpdateBirdPerched(Creature c)
        {
            // Staggered scatter from a flock-mate's take-off
            if (c.TakeoffDelay > 0f)
            {
                c.TakeoffDelay -= dt;
                if (c.TakeoffDelay <= 0f)
                {
                    StartTakeOff(c, sunlight <= GameConfig.Fauna.BirdDuskSunlight);
                    return;
                }
            }

            bool perchOk = c.OnGround
                ? world.IsTileSolidAt(c.PerchTile.X, c.PerchTile.Y)
                : world.GetTile(c.PerchTile.X, c.PerchTile.Y) == BlockID.Leaves;
            bool dusk = sunlight <= GameConfig.Fauna.BirdDuskSunlight;
            bool playerClose = DistSq(c.Position, playerCenter) < GameConfig.Fauna.BirdFleeRadius * GameConfig.Fauna.BirdFleeRadius;

            c.StateTimer -= dt;
            if (!perchOk || dusk || playerClose || c.StateTimer <= 0f)
            {
                StartTakeOff(c, dusk);
                return;
            }

            // Idle life: flip, hop, peck
            if (c.AnimTimer > 0f) c.AnimTimer -= dt;      // hop (drawn 2 px up while > 0)
            c.AuxTimer -= dt;
            if (c.AuxTimer <= 0f)
            {
                c.AuxTimer = Rand(2f, 5f);
                float r = Rand();
                if (r < 0.4f) c.FacingRight = !c.FacingRight;
                else if (r < 0.7f) c.AnimTimer = 0.1f;
                if (c.OnGround && Rand() < 0.6f) { c.Counter = 3; c.IdleTimer = 0f; }
            }
            if (c.Counter > 0)
            {
                c.IdleTimer += dt;
                if (c.IdleTimer >= 0.3f) { c.IdleTimer -= 0.3f; c.Counter--; }
            }
        }

        /// <summary>Launches a perched bird away from the player (or toward the nearest world edge at dusk) and cascades to its flock.</summary>
        private void StartTakeOff(Creature c, bool leaving)
        {
            int awayDir = c.Position.X >= playerCenter.X ? 1 : -1;
            if (leaving) awayDir = c.Position.X < world.Width * tileSize * 0.5f ? -1 : 1;

            c.Dir = awayDir;
            c.FacingRight = awayDir > 0;
            c.Velocity = new Vector2(awayDir * 60f, -90f);
            c.State = BirdTakeOff;
            c.StateTimer = GameConfig.Fauna.BirdTakeOffTime;
            c.TargetAlt = c.Position.Y - Rand(160f, 320f);
            if (c.TargetAlt < 32f) c.TargetAlt = 32f;
            c.NoLand = leaving;
            c.TakeoffDelay = 0f;
            c.Counter = 0;
            c.AnimTimer = 0f;
            c.BlockedTimer = 0f;
            c.RetargetTimer = GameConfig.Fauna.BirdLandCheckInterval;

            // Cascade: flock-mates within reach scatter a beat later
            if (c.GroupId == 0) return;
            float r2 = GameConfig.Fauna.BirdCascadeRadius * GameConfig.Fauna.BirdCascadeRadius;
            for (int j = 0; j < pool.Length; j++)
            {
                Creature o = pool[j];
                if (!o.Active || o == c || o.Type != CreatureType.Bird) continue;
                if (o.State != BirdPerched || o.GroupId != c.GroupId || o.TakeoffDelay > 0f) continue;
                if (DistSq(o.Position, c.Position) < r2)
                    o.TakeoffDelay = 0.02f + Rand() * GameConfig.Fauna.BirdCascadeDelayMax;
            }
        }

        private void UpdateBirdTakeOff(Creature c)
        {
            c.Position += c.Velocity * dt;
            c.AnimTimer += dt;
            c.StateTimer -= dt;
            if (c.StateTimer <= 0f)
            {
                c.State = BirdFlying;
                c.Velocity.X = c.Dir * Rand(GameConfig.Fauna.BirdFlySpeedMin, GameConfig.Fauna.BirdFlySpeedMax);
                c.Velocity.Y = 0f;
            }
        }

        private void UpdateBirdFlight(Creature c)
        {
            // --- FLOCK ROLE: lowest-index live member in the air leads ---
            Creature leader = null;
            int rank = 0;
            if (c.GroupId != 0)
            {
                for (int j = 0; j < pool.Length; j++)
                {
                    Creature o = pool[j];
                    if (!o.Active || o.Type != CreatureType.Bird || o.GroupId != c.GroupId) continue;
                    if (o.State != BirdFlying && o.State != BirdTakeOff) continue;
                    if (leader == null) leader = o;
                    if (j < c.Index) rank++;
                }
            }
            bool isLeader = leader == null || leader == c;

            float T = c.Age;
            if (isLeader)
            {
                if (c.NoLand) c.Velocity.X = c.Dir * GameConfig.Fauna.BirdLeaveSpeed;
                c.Velocity.Y = MathHelper.Clamp((c.TargetAlt - c.Position.Y) * 1.5f, -70f, 40f) + (float)Math.Sin(T * 9f) * 6f;
            }
            else
            {
                // Follower: slot i = rank - 1 behind the leader, staggered above/below
                int slot = rank - 1;
                Vector2 offset = new Vector2(-leader.Dir * (12f + 8f * slot), (slot % 2 == 0) ? -8f : 8f);
                Vector2 desired = leader.Position + offset;
                Vector2 targetVel = leader.Velocity + (desired - c.Position) * 2.5f;
                float lerp = 4f * dt;
                if (lerp > 1f) lerp = 1f;
                c.Velocity = Vector2.Lerp(c.Velocity, targetVel, lerp);
                float len2 = c.Velocity.LengthSquared();
                if (len2 > GameConfig.Fauna.BirdFollowMaxSpeed * GameConfig.Fauna.BirdFollowMaxSpeed)
                    c.Velocity *= GameConfig.Fauna.BirdFollowMaxSpeed / (float)Math.Sqrt(len2);
                c.Dir = leader.Dir;
                c.NoLand = leader.NoLand;
                c.TargetAlt = leader.TargetAlt;
            }

            // --- SEPARATION ---
            float sep2 = GameConfig.Fauna.BirdSeparationPx * GameConfig.Fauna.BirdSeparationPx;
            for (int j = 0; j < pool.Length; j++)
            {
                Creature o = pool[j];
                if (!o.Active || o == c || o.Type != CreatureType.Bird || o.State == BirdPerched) continue;
                if (DistSq(o.Position, c.Position) < sep2)
                    c.Position += AwayFrom(c.Position, o.Position) * GameConfig.Fauna.BirdSeparationSpeed * dt;
            }

            // --- TERRAIN AVOIDANCE: climb, and turn around if still blocked after 0.5 s ---
            Vector2 ahead = c.Position + c.Velocity * 0.25f;
            if (IsSolidAtPx(ahead.X + 5f, ahead.Y + 2f) || IsSolidAtPx(c.Position.X + 5f + c.Velocity.X * 0.25f, c.Position.Y + 2f))
            {
                c.TargetAlt -= 200f * dt;
                if (c.Velocity.Y > -40f) c.Velocity.Y = -40f;
                c.BlockedTimer += dt;
                if (c.BlockedTimer > 0.5f)
                {
                    c.Dir = -c.Dir;
                    c.Velocity.X = -c.Velocity.X;
                    c.BlockedTimer = 0f;
                }
            }
            else c.BlockedTimer = 0f;

            // --- INTEGRATE ---
            c.Position += c.Velocity * dt;
            c.Position.X += wind * GameConfig.Fauna.BirdWindPush * dt;
            if (c.Position.Y < 16f) c.Position.Y = 16f;
            float worldRight = (world.Width - 2) * tileSize;
            if (c.Position.X < 32f) { c.Dir = 1; c.Velocity.X = Math.Abs(c.Velocity.X); }
            else if (c.Position.X > worldRight - 32f) { c.Dir = -1; c.Velocity.X = -Math.Abs(c.Velocity.X); }
            c.FacingRight = c.Velocity.X >= 0f;
            c.AnimTimer += dt;

            // --- LANDING SEARCH (leader only, never at dusk) ---
            if (!isLeader || c.NoLand) return;
            c.RetargetTimer -= dt;
            if (c.RetargetTimer > 0f) return;
            c.RetargetTimer = GameConfig.Fauna.BirdLandCheckInterval;
            if (DistSq(c.Position, playerCenter) < GameConfig.Fauna.BirdLandPlayerDist * GameConfig.Fauna.BirdLandPlayerDist) return;
            if (Rand() >= GameConfig.Fauna.BirdLandChance) return;

            int fromX = TileOf(c.Position.X);
            for (int a = 0; a < 5; a++)
            {
                int tx = fromX + c.Dir * (8 + rng.Next(17));
                Point perch;
                if (!FindCanopyPerch(tx, out perch)) continue;
                Vector2 perchPos = new Vector2(perch.X * tileSize + 3, perch.Y * tileSize - 5);
                if (DistSq(perchPos, playerCenter) < 160f * 160f) continue;
                BeginLanding(c, perch);

                // Followers land on canopy tops of the same tree, else keep flying and eventually despawn
                for (int j = 0; j < pool.Length; j++)
                {
                    Creature o = pool[j];
                    if (!o.Active || o == c || o.Type != CreatureType.Bird || o.GroupId != c.GroupId || o.State != BirdFlying) continue;
                    for (int k = 0; k < canopyOffsets.Length; k++)
                    {
                        Point p2;
                        if (FindCanopyPerchNear(perch.X + canopyOffsets[k], perch.Y, out p2) && !PerchTaken(p2, o))
                        {
                            BeginLanding(o, p2);
                            break;
                        }
                    }
                }
                return;
            }
        }

        private bool PerchTaken(Point perch, Creature except)
        {
            for (int j = 0; j < pool.Length; j++)
            {
                Creature o = pool[j];
                if (!o.Active || o == except || o.Type != CreatureType.Bird) continue;
                if ((o.State == BirdLanding || o.State == BirdPerched) && o.PerchTile == perch) return true;
            }
            return false;
        }

        private void BeginLanding(Creature c, Point perch)
        {
            c.State = BirdLanding;
            c.PerchTile = perch;
            c.Target = new Vector2(perch.X * tileSize + 3, perch.Y * tileSize - 5);
            c.OnGround = false;
        }

        private void UpdateBirdLanding(Creature c)
        {
            if (world.GetTile(c.PerchTile.X, c.PerchTile.Y) != BlockID.Leaves)
            {
                c.State = BirdFlying;
                return;
            }
            Vector2 to = c.Target - c.Position;
            float d = to.Length();
            if (d < 3f)
            {
                c.Position = c.Target;
                c.Velocity = Vector2.Zero;
                c.State = BirdPerched;
                c.StateTimer = Rand(GameConfig.Fauna.BirdPerchMin, GameConfig.Fauna.BirdPerchMax);
                c.AuxTimer = Rand(2f, 5f);
                c.AnimTimer = 0f;
                c.FacingRight = rng.Next(2) == 0;
                return;
            }
            c.Velocity = to * (GameConfig.Fauna.BirdLandSpeed / d);
            // A hill between bird and perch: abort and keep flying
            Vector2 ahead = c.Position + c.Velocity * 0.2f;
            if (IsSolidAtPx(ahead.X + 5f, ahead.Y + 2f))
            {
                c.State = BirdFlying;
                c.TargetAlt = c.Position.Y - 120f;
                return;
            }
            c.Position += c.Velocity * dt;
            c.FacingRight = c.Velocity.X >= 0f;
            c.AnimTimer += dt;
        }
    }
}
