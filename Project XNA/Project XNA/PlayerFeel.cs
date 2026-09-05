using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    /// <summary>
    /// The "feel" layer: detects player events (landed, stepped, hit, broke, placed, chopped, collected)
    /// and turns them into short-lived state the renderers read (squash, blink, tile punch, place pop-in,
    /// grass bend) plus particles and camera dip/trauma. Holds no world data; everything here is
    /// transient and never saved. All per-frame work is constant-time.
    /// </summary>
    public class PlayerFeel
    {
        // --- RENDERER-FACING STATE ---
        public Point HitTile; public float HitTimer; public Point HitDir;      // tile punch/flash (renderer reads)
        public Point PlaceTile; public float PlaceTimer;                        // place pop-in (renderer reads)
        public Vector2 MouseWorld; public bool AimActive; public Vector2 AimDir; public float SwingT;
        public bool Blinking; public float SquashTimer; public int SquashPx; public float IdleSeconds; public float PickupFlash;

        /// <summary>Vertical speed (px/frame) of the most recent landing, for debugging/tuning.</summary>
        public float LandingSpeed;

        /// <summary>
        /// Stable "feet on the floor" flag. Player.IsGrounded is only true one frame in three while standing
        /// (integer snap + truncation), so Update probes one pixel under the feet when the player is not
        /// moving up or falling faster than a few gravity steps. Renderers read this instead of Player.IsGrounded.
        /// </summary>
        public bool Grounded;

        /// <summary>True once SetAim has been called since the last Reset (MouseWorld is meaningful).</summary>
        public bool HasMouse;

        // --- PRIVATE STATE ---
        private Random rng;
        private bool prevGrounded = true;
        private float prevVelY;
        private Vector2 lastPlayerCenter;

        private float nextBlink;          // countdown to the next blink
        private float blinkTimer;         // remaining time of the current blink
        private float secondBlinkIn;      // >0: a follow-up blink is queued this many seconds away

        private int prevStepSign;         // sign of sin(WalkAnimTimer) last frame (foot plant detection)
        private bool skipNextStep;        // halves footstep rate on wood / platforms

        private float aimLinger;          // keeps the arm raised briefly after the button is released
        private bool aimHeld;

        // Grass rustle: a tiny ring of disturbed flora tiles (see GetGrassBend).
        private struct GrassDisturb
        {
            public int X, Y;
            public float Age, Dir, Strength;
            public bool Active;
        }
        private GrassDisturb[] grass = new GrassDisturb[GameConfig.Feel.GrassSlots];

        public PlayerFeel(int seed)
        {
            rng = new Random(seed ^ 0x5EED);
            Reset();
        }

        // --- PER FRAME ---

        /// <summary>
        /// Landing detection, blink schedule, squash timers, footstep/landing dust, grass disturbance under
        /// the feet. Call right after playerRenderer.UpdateAnimation. cam / particles may be null.
        /// </summary>
        public void Update(Player player, PlayerRenderer pr, World world, ParticleSystem particles, CameraController cam, float dt)
        {
            Rectangle b = player.Bounds;
            Vector2 center = new Vector2(b.Center.X, b.Center.Y);
            lastPlayerCenter = center;
            float vx = player.Velocity.X;
            float speed = Math.Abs(vx);
            bool grounded = ProbeGrounded(player, world);
            Grounded = grounded;

            // --- TIMERS ---
            if (HitTimer > 0f) HitTimer -= dt;
            if (PlaceTimer > 0f) PlaceTimer -= dt;
            if (PickupFlash > 0f) PickupFlash -= dt;
            if (SquashTimer > 0f) SquashTimer -= dt;

            // --- LANDING ---
            if (grounded && !prevGrounded)
            {
                // Player.Update adds gravity before the collision that zeroes Velocity.Y, so the impact speed
                // is last frame's velocity plus one gravity step.
                LandingSpeed = prevVelY + player.Gravity;
                OnLanded(player, world, particles, cam, LandingSpeed);
            }

            // --- IDLE CLOCK ---
            if (grounded && speed < 0.1f) IdleSeconds += dt;
            else IdleSeconds = 0f;

            // --- BLINK ---
            if (blinkTimer > 0f)
            {
                blinkTimer -= dt;
                Blinking = blinkTimer > 0f;
            }
            else
            {
                Blinking = false;
                if (secondBlinkIn > 0f)
                {
                    secondBlinkIn -= dt;
                    if (secondBlinkIn <= 0f && grounded) blinkTimer = GameConfig.Feel.BlinkDuration;
                }
                else
                {
                    nextBlink -= dt;
                    if (nextBlink <= 0f)
                    {
                        if (grounded)   // never blink while airborne; retry next frame
                        {
                            blinkTimer = GameConfig.Feel.BlinkDuration;
                            nextBlink = GameConfig.Feel.BlinkMin + (float)rng.NextDouble() * GameConfig.Feel.BlinkRange;
                            if (rng.NextDouble() < GameConfig.Feel.DoubleBlinkChance)
                                secondBlinkIn = GameConfig.Feel.DoubleBlinkDelay;
                        }
                    }
                }
            }

            // --- FACE THE CURSOR WHILE IDLE ---
            if (!AimActive && HasMouse && IdleSeconds >= GameConfig.Feel.IdleFaceMouseDelay)
            {
                bool mouseRight = MouseWorld.X > center.X;
                if (mouseRight != player.FacingRight && Math.Abs(MouseWorld.X - center.X) > 6f)
                    player.FacingRight = mouseRight;
            }

            // --- AIM LINGER (arm stays up briefly after the button is released) ---
            if (!aimHeld && aimLinger > 0f)
            {
                aimLinger -= dt;
                if (aimLinger <= 0f) AimActive = false;
            }

            // --- FOOTSTEPS ---
            if (grounded && speed > GameConfig.Feel.FootstepMinSpeed && pr != null)
            {
                int stepSign = Math.Sign(Math.Sin(pr.WalkAnimTimer));
                if (stepSign != 0 && prevStepSign != 0 && stepSign != prevStepSign)
                    OnFootPlant(player, world, particles);
                if (stepSign != 0) prevStepSign = stepSign;
            }
            else prevStepSign = 0;

            // --- GRASS UNDER THE FEET ---
            if (world != null)
            {
                int ts = world.TileSize;
                int footRow = (b.Bottom - 1) / ts;
                int tx0 = b.Left / ts;
                int tx1 = (b.Right - 1) / ts;
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    if (!IsBendable(world.GetTile(tx, footRow))) continue;
                    float tileCenterX = tx * ts + ts * 0.5f;
                    float dir = speed > 0.2f ? Math.Sign(vx) : (tileCenterX > center.X ? 1f : -1f);
                    float strength = GameConfig.Feel.GrassBaseStrength + Math.Min(0.4f, speed * GameConfig.Feel.GrassSpeedStrength);
                    DisturbGrass(tx, footRow, dir, strength);
                }
            }

            // Age the disturbances (a settled entry frees its slot).
            float maxAge = 1f / GameConfig.Feel.GrassSettleRate;
            for (int i = 0; i < grass.Length; i++)
            {
                if (!grass[i].Active) continue;
                grass[i].Age += dt;
                if (grass[i].Age >= maxAge) grass[i].Active = false;
            }

            prevGrounded = grounded;
            prevVelY = player.Velocity.Y;
        }

        /// <summary>
        /// Player.IsGrounded is true only on the frame the snapped position actually overlaps the floor. When the
        /// player is not rising and is moving no faster than three gravity steps, a 1 px probe under the feet
        /// (two tile lookups) settles the question. A jump reads as airborne immediately (Velocity.Y below 0).
        /// </summary>
        private static bool ProbeGrounded(Player player, World world)
        {
            bool grounded = player.IsGrounded;
            if (!grounded && world != null && player.Velocity.Y >= 0f && player.Velocity.Y <= player.Gravity * 3f + 0.01f)
            {
                Rectangle b = player.Bounds;
                grounded = world.CheckCollision(new Rectangle(b.X, b.Bottom, b.Width, 1));
            }
            return grounded;
        }

        // --- LANDING / FOOTSTEP INTERNALS ---

        private void OnLanded(Player player, World world, ParticleSystem particles, CameraController cam, float landSpeed)
        {
            if (landSpeed < GameConfig.Feel.LandingDustMinSpeed) return;

            // Squash
            if (landSpeed >= GameConfig.Feel.SquashHeavySpeed) { SquashTimer = GameConfig.Feel.SquashHeavyTime; SquashPx = 2; }
            else { SquashTimer = GameConfig.Feel.SquashLightTime; SquashPx = 1; }

            // Camera
            if (cam != null)
            {
                if (landSpeed >= GameConfig.Feel.DipMinSpeed)
                    cam.AddDip(Math.Min(GameConfig.Feel.DipMaxPx, (landSpeed - 3f) * 1.2f));
                if (landSpeed >= GameConfig.Feel.TraumaLandHardSpeed) cam.AddTrauma(GameConfig.Feel.TraumaLandHard);
                else if (landSpeed >= GameConfig.Feel.TraumaLandHeavySpeed) cam.AddTrauma(GameConfig.Feel.TraumaLandHeavy);
            }

            Rectangle b = player.Bounds;
            Vector2 center = new Vector2(b.Center.X, b.Center.Y);

            // Landing dust: a low puff that spreads both ways and drifts with the wind.
            if (particles != null && world != null)
            {
                int ts = world.TileSize;
                int groundTile = GroundTileUnder(world, b);
                bool grassy = IsGrassyGround(world, b.Center.X / ts, b.Bottom / ts, groundTile);
                Color dust = DustColor(groundTile);
                Color green = new Color(110, 190, 90);
                int count = (int)MathHelper.Clamp((int)(landSpeed * 1.5f), GameConfig.Feel.LandingDustMin, GameConfig.Feel.LandingDustMax);
                for (int i = 0; i < count; i++)
                {
                    float side = (i & 1) == 0 ? -1f : 1f;
                    Vector2 pos = new Vector2(b.Left + (float)rng.NextDouble() * b.Width, b.Bottom - 1);
                    Vector2 vel = new Vector2(side * Rand(15f, 50f), -Rand(8f, 28f));
                    Color c = (grassy && rng.NextDouble() < 0.4) ? ParticleSystem.Vary(green, rng, 12) : ParticleSystem.Vary(dust, rng, 10);
                    particles.Spawn(pos, vel, Rand(0.3f, 0.55f), c, rng.Next(1, 3), 1f, 1f, false);
                }
            }

            // Grass splashes radially outward from the impact (feet row and the row below).
            if (world != null)
            {
                int ts = world.TileSize;
                int cx = b.Center.X / ts;
                int footRow = (b.Bottom - 1) / ts;
                float strength = Math.Min(1f, landSpeed / 6f);
                for (int row = footRow; row <= footRow + 1; row++)
                {
                    for (int tx = cx - 2; tx <= cx + 2; tx++)
                    {
                        if (!IsBendable(world.GetTile(tx, row))) continue;
                        float tileCenterX = tx * ts + ts * 0.5f;
                        float dir = tileCenterX >= center.X ? 1f : -1f;
                        DisturbGrass(tx, row, dir, strength);
                    }
                }
            }
        }

        private void OnFootPlant(Player player, World world, ParticleSystem particles)
        {
            if (particles == null || world == null) return;
            Rectangle b = player.Bounds;
            int groundTile = GroundTileUnder(world, b);

            // Hard floors do not puff; wood and platforms puff half as often.
            if (groundTile == BlockID.Stone || groundTile == BlockID.Copper || groundTile == BlockID.Iron) return;
            if (groundTile == BlockID.Wood || groundTile == BlockID.Platform || groundTile == BlockID.Workbench)
            {
                skipNextStep = !skipNextStep;
                if (skipNextStep) return;
            }

            float facing = player.FacingRight ? 1f : -1f;
            Vector2 pos = new Vector2(player.FacingRight ? b.Left + 1 : b.Right - 2, b.Bottom - 1);
            Color dust = DustColor(groundTile) * GameConfig.Feel.FootstepDustAlpha;
            int count = 1 + rng.Next(2);
            for (int i = 0; i < count; i++)
            {
                Vector2 vel = new Vector2(-facing * Rand(8f, 22f), -Rand(6f, 16f));
                particles.Spawn(pos + new Vector2(rng.Next(0, 2), 0f), vel, Rand(0.25f, 0.4f), dust, 1f, 1f, 1f, false);
            }
        }

        // --- AIM ---

        /// <summary>
        /// Raw aim inputs; decides AimActive itself and turns the player toward the target when mining.
        /// Call every frame (after the interaction block) even when the mouse is not held.
        /// </summary>
        public void SetAim(Vector2 mouseWorld, bool mouseHeldOnBlock, float cooldownRemaining, float cooldownMax, Player player)
        {
            MouseWorld = mouseWorld;
            HasMouse = true;
            Vector2 center = new Vector2(player.Bounds.Center.X, player.Bounds.Center.Y);
            Vector2 d = mouseWorld - center;
            if (d.LengthSquared() > 0.0001f)
            {
                d.Normalize();
                if (mouseHeldOnBlock || AimActive) AimDir = d;
            }
            else if (AimDir == Vector2.Zero) AimDir = new Vector2(player.FacingRight ? 1f : -1f, 0f);

            aimHeld = mouseHeldOnBlock;
            if (mouseHeldOnBlock)
            {
                AimActive = true;
                aimLinger = GameConfig.Feel.AimLinger;
                float t = cooldownMax > 0.0001f ? cooldownRemaining / cooldownMax : 0f;
                SwingT = 1f - MathHelper.Clamp(t, 0f, 1f);
                player.FacingRight = AimDir.X >= 0f;
            }
            else if (AimActive)
            {
                SwingT = 1f;   // arm rests at the end of the stroke while lingering
            }
        }

        // --- BLOCK EVENTS ---

        /// <summary>Every successful DamageTile: chips fly off the face nearest the player, the tile jolts and flashes.</summary>
        public void OnBlockHit(int x, int y, int blockId, Vector2 playerCenter, ParticleSystem particles, World world)
        {
            int ts = world != null ? world.TileSize : GameConfig.Display.TileSize;
            float tileCx = x * ts + ts * 0.5f;
            float tileCy = y * ts + ts * 0.5f;
            float dx = playerCenter.X - tileCx;
            float dy = playerCenter.Y - tileCy;

            // Punch direction: away from the player (dominant axis always set, the other only when clearly offset).
            bool horizontal = Math.Abs(dx) >= Math.Abs(dy);
            int px = dx == 0f ? 0 : -Math.Sign(dx);
            int py = dy == 0f ? 0 : -Math.Sign(dy);
            if (horizontal && Math.Abs(dy) < ts * 0.75f) py = 0;
            if (!horizontal && Math.Abs(dx) < ts * 0.75f) px = 0;
            HitTile = new Point(x, y);
            HitDir = new Point(px, py);
            HitTimer = GameConfig.Feel.HitFlashTime;

            if (particles == null) return;

            Color baseColor = BlockProperties.GetBlockColor(blockId);
            if (blockId == BlockID.Torch) baseColor = new Color(255, 200, 80);
            bool grassTop = world != null && IsGrassTopped(world, x, y, blockId);
            Color green = new Color(75, 170, 50);

            for (int i = 0; i < GameConfig.Feel.ChipsPerHit; i++)
            {
                Vector2 pos, vel;
                if (horizontal)
                {
                    bool playerLeft = dx < 0f;
                    pos = new Vector2(x * ts + (playerLeft ? 1 : ts - 1), y * ts + Rand(2f, ts - 2f));
                    vel = new Vector2((playerLeft ? -1f : 1f) * Rand(30f, 70f), -Rand(40f, 90f));
                }
                else
                {
                    bool playerAbove = dy < 0f;
                    pos = new Vector2(x * ts + Rand(2f, ts - 2f), y * ts + (playerAbove ? 1 : ts - 1));
                    vel = new Vector2(Rand(-35f, 35f), playerAbove ? -Rand(40f, 90f) : Rand(20f, 60f));
                }
                Color c = (grassTop && i == 0) ? ParticleSystem.Vary(green, rng, 15)
                                                : ParticleSystem.Vary(baseColor, rng, GameConfig.Feel.ChipColorVary);
                particles.Spawn(pos, vel, Rand(0.35f, 0.6f), c, 2f, GameConfig.Feel.DebrisGravity, 0f, true);
            }
        }

        /// <summary>Tile destroyed: heavy debris that bounces and settles, or soft flecks for flora, plus a subliminal shake.</summary>
        public void OnBlockBroken(int x, int y, int blockId, ParticleSystem particles, World world, CameraController cam)
        {
            if (HitTile.X == x && HitTile.Y == y) HitTimer = 0f;
            if (cam != null) cam.AddTrauma(GameConfig.Feel.TraumaBlockBreak);
            if (particles == null) return;

            int ts = world != null ? world.TileSize : GameConfig.Display.TileSize;
            Vector2 center = new Vector2(x * ts + ts * 0.5f, y * ts + ts * 0.5f);
            Color baseColor = BlockProperties.GetBlockColor(blockId);

            bool soft = blockId == BlockID.Leaves || blockId == BlockID.TallGrass || blockId == BlockID.Flower
                     || blockId == BlockID.Acorn || blockId == BlockID.Bush || blockId == BlockID.Reed || blockId == BlockID.Vine;

            if (soft)
            {
                // Green flecks that float down and catch the wind.
                Color fleck = blockId == BlockID.Flower ? new Color(90, 170, 60) : baseColor;
                particles.SpawnBurst(center, ts * 0.4f, GameConfig.Feel.FlecksPerBreak,
                    -25f, 25f, -20f, 15f, 0.8f, 1.4f, 2f, 2f, fleck, 20, GameConfig.Feel.FleckGravity, 1f, false);
                if (blockId == BlockID.Flower)
                    particles.SpawnBurst(center + new Vector2(0f, -4f), 3f, 3,
                        -20f, 20f, -30f, 0f, 0.7f, 1.1f, 1f, 2f, baseColor, 20, GameConfig.Feel.FleckGravity, 1f, false);
                return;
            }

            if (blockId == BlockID.Torch)
            {
                // A torch bursts into embers instead of rubble.
                particles.SpawnBurst(center + new Vector2(0f, -4f), 3f, 8,
                    -40f, 40f, -90f, -20f, 0.4f, 0.8f, 1f, 2f, new Color(255, 190, 60), 30, 4f, 1f, false);
                return;
            }

            // Heavy debris: bounces on the floor (restitution in ParticleSystem) and settles, fading out.
            particles.SpawnBurst(center, ts * 0.45f, GameConfig.Feel.DebrisPerBreak,
                -80f, 80f, -140f, -40f, 0.6f, 1.0f, 2f, 3f, baseColor, GameConfig.Feel.DebrisColorVary,
                GameConfig.Feel.DebrisGravity, 0f, true);

            // A grass-topped block sheds a few green flecks on top of the rubble.
            if (world != null && IsGrassTopped(world, x, y, blockId))
                particles.SpawnBurst(new Vector2(center.X, y * ts + 2f), ts * 0.4f, 4,
                    -40f, 40f, -80f, -30f, 0.5f, 0.9f, 2f, 2f, new Color(75, 170, 50), 15, GameConfig.Feel.DebrisGravity, 0f, true);

            // A soft dust cloud that lingers and drifts.
            Color dust = DustColor(blockId) * 0.7f;
            particles.SpawnBurst(center, ts * 0.3f, 3,
                -15f, 15f, -25f, -5f, 0.5f, 0.8f, 2f, 3f, dust, 0, 0.3f, 1f, false);
        }

        /// <summary>Tile placed: pop-in timer for the renderer and a ring of bright motes.</summary>
        public void OnBlockPlaced(int x, int y, int blockId, ParticleSystem particles)
        {
            PlaceTile = new Point(x, y);
            PlaceTimer = GameConfig.Feel.PlacePopTime;
            if (particles == null) return;

            int ts = GameConfig.Display.TileSize;
            Vector2 center = new Vector2(x * ts + ts * 0.5f, y * ts + ts * 0.5f);
            Color c = Color.Lerp(BlockProperties.GetBlockColor(blockId), Color.White, 0.4f);
            int n = GameConfig.Feel.PlaceRingCount;
            for (int i = 0; i < n; i++)
            {
                float a = MathHelper.TwoPi * i / n + 0.3f;
                Vector2 dir = new Vector2((float)Math.Cos(a), (float)Math.Sin(a));
                particles.Spawn(center + dir * (ts * 0.5f), dir * 25f, 0.25f, c, 1f, 0f, 0f, false);
            }
        }

        /// <summary>
        /// woodTiles = TreeSystem.LastChoppedWood after ChopTree. Chips at every cut, a firm camera shudder and dip,
        /// grass splashing outward around the stump, dust along the ground. Leaf fall is the ecology module's job.
        /// </summary>
        public void OnTreeChopped(int trunkX, int clickY, List<Point> woodTiles, ParticleSystem particles, CameraController cam, World world)
        {
            int woodCount = woodTiles != null ? woodTiles.Count : 0;
            int ts = world != null ? world.TileSize : GameConfig.Display.TileSize;

            if (cam != null)
            {
                cam.AddTrauma(GameConfig.Feel.TraumaTreeBase + GameConfig.Feel.TraumaTreePerWood * woodCount);
                cam.AddDip(GameConfig.Feel.TreeDipPx);
            }

            // Wood chips at every removed trunk tile (capped so a giant tree cannot flood the pool).
            if (particles != null && woodTiles != null)
            {
                Color woodColor = new Color(100, 65, 30);
                int budget = GameConfig.Feel.MaxTreeChips;
                for (int i = 0; i < woodTiles.Count && budget > 0; i++)
                {
                    Point w = woodTiles[i];
                    Vector2 c = new Vector2(w.X * ts + ts * 0.5f, w.Y * ts + ts * 0.5f);
                    int n = Math.Min(GameConfig.Feel.ChipsPerWoodTile, budget);
                    particles.SpawnBurst(c, ts * 0.4f, n, -60f, 60f, -90f, -20f, 0.7f, 1.1f, 2f, 2f,
                        woodColor, 15, GameConfig.Feel.DebrisGravity, 0f, true);
                    budget -= n;
                }
            }

            if (world == null) return;

            // Stump row: the lowest removed trunk tile, or scan down from the click until the tile below is solid.
            int stumpRow = -1;
            if (woodTiles != null && woodTiles.Count > 0)
            {
                stumpRow = woodTiles[0].Y;
                for (int i = 1; i < woodTiles.Count; i++) if (woodTiles[i].Y > stumpRow) stumpRow = woodTiles[i].Y;
            }
            else
            {
                int y = clickY;
                for (int i = 0; i < GameConfig.Feel.TreeStumpScanRows; i++, y++)
                    if (world.IsTileSolidAt(trunkX, y + 1)) { stumpRow = y; break; }
            }
            if (stumpRow < 0) return;

            // The meadow splashes outward as the trunk comes down.
            int r = GameConfig.Feel.TreeGrassSplashRadius;
            for (int tx = trunkX - r; tx <= trunkX + r; tx++)
            {
                if (tx == trunkX) continue;
                if (IsBendable(world.GetTile(tx, stumpRow)))
                    DisturbGrass(tx, stumpRow, tx > trunkX ? 1f : -1f, 1f);
            }

            // Dust along the ground line under the stump.
            if (particles != null)
            {
                int groundTile = world.GetTile(trunkX, stumpRow + 1);
                if (groundTile == BlockID.Air) groundTile = BlockID.Dirt;
                Color dust = DustColor(groundTile);
                float groundY = (stumpRow + 1) * ts - 1;
                for (int i = 0; i < GameConfig.Feel.TreeStumpDust; i++)
                {
                    float side = (i & 1) == 0 ? -1f : 1f;
                    Vector2 pos = new Vector2(trunkX * ts + ts * 0.5f + side * Rand(2f, ts * 1.5f), groundY);
                    Vector2 vel = new Vector2(side * Rand(20f, 60f), -Rand(10f, 30f));
                    particles.Spawn(pos, vel, 0.5f, ParticleSystem.Vary(dust, rng, 10), 2f, 1f, 1f, false);
                }
            }
        }

        /// <summary>Item collected: sparkles at the pickup point, two motes in the item's colour racing to the player, shirt flash.</summary>
        public void OnItemCollected(Vector2 pos, int itemId, ParticleSystem particles)
        {
            PickupFlash = GameConfig.Feel.PickupFlashTime;
            if (particles == null) return;

            Color warm = new Color(255, 240, 150);
            for (int i = 0; i < GameConfig.Feel.PickupSparkles; i++)
            {
                Vector2 vel = new Vector2(Rand(-25f, 25f), -Rand(40f, 70f));
                particles.Spawn(pos, vel, 0.35f, (i & 1) == 0 ? Color.White : warm, 1f, 0f, 0f, false);
            }

            Vector2 toPlayer = lastPlayerCenter - pos;
            if (toPlayer.LengthSquared() > 0.001f) toPlayer.Normalize(); else toPlayer = new Vector2(0f, -1f);
            Color c = BlockProperties.GetBlockColor(itemId);
            for (int i = 0; i < 2; i++)
                particles.Spawn(pos + new Vector2(i * 2f - 1f, 0f), toPlayer * Rand(60f, 90f), 0.2f, c, 2f, 0f, 0f, false);
        }

        // --- GRASS RUSTLE ---

        /// <summary>Horizontal bend in px for a TallGrass/Flower tile disturbed by the player (0 when untouched). Cheap (<=16 compares).</summary>
        public float GetGrassBend(int x, int y)
        {
            for (int i = 0; i < grass.Length; i++)
            {
                if (!grass[i].Active || grass[i].X != x || grass[i].Y != y) continue;
                float age = grass[i].Age;
                float settle = 1f - age * GameConfig.Feel.GrassSettleRate;
                if (settle <= 0f) return 0f;
                // Damped wobble: full bend, back through zero, small overshoot, rest (~0.4 s).
                return grass[i].Dir * grass[i].Strength * GameConfig.Feel.GrassBendPx * settle
                     * (float)Math.Cos(age * GameConfig.Feel.GrassWobbleRate);
            }
            return 0f;
        }

        /// <summary>Registers (or refreshes) a disturbed flora tile. Reusing a live entry keeps blades pushed aside while the player stands in them.</summary>
        public void DisturbGrass(int x, int y, float dir, float strength)
        {
            int free = -1, oldest = 0;
            for (int i = 0; i < grass.Length; i++)
            {
                if (grass[i].Active)
                {
                    if (grass[i].X == x && grass[i].Y == y)
                    {
                        grass[i].Age = 0f;
                        grass[i].Dir = dir;
                        if (strength > grass[i].Strength) grass[i].Strength = strength;
                        return;
                    }
                    if (grass[i].Age > grass[oldest].Age || !grass[oldest].Active) oldest = i;
                }
                else if (free < 0) free = i;
            }
            int slot = free >= 0 ? free : oldest;
            grass[slot].X = x; grass[slot].Y = y;
            grass[slot].Age = 0f; grass[slot].Dir = dir; grass[slot].Strength = strength;
            grass[slot].Active = true;
        }

        // --- RESET ---

        /// <summary>Clears all transient state. Call on world start / load next to particles.Clear().</summary>
        public void Reset()
        {
            HitTimer = 0f; PlaceTimer = 0f; PickupFlash = 0f; SquashTimer = 0f; SquashPx = 0;
            HitTile = new Point(-1, -1); PlaceTile = new Point(-1, -1); HitDir = Point.Zero;
            AimActive = false; aimHeld = false; aimLinger = 0f; SwingT = 1f; AimDir = new Vector2(1f, 0f);
            Blinking = false; blinkTimer = 0f; secondBlinkIn = 0f;
            nextBlink = GameConfig.Feel.BlinkMin + (float)rng.NextDouble() * GameConfig.Feel.BlinkRange;
            IdleSeconds = 0f; LandingSpeed = 0f; Grounded = true;
            HasMouse = false; MouseWorld = Vector2.Zero;
            prevGrounded = true; prevVelY = 0f; prevStepSign = 0; skipNextStep = false;
            for (int i = 0; i < grass.Length; i++) grass[i].Active = false;
        }

        // --- STATIC HELPERS ---

        /// <summary>Soft, slightly washed-out version of a block colour for dust puffs.</summary>
        public static Color DustColor(int blockId)
        {
            if (blockId == BlockID.Air) blockId = BlockID.Dirt;
            return Color.Lerp(BlockProperties.GetBlockColor(blockId), Color.White, 0.35f);
        }

        /// <summary>Flora the player can push aside.</summary>
        public static bool IsBendable(int blockId)
        {
            return blockId == BlockID.TallGrass || blockId == BlockID.Flower;
        }

        /// <summary>Same test WorldRenderer uses for the grass strip: dirt with open air (not a tree) above.</summary>
        public static bool IsGrassTopped(World world, int x, int y, int blockId)
        {
            if (blockId == BlockID.Grass) return true;
            if (blockId != BlockID.Dirt) return false;
            if (y == 0) return true;
            int above = world.GetTile(x, y - 1);
            return !BlockProperties.IsBlockSolid(above) && above != BlockID.Wood && above != BlockID.Leaves;
        }

        // --- PRIVATE HELPERS ---

        private float Rand(float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }

        /// <summary>Block directly under the feet (falls back to whatever solid tile is under either foot, then Dirt).</summary>
        private static int GroundTileUnder(World world, Rectangle b)
        {
            int ts = world.TileSize;
            int row = b.Bottom / ts;
            int t = world.GetTile(b.Center.X / ts, row);
            if (!BlockProperties.IsBlockSolid(t)) t = world.GetTile(b.Left / ts, row);
            if (!BlockProperties.IsBlockSolid(t)) t = world.GetTile((b.Right - 1) / ts, row);
            if (t == BlockID.Air) t = BlockID.Dirt;
            return t;
        }

        private static bool IsGrassyGround(World world, int tx, int groundRow, int groundTile)
        {
            if (groundTile == BlockID.Grass) return true;
            if (groundTile != BlockID.Dirt) return false;
            return !BlockProperties.IsBlockSolid(world.GetTile(tx, groundRow - 1));
        }
    }
}
