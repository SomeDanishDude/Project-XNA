using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>Kinds of ambient creature the CreatureSystem simulates.</summary>
    public enum CreatureType
    {
        Butterfly = 0,
        Firefly = 1,
        Bird = 2,
        Grasshopper = 3,
        Worm = 4,
        Rabbit = 5,
        Bat = 6,
        Squirrel = 7    // reserved, not implemented
    }

    /// <summary>
    /// One pooled creature. Plain fields reused in place: the pool is allocated once and never grows.
    /// The generic fields (State, Target, Dir, timers...) mean different things per type; each
    /// behaviour file documents its own use.
    /// </summary>
    public class Creature
    {
        public bool Active;
        public int Index;
        public CreatureType Type;
        public int State;
        public float StateTimer;
        public float Age;

        // Visibility ramp: Fade goes 0->1 after spawn and 1->0 once Dying is set; removed at 0.
        public float Fade;
        public bool Dying;
        public float FadeInTime;
        public float FadeOutTime;

        public Vector2 Position;    // world px: top-left of the sprite box (fireflies and bats: body centre)
        public Vector2 Velocity;    // px per second
        public Vector2 Home;        // anchor (flower, leash centre, perch)
        public Vector2 Target;      // steering goal
        public Vector2 Desired;     // desired velocity (fireflies)
        public float TargetAlt;     // cruising altitude in px (birds)

        public bool FacingRight;
        public bool Grounded;
        public bool BlockedX;       // MoveGround hit a wall this frame
        public bool OnGround;       // birds: perched on the ground rather than a canopy
        public bool NoLand;         // birds: leaving at dusk, never lands again

        public float Phase;
        public int Variant;         // palette index
        public int GroupId;         // flock id (birds); 0 = solitary
        public int Dir;             // +1 / -1 horizontal heading
        public int Counter;         // hops left, peck cycles...
        public Point PerchTile;     // home tile (flower, leaf, ceiling)

        // Timers - the usual meaning is in the name, per-type code documents specifics
        public float RetargetTimer;
        public float FleeTimer;
        public float AnimTimer;
        public float AnimTimer2;
        public float IdleTimer;
        public float AuxTimer;
        public float BlockedTimer;
        public float Lifetime;
        public float TakeoffDelay;
        public int AnimFrame;

        // Firefly blink
        public bool BlinkLit;
        public float BlinkTimer;
        public float BlinkOn;
        public float BlinkOff;
        public float BlinkIntensity;

        public void Reset()
        {
            Active = false;
            State = 0;
            StateTimer = 0f;
            Age = 0f;
            Fade = 0f;
            Dying = false;
            FadeInTime = 0.3f;
            FadeOutTime = 0.3f;
            Position = Vector2.Zero;
            Velocity = Vector2.Zero;
            Home = Vector2.Zero;
            Target = Vector2.Zero;
            Desired = Vector2.Zero;
            TargetAlt = 0f;
            FacingRight = true;
            Grounded = false;
            BlockedX = false;
            OnGround = false;
            NoLand = false;
            Phase = 0f;
            Variant = 0;
            GroupId = 0;
            Dir = 1;
            Counter = 0;
            PerchTile = Point.Zero;
            RetargetTimer = 0f;
            FleeTimer = 0f;
            AnimTimer = 0f;
            AnimTimer2 = 0f;
            IdleTimer = 0f;
            AuxTimer = 0f;
            BlockedTimer = 0f;
            Lifetime = 0f;
            TakeoffDelay = 0f;
            AnimFrame = 0;
            BlinkLit = false;
            BlinkTimer = 0f;
            BlinkOn = 0f;
            BlinkOff = 0f;
            BlinkIntensity = 0f;
        }
    }

    /// <summary>
    /// Ambient fauna: a fixed pool of tiny procedural creatures that live in the activity band around
    /// the camera, key off the flora / light / time systems and react to the player and to mining.
    /// This file holds the pool, the band, the spawn scheduler and the helpers shared by the behaviour
    /// files (CreatureSystem.Insects / Birds / Ground / Bats / Sky). Rect art lives in CreatureRenderer.
    /// Transient by design: nothing here is saved; creatures regenerate around the player on load.
    /// </summary>
    public partial class CreatureSystem
    {
        private const int TypeCount = 8;

        // --- CORE STATE ---
        private readonly World world;
        private readonly Random rng;
        private readonly Creature[] pool;
        private readonly int[] countByType = new int[TypeCount];
        private readonly int tileSize;
        private int activeCount;
        private int nextGroupId = 1;

        // --- FRAME CONTEXT (refreshed at the top of Update, read by every behaviour) ---
        private float dt;
        private Vector2 playerCenter;
        private Rectangle playerBounds;
        private int sunlight = GameConfig.DayNight.DaySunlight;
        private float wind;
        private ParticleSystem particles;
        private float camX, camY;             // camera centre (world px)
        private float halfViewW, halfViewH;   // half extents of the visible world rect
        private float bandHalfW, bandHalfH;   // half extents of the activity band
        private int camTileY;

        // --- SCHEDULER ---
        private const int SpawnSlots = 5;     // butterflies, fireflies, birds, rabbits, bats
        private float spawnTimer;
        private int spawnSlot;
        private Point prevFeetTile = new Point(-1, -1);
        private int glowCount;

        // --- PUBLIC API ---

        public CreatureSystem(World world, int seed)
        {
            this.world = world;
            tileSize = world.TileSize;
            rng = new Random(seed ^ 0x5EED5);
            pool = new Creature[GameConfig.Fauna.MaxCreatures];
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = new Creature();
                pool[i].Reset();
                pool[i].Index = i;
            }
            InitSky();
        }

        /// <summary>Number of live creatures in the pool (debug overlay).</summary>
        public int ActiveCount { get { return activeCount; } }

        /// <summary>True while at least one firefly is lit; lets the renderer skip the additive pass.</summary>
        public bool HasGlow { get { return glowCount > 0; } }

        /// <summary>
        /// Once per frame in the Playing state, after player.Update and particles.Update.
        /// Player velocities are px/frame; everything in here is px/s.
        /// </summary>
        public void Update(float dt, Camera2D camera, Viewport viewport, Player player, int sunlightLevel,
            float windSpeed, float timeOfDay, ParticleSystem particles)
        {
            if (dt > GameConfig.Fauna.MaxFrameDt) dt = GameConfig.Fauna.MaxFrameDt;
            this.dt = dt;
            this.particles = particles;
            sunlight = sunlightLevel;
            wind = windSpeed;
            playerBounds = player.Bounds;
            playerCenter = new Vector2(player.Bounds.Center.X, player.Bounds.Center.Y);

            // --- ACTIVITY BAND ---
            Vector2 half = camera.GetHalfViewSize(viewport);
            halfViewW = half.X;
            halfViewH = half.Y;
            camX = camera.Position.X;
            camY = camera.Position.Y;
            bandHalfW = halfViewW + GameConfig.Fauna.BandMarginPx;
            bandHalfH = halfViewH + GameConfig.Fauna.BandMarginYPx;
            camTileY = TileOf(camY);

            UpdateGrassWalk();
            UpdateSpawning();

            // --- SIMULATE ---
            glowCount = 0;
            float despawnW = bandHalfW * GameConfig.Fauna.DespawnBandMult;
            float despawnH = bandHalfH * GameConfig.Fauna.DespawnBandMult;
            for (int i = 0; i < pool.Length; i++)
            {
                Creature c = pool[i];
                if (!c.Active) continue;
                c.Age += dt;

                // Fade ramp
                if (c.Dying)
                {
                    c.Fade -= dt / c.FadeOutTime;
                    if (c.Fade <= 0f) { Remove(c); continue; }
                }
                else if (c.Fade < 1f)
                {
                    c.Fade += dt / c.FadeInTime;
                    if (c.Fade > 1f) c.Fade = 1f;
                }

                // Hard despawn beyond 1.5x band
                if (Math.Abs(c.Position.X - camX) > despawnW || Math.Abs(c.Position.Y - camY) > despawnH)
                {
                    Remove(c);
                    continue;
                }

                switch (c.Type)
                {
                    case CreatureType.Butterfly: UpdateButterfly(c); break;
                    case CreatureType.Firefly: UpdateFirefly(c); break;
                    case CreatureType.Bird: UpdateBird(c); break;
                    case CreatureType.Grasshopper: UpdateGrasshopper(c); break;
                    case CreatureType.Worm: UpdateWorm(c); break;
                    case CreatureType.Rabbit: UpdateRabbit(c); break;
                    case CreatureType.Bat: UpdateBat(c); break;
                }
            }

            UpdateSky(dt, viewport.Width, viewport.Height, sunlightLevel, windSpeed, timeOfDay);
        }

        /// <summary>
        /// Camera-space creature sprites; call just before the player is drawn. Creatures self-tint by
        /// the light of their tile (they render above the darkness overlay); firefly cores and bat eyes do not.
        /// </summary>
        public void DrawWorld(SpriteBatch sb, Texture2D pixel)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                Creature c = pool[i];
                if (!c.Active) continue;
                if (!InView(c.Position, 40f)) continue;

                float brightness = LightAt(c.Position);
                float alpha = c.Fade;
                switch (c.Type)
                {
                    case CreatureType.Butterfly: CreatureRenderer.DrawButterfly(sb, pixel, c, brightness, alpha); break;
                    case CreatureType.Firefly: CreatureRenderer.DrawFirefly(sb, pixel, c, brightness, alpha); break;
                    case CreatureType.Bird: CreatureRenderer.DrawBird(sb, pixel, c, brightness, alpha); break;
                    case CreatureType.Grasshopper: CreatureRenderer.DrawGrasshopper(sb, pixel, c, brightness, alpha); break;
                    case CreatureType.Worm: CreatureRenderer.DrawWorm(sb, pixel, c, brightness, alpha); break;
                    case CreatureType.Rabbit: CreatureRenderer.DrawRabbit(sb, pixel, c, brightness, alpha); break;
                    case CreatureType.Bat: CreatureRenderer.DrawBat(sb, pixel, c, brightness, alpha); break;
                }
            }
        }

        /// <summary>Firefly glow discs. Call inside an already-begun ADDITIVE camera-space batch (skip when !HasGlow).</summary>
        public void DrawGlow(SpriteBatch sb, Texture2D circle)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                Creature c = pool[i];
                if (!c.Active || c.Type != CreatureType.Firefly) continue;
                if (c.BlinkIntensity <= 0.01f) continue;
                if (!InView(c.Position, 24f)) continue;
                CreatureRenderer.DrawFireflyGlow(sb, circle, c, c.Fade);
            }
        }

        /// <summary>The player broke a tile (both the tree-chop and the normal path call this). Tile is already Air.</summary>
        public void OnBlockBroken(int x, int y, int blockId)
        {
            Vector2 at = new Vector2(x * tileSize + tileSize / 2f, y * tileSize + tileSize / 2f);
            float birdR2 = GameConfig.Fauna.BirdBreakRadius * GameConfig.Fauna.BirdBreakRadius;
            float rabbitR2 = GameConfig.Fauna.RabbitBreakRadius * GameConfig.Fauna.RabbitBreakRadius;
            float batR2 = GameConfig.Fauna.BatBreakRadius * GameConfig.Fauna.BatBreakRadius;

            // --- REACTIONS (one pass over the pool, per event not per frame) ---
            for (int i = 0; i < pool.Length; i++)
            {
                Creature c = pool[i];
                if (!c.Active) continue;
                switch (c.Type)
                {
                    case CreatureType.Bird:
                        if (c.State == BirdPerched && c.TakeoffDelay <= 0f && DistSq(c.Position, at) < birdR2)
                            StartTakeOff(c, sunlight <= GameConfig.Fauna.BirdDuskSunlight);
                        break;
                    case CreatureType.Rabbit:
                        if (c.State != RabbitFlee && c.State != RabbitLeave && DistSq(c.Position, at) < rabbitR2)
                            StartRabbitFlee(c, at.X);
                        break;
                    case CreatureType.Bat:
                        if (c.State == BatHanging && DistSq(c.Position, at) < batR2)
                            WakeBat(c);
                        break;
                }
            }

            // --- FLUSHED CRITTERS ---
            if (blockId == BlockID.Dirt || blockId == BlockID.Grass)
            {
                if (Rand() < GameConfig.Fauna.WormChance) SpawnWorm(at);
            }
            else if (blockId == BlockID.TallGrass)
            {
                if (Rand() < GameConfig.Fauna.GrasshopperBreakChance) SpawnGrasshopper(at, playerCenter.X);
            }
            else if (blockId == BlockID.Leaves)
            {
                if (sunlight >= GameConfig.Fauna.ButterflyMinSunlight && Rand() < GameConfig.Fauna.LeafButterflyChance)
                    SpawnDisturbedButterfly(x, y);
            }
        }

        /// <summary>Removes every creature and sky flock (world unload / new world).</summary>
        public void Clear()
        {
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i].Reset();
                pool[i].Index = i;
            }
            for (int t = 0; t < TypeCount; t++) countByType[t] = 0;
            activeCount = 0;
            glowCount = 0;
            spawnTimer = 0f;
            prevFeetTile = new Point(-1, -1);
            ClearSky();
        }

        // --- POOL ---

        /// <summary>Claims a free slot for a creature of the given type, or returns null when the pool is full.</summary>
        private Creature Allocate(CreatureType type)
        {
            if (activeCount >= pool.Length) return null;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i].Active) continue;
                Creature c = pool[i];
                c.Reset();
                c.Index = i;
                c.Active = true;
                c.Type = type;
                activeCount++;
                countByType[(int)type]++;
                return c;
            }
            return null;
        }

        private void Remove(Creature c)
        {
            if (!c.Active) return;
            c.Active = false;
            activeCount--;
            countByType[(int)c.Type]--;
        }

        /// <summary>Starts the fade-out; the creature is removed when Fade reaches 0.</summary>
        private void StartDying(Creature c)
        {
            c.Dying = true;
        }

        private int CountOf(CreatureType type)
        {
            return countByType[(int)type];
        }

        private int ReactiveCount
        {
            get { return countByType[(int)CreatureType.Grasshopper] + countByType[(int)CreatureType.Worm]; }
        }

        // --- SPAWN SCHEDULER ---

        /// <summary>
        /// One bounded spawn attempt per SpawnInterval, round-robin over the types that are currently
        /// eligible (time of day, caps, player location). Each attempt reads at most ~150 tiles.
        /// </summary>
        private void UpdateSpawning()
        {
            spawnTimer += dt;
            if (spawnTimer < GameConfig.Fauna.SpawnInterval) return;
            spawnTimer -= GameConfig.Fauna.SpawnInterval;
            if (spawnTimer > GameConfig.Fauna.SpawnInterval) spawnTimer = 0f;   // never burst after a hitch
            if (activeCount >= pool.Length) return;

            for (int k = 0; k < SpawnSlots; k++)
            {
                int slot = (spawnSlot + k) % SpawnSlots;
                bool attempted = false;
                switch (slot)
                {
                    case 0:
                        if (sunlight >= GameConfig.Fauna.ButterflyMinSunlight && CountOf(CreatureType.Butterfly) < GameConfig.Fauna.MaxButterflies)
                        { TrySpawnButterflies(); attempted = true; }
                        break;
                    case 1:
                        if (sunlight <= GameConfig.Fauna.FireflyMaxSunlight && CountOf(CreatureType.Firefly) < GameConfig.Fauna.MaxFireflies)
                        { TrySpawnFireflies(); attempted = true; }
                        break;
                    case 2:
                        if (sunlight >= GameConfig.Fauna.BirdMinSunlight && CountOf(CreatureType.Bird) < GameConfig.Fauna.MaxBirds)
                        { TrySpawnBirds(); attempted = true; }
                        break;
                    case 3:
                        if (sunlight >= GameConfig.Fauna.RabbitMinSunlight && CountOf(CreatureType.Rabbit) < GameConfig.Fauna.MaxRabbits)
                        { TrySpawnRabbits(); attempted = true; }
                        break;
                    case 4:
                        if (CountOf(CreatureType.Bat) < GameConfig.Fauna.MaxBats)
                        { TrySpawnBats(); attempted = true; }
                        break;
                }
                if (attempted)
                {
                    spawnSlot = (slot + 1) % SpawnSlots;
                    return;
                }
            }
        }

        /// <summary>Walking into a tall-grass tile can flush a grasshopper or a puff of gnats.</summary>
        private void UpdateGrassWalk()
        {
            Point feet = new Point(TileOf(playerBounds.Center.X), TileOf(playerBounds.Bottom - 1));
            if (feet == prevFeetTile) return;
            prevFeetTile = feet;
            if (world.GetTile(feet.X, feet.Y) != BlockID.TallGrass) return;

            Vector2 at = new Vector2(feet.X * tileSize + tileSize / 2f, feet.Y * tileSize + tileSize / 2f);
            if (particles != null && Rand() < GameConfig.Fauna.GrassWalkGnatChance)
            {
                int n = 1 + rng.Next(2);
                for (int i = 0; i < n; i++)
                    particles.Spawn(at + new Vector2(Rand(-4f, 4f), Rand(-2f, 2f)),
                        new Vector2(Rand(-20f, 20f), -30f), 0.8f, new Color(40, 40, 40), 1f, 0f, 0.5f, false);
            }
            if (Rand() < GameConfig.Fauna.GrassWalkHopperChance)
                SpawnGrasshopper(at, playerCenter.X);
        }

        // --- RANDOM HELPERS ---

        private float Rand()
        {
            return (float)rng.NextDouble();
        }

        private float Rand(float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }

        private int RandSign()
        {
            return rng.Next(2) == 0 ? -1 : 1;
        }

        // --- GEOMETRY / WORLD HELPERS ---

        private int TileOf(float px)
        {
            return (int)Math.Floor(px / tileSize);
        }

        private bool IsSolidAtPx(float x, float y)
        {
            return world.IsTileSolidAt(TileOf(x), TileOf(y));
        }

        /// <summary>Light of the tile under a world position as 0..1 (creatures self-tint with this).</summary>
        private float LightAt(Vector2 pos)
        {
            return world.GetLight(TileOf(pos.X), TileOf(pos.Y)) / 15f;
        }

        private static float DistSq(Vector2 a, Vector2 b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }

        /// <summary>Unit vector pointing from threat to pos (defaults to +X when they coincide).</summary>
        private static Vector2 AwayFrom(Vector2 pos, Vector2 threat)
        {
            Vector2 d = pos - threat;
            if (d.LengthSquared() < 0.0001f) return Vector2.UnitX;
            d.Normalize();
            return d;
        }

        private bool InView(Vector2 p, float margin)
        {
            return Math.Abs(p.X - camX) < halfViewW + margin && Math.Abs(p.Y - camY) < halfViewH + margin;
        }

        /// <summary>Random tile column anywhere inside the activity band, clamped to the playable world.</summary>
        private int RandomBandColumn()
        {
            float x = camX + Rand(-1f, 1f) * bandHalfW;
            return ClampColumn(TileOf(x));
        }

        /// <summary>Random tile column inside the band but outside the view rect (either side).</summary>
        private int RandomOffscreenBandColumn()
        {
            float minOff = halfViewW + GameConfig.Fauna.OffscreenSpawnMarginPx;
            float maxOff = bandHalfW;
            if (maxOff <= minOff) maxOff = minOff + tileSize;
            float x = camX + RandSign() * Rand(minOff, maxOff);
            return ClampColumn(TileOf(x));
        }

        private int ClampColumn(int tx)
        {
            if (tx < 2) tx = 2;
            if (tx > world.Width - 3) tx = world.Width - 3;
            return tx;
        }

        /// <summary>
        /// Sky-open ground row of a column via the world's surface cache (no scan). Fails for columns
        /// whose ground line is roofed over (the cache only ever holds the topmost solid, so this is
        /// mostly a guard against player-built bridges high in the air).
        /// </summary>
        private bool FindSurface(int tx, out int surfaceY)
        {
            surfaceY = world.GetSurfaceHeight(tx);
            if (tx < 1 || tx >= world.Width - 1) return false;
            if (surfaceY < 2 || surfaceY >= world.Height - 2) return false;
            if (world.GetLight(tx, surfaceY - 1) < sunlight) return false;
            return true;
        }

        /// <summary>Topmost Leaves tile with Air above in a column (scans the 20 rows over the ground line).</summary>
        private bool FindCanopyPerch(int tx, out Point perch)
        {
            perch = Point.Zero;
            if (tx < 1 || tx >= world.Width - 1) return false;
            int surf = world.GetSurfaceHeight(tx);
            int top = surf - 20;
            if (top < 1) top = 1;
            for (int y = top; y < surf; y++)
            {
                if (world.GetTile(tx, y) == BlockID.Leaves && world.GetTile(tx, y - 1) == BlockID.Air)
                {
                    perch = new Point(tx, y);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Cheap canopy-top search close to a known perch row (same tree, neighbouring column).</summary>
        private bool FindCanopyPerchNear(int tx, int refY, out Point perch)
        {
            perch = Point.Zero;
            if (tx < 1 || tx >= world.Width - 1) return false;
            for (int y = refY - 4; y <= refY + 4; y++)
            {
                if (y < 1) continue;
                if (world.GetTile(tx, y) == BlockID.Leaves && world.GetTile(tx, y - 1) == BlockID.Air)
                {
                    perch = new Point(tx, y);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Axis-separated ground physics shared by rabbits, grasshoppers and worms (same scheme as
        /// Player.Update). The hitbox is (Position.X + offX, Position.Y + offY, w, h). Sets Grounded
        /// and BlockedX; a wall zeroes Velocity.X, a floor/ceiling zeroes Velocity.Y.
        /// </summary>
        private void MoveGround(Creature c, int offX, int offY, int w, int h, float maxFall)
        {
            c.BlockedX = false;

            // Horizontal
            c.Position.X += c.Velocity.X * dt;
            Rectangle hb = new Rectangle((int)Math.Floor(c.Position.X) + offX, (int)Math.Floor(c.Position.Y) + offY, w, h);
            if (world.CheckCollision(hb))
            {
                if (c.Velocity.X > 0f)
                {
                    int rightTile = (int)Math.Floor((float)hb.Right / tileSize);
                    c.Position.X = rightTile * tileSize - w - offX;
                }
                else if (c.Velocity.X < 0f)
                {
                    int leftTile = (int)Math.Floor((float)hb.Left / tileSize);
                    c.Position.X = leftTile * tileSize + tileSize - offX;
                }
                c.Velocity.X = 0f;
                c.BlockedX = true;
            }

            // Vertical
            c.Velocity.Y += GameConfig.Fauna.GroundGravity * dt;
            if (c.Velocity.Y > maxFall) c.Velocity.Y = maxFall;
            c.Position.Y += c.Velocity.Y * dt;
            hb = new Rectangle((int)Math.Floor(c.Position.X) + offX, (int)Math.Floor(c.Position.Y) + offY, w, h);
            c.Grounded = false;
            if (world.CheckCollision(hb))
            {
                if (c.Velocity.Y > 0f)
                {
                    int bottomTile = (int)Math.Floor((float)hb.Bottom / tileSize);
                    c.Position.Y = bottomTile * tileSize - h - offY;
                    c.Grounded = true;
                }
                else if (c.Velocity.Y < 0f)
                {
                    int topTile = (int)Math.Floor((float)hb.Top / tileSize);
                    c.Position.Y = topTile * tileSize + tileSize - offY;
                }
                c.Velocity.Y = 0f;
            }

            // Keep inside the bedrock border
            c.Position.X = MathHelper.Clamp(c.Position.X, tileSize - offX, (world.Width - 2) * tileSize - w - offX);
        }

        /// <summary>Velocity = Lerp(Velocity, (target - pos) * gain, lerpRate * dt), clamped to maxSpeed.</summary>
        private void SteerTo(Creature c, Vector2 target, float gain, float lerpRate, float maxSpeed)
        {
            Vector2 desired = (target - c.Position) * gain;
            float t = lerpRate * dt;
            if (t > 1f) t = 1f;
            c.Velocity = Vector2.Lerp(c.Velocity, desired, t);
            float len2 = c.Velocity.LengthSquared();
            if (len2 > maxSpeed * maxSpeed)
                c.Velocity *= maxSpeed / (float)Math.Sqrt(len2);
        }
    }
}
