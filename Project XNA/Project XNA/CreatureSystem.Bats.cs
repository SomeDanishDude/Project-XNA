using System;
using Microsoft.Xna.Framework;

namespace Project_XNA
{
    /// <summary>
    /// Cave bats in dark underground air (in practice: the tunnels the player dug). Position is the
    /// body centre. Fields: PerchTile = ceiling tile hung from, Target = roost point, StateTimer =
    /// swoop / flight clock, RetargetTimer = heading timer, AuxTimer = time spent failing to roost,
    /// AnimTimer = wing clock.
    /// </summary>
    public partial class CreatureSystem
    {
        // --- BAT STATES ---
        public const int BatHanging = 0;
        public const int BatSwoop = 1;
        public const int BatWander = 2;
        public const int BatRoostSeek = 3;

        // =========================================================
        //  SPAWNING
        // =========================================================

        /// <summary>Cheap "is the player underground" test: a roof within 20 tiles of the head, or head light below sunlight.</summary>
        private bool IsPlayerUnderground()
        {
            int hx = TileOf(playerCenter.X);
            int hy = TileOf(playerBounds.Top);
            if (world.GetLight(hx, hy) < sunlight) return true;
            for (int k = 1; k <= GameConfig.Fauna.BatUndergroundScan; k++)
                if (world.IsTileSolidAt(hx, hy - k)) return true;
            return false;
        }

        /// <summary>Spawn attempt: 1-3 bats hanging from a dark opaque ceiling with plenty of rock above.</summary>
        private void TrySpawnBats()
        {
            if (!IsPlayerUnderground()) return;

            int tx = RandomBandColumn();
            int ty = camTileY - 30 + rng.Next(61);
            if (ty < 3 || ty >= world.Height - 2) return;
            if (!IsBatCeilingSpot(tx, ty)) return;

            // Night-time surface overhangs also read light 4: demand real rock overhead
            int solidAbove = 0;
            for (int k = 2; k <= 13; k++)
                if (world.IsTileSolidAt(tx, ty - k)) solidAbove++;
            if (solidAbove < 6) return;

            int n = 1 + rng.Next(3);
            SpawnHangingBat(tx, ty - 1);
            int dir = RandSign();
            for (int k = 1; k < n; k++)
            {
                int x = tx + dir * k;
                if (IsBatCeilingSpot(x, ty)) SpawnHangingBat(x, ty - 1);
            }
        }

        /// <summary>Air tile with an opaque solid ceiling directly above and light at most BatMaxRoostLight.</summary>
        private bool IsBatCeilingSpot(int x, int y)
        {
            if (x < 1 || x >= world.Width - 1) return false;
            if (world.GetTile(x, y) != BlockID.Air) return false;
            if (!world.IsTileSolidAt(x, y - 1)) return false;
            if (!world.IsBlockOpaque(world.GetTile(x, y - 1))) return false;
            return world.GetLight(x, y) <= GameConfig.Fauna.BatMaxRoostLight;
        }

        private void SpawnHangingBat(int x, int ceilY)
        {
            if (CountOf(CreatureType.Bat) >= GameConfig.Fauna.MaxBats) return;
            Creature c = Allocate(CreatureType.Bat);
            if (c == null) return;
            c.PerchTile = new Point(x, ceilY);
            c.Position = RoostPoint(x, ceilY);
            c.State = BatHanging;
            c.Fade = 1f;      // spawns in darkness, no pop to hide
            c.FadeInTime = 0.2f;
        }

        /// <summary>Body centre of a bat hanging from the given ceiling tile (body top flush with the tile bottom).</summary>
        private Vector2 RoostPoint(int x, int ceilY)
        {
            return new Vector2(x * tileSize + 8, ceilY * tileSize + tileSize + 2);
        }

        // =========================================================
        //  BEHAVIOUR
        // =========================================================

        private void WakeBat(Creature c)
        {
            c.State = BatSwoop;
            c.StateTimer = GameConfig.Fauna.BatSwoopTime;
            c.Velocity = new Vector2(0f, 30f);
            c.AnimTimer = 0f;
            c.AuxTimer = 0f;
        }

        private void UpdateBat(Creature c)
        {
            switch (c.State)
            {
                case BatHanging:
                    // Ceiling mined away, player close, or a random flutter
                    if (!world.IsTileSolidAt(c.PerchTile.X, c.PerchTile.Y) ||
                        DistSq(c.Position, playerCenter) < GameConfig.Fauna.BatWakeRadius * GameConfig.Fauna.BatWakeRadius ||
                        Rand() < GameConfig.Fauna.BatSpontaneousPerSec * dt)
                        WakeBat(c);
                    return;

                case BatSwoop:
                {
                    // Dive across the player's head to the far side, then wander
                    c.StateTimer -= dt;
                    float side = c.Position.X >= playerCenter.X ? 1f : -1f;
                    Vector2 goal = playerCenter + new Vector2(-side * 24f, -8f);
                    Vector2 to = goal - c.Position;
                    float d = to.Length();
                    if (d > 1f) c.Velocity = to * (GameConfig.Fauna.BatSwoopSpeed / d);
                    BatMove(c);
                    if (c.StateTimer <= 0f || d < 6f)
                    {
                        c.State = BatWander;
                        c.StateTimer = Rand(GameConfig.Fauna.BatFlyMin, GameConfig.Fauna.BatFlyMax) - GameConfig.Fauna.BatSwoopTime;
                        c.RetargetTimer = 0f;
                    }
                    break;
                }

                case BatWander:
                {
                    c.StateTimer -= dt;
                    c.RetargetTimer -= dt;
                    if (c.RetargetTimer <= 0f)
                    {
                        c.RetargetTimer = Rand(0.15f, 0.35f);
                        float ang = (float)Math.Atan2(c.Velocity.Y, c.Velocity.X) + Rand(-1f, 1f) * MathHelper.ToRadians(60f);
                        SetBatHeading(c, ang, Rand(GameConfig.Fauna.BatSpeedMin, GameConfig.Fauna.BatSpeedMax));
                    }

                    // Lookahead: rock ahead -> turn 120-180 degrees
                    float len2 = c.Velocity.LengthSquared();
                    if (len2 > 1f)
                    {
                        Vector2 ahead = c.Position + c.Velocity * (GameConfig.Fauna.BatLookaheadPx / (float)Math.Sqrt(len2));
                        if (IsSolidAtPx(ahead.X, ahead.Y))
                        {
                            float ang = (float)Math.Atan2(c.Velocity.Y, c.Velocity.X) + RandSign() * MathHelper.ToRadians(Rand(120f, 180f));
                            SetBatHeading(c, ang, (float)Math.Sqrt(len2));
                        }
                    }
                    BatMove(c);

                    if (c.StateTimer <= 0f)
                    {
                        if (FindRoost(c)) c.State = BatRoostSeek;
                        else
                        {
                            c.StateTimer = 0.5f;
                            c.AuxTimer += 0.5f;
                            if (c.AuxTimer > GameConfig.Fauna.BatGiveUpTime && !InView(c.Position, 16f)) Remove(c);
                        }
                    }
                    break;
                }

                case BatRoostSeek:
                {
                    if (!world.IsTileSolidAt(c.PerchTile.X, c.PerchTile.Y) || world.IsTileSolidAt(c.PerchTile.X, c.PerchTile.Y + 1))
                    {
                        c.State = BatWander;
                        c.StateTimer = 1.5f;
                        break;
                    }
                    Vector2 to = c.Target - c.Position;
                    float d = to.Length();
                    if (d < 3f)
                    {
                        c.Position = c.Target;
                        c.Velocity = Vector2.Zero;
                        c.State = BatHanging;
                        break;
                    }
                    c.Velocity = to * (GameConfig.Fauna.BatRoostSpeed / d);
                    Vector2 before = c.Position;
                    BatMove(c);
                    if (DistSq(before, c.Position) < 0.0001f)
                    {
                        c.State = BatWander;   // something in the way; try again later
                        c.StateTimer = 1.5f;
                    }
                    break;
                }
            }
            c.AnimTimer += dt;
        }

        private static void SetBatHeading(Creature c, float angle, float speed)
        {
            c.Velocity = new Vector2((float)Math.Cos(angle) * speed, (float)Math.Sin(angle) * speed);
        }

        /// <summary>Moves the bat, reflecting the velocity on whichever axis would enter a solid tile (body half-extents included).</summary>
        private void BatMove(Creature c)
        {
            Vector2 next = c.Position + c.Velocity * dt;
            float ex = c.Velocity.X >= 0f ? 4f : -4f;
            float ey = c.Velocity.Y >= 0f ? 2f : -2f;
            if (IsSolidAtPx(next.X + ex, c.Position.Y))
            {
                c.Velocity.X = -c.Velocity.X;
                next.X = c.Position.X;
            }
            if (IsSolidAtPx(next.X, next.Y + ey))
            {
                c.Velocity.Y = -c.Velocity.Y;
                next.Y = c.Position.Y;
            }
            c.Position = next;
        }

        /// <summary>Scans up to 6 tiles straight up for a solid tile with dark air below; sets PerchTile and Target.</summary>
        private bool FindRoost(Creature c)
        {
            int cx = TileOf(c.Position.X);
            int cy = TileOf(c.Position.Y);
            for (int k = 1; k <= 6; k++)
            {
                int y = cy - k;
                if (y < 1) return false;
                if (world.IsTileSolidAt(cx, y))
                {
                    if (world.GetTile(cx, y + 1) == BlockID.Air && world.GetLight(cx, y + 1) <= GameConfig.Fauna.BatRoostSeekLight)
                    {
                        c.PerchTile = new Point(cx, y);
                        c.Target = RoostPoint(cx, y);
                        return true;
                    }
                    return false;   // first solid above is not usable
                }
            }
            return false;
        }
    }
}
