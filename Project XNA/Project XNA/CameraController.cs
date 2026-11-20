using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Project_XNA
{
    /// <summary>
    /// Owns the smoothed camera state so Camera2D can stay a dumb view-matrix holder.
    /// Each frame it follows the player with a spring, leads in the direction of travel and toward the
    /// mouse, ignores small vertical hops (dead-zone), dips on hard landings and shakes with "trauma"
    /// (a 0..1 value whose square drives the amplitude, so small hits are subliminal and big ones bite).
    /// All work is constant-time: a handful of lerps and four sines.
    /// </summary>
    public class CameraController
    {
        // --- STATE ---
        private Vector2 basePos;        // smoothed follow position before shake / dip
        private float lookAheadX;       // velocity-driven lead, drifts slowly so key taps do not snap it
        private float trauma;           // 0..1, decays linearly
        private float dipT;             // seconds since the last AddDip
        private float dipAmp;           // px amplitude of the current dip
        private float shakeSeed;        // per-instance phase so two controllers never shake in sync
        private float time;             // local clock for the shake sines
        private bool snapped;           // false until Reset is called: the first Update snaps instead of flying in

        public CameraController()
        {
            shakeSeed = 3.7f;
            snapped = false;
        }

        /// <summary>Current shake intensity (0..1) for debugging/HUD.</summary>
        public float Trauma { get { return trauma; } }

        // --- PER FRAME ---

        /// <summary>
        /// Smooth follow + velocity/mouse look-ahead + vertical dead-zone + landing dip + trauma shake;
        /// clamps to the world. Sets cam.Position. Run after Player.Update and PlayerFeel.Update.
        /// </summary>
        public void Update(Camera2D cam, Player player, MouseState mouse, Viewport viewport, World world, float dt)
        {
            if (dt < 0f) dt = 0f;
            if (dt > 0.1f) dt = 0.1f;
            time += dt;
            if (time > 600f) time -= 600f;   // keep the shake sines precise; trauma is ~always 0 so the phase jump is invisible

            Vector2 target = new Vector2(player.Bounds.Center.X, player.Bounds.Center.Y);
            if (!snapped)
            {
                basePos = target;
                snapped = true;
            }

            float zoom = cam.Zoom;
            if (zoom < 0.01f) zoom = 0.01f;
            float zoomInv = 1f / zoom;

            // Velocity look-ahead: lead the run direction. Scaled by 1/zoom so it reads the same on screen at every zoom.
            float desiredLA = MathHelper.Clamp(player.Velocity.X * GameConfig.Feel.CamLookAheadVel,
                -GameConfig.Feel.CamLookAheadMax, GameConfig.Feel.CamLookAheadMax) * zoomInv;
            lookAheadX = MathHelper.Lerp(lookAheadX, desiredLA, Damp(GameConfig.Feel.CamLookAheadLerp, dt));

            // Mouse look: screen-space offset from the viewport centre (no feedback loop with the camera position).
            float mx = (mouse.X - viewport.Width * 0.5f) * zoomInv * GameConfig.Feel.CamMouseLookFactor;
            float my = (mouse.Y - viewport.Height * 0.5f) * zoomInv * GameConfig.Feel.CamMouseLookFactor;
            mx = MathHelper.Clamp(mx, -GameConfig.Feel.CamMouseLookMaxX, GameConfig.Feel.CamMouseLookMaxX);
            my = MathHelper.Clamp(my, -GameConfig.Feel.CamMouseLookMaxY, GameConfig.Feel.CamMouseLookMaxY);

            // Horizontal: plain spring toward target + leads.
            basePos.X = MathHelper.Lerp(basePos.X, target.X + lookAheadX + mx, Damp(GameConfig.Feel.CamFollowLerpX, dt));

            // Vertical: dead-zone so a normal jump (apex ~50 px) barely moves the view; falls and climbs re-centre smoothly.
            float desiredY = target.Y + my;
            float dy = desiredY - basePos.Y;
            float dead = GameConfig.Feel.CamDeadZoneY;
            if (Math.Abs(dy) > dead)
            {
                float edge = desiredY - Math.Sign(dy) * dead;
                basePos.Y = MathHelper.Lerp(basePos.Y, edge, Damp(GameConfig.Feel.CamFollowLerpY, dt));
            }
            if (IsGroundedStable(player, world))
                basePos.Y = MathHelper.Lerp(basePos.Y, desiredY, Damp(GameConfig.Feel.CamGroundedSettleLerp, dt));

            // Landing dip: damped half-bounce (down, slight up, rest) over ~0.5 s.
            float dipY = 0f;
            if (dipAmp > 0f)
            {
                dipT += dt;
                float env = (float)Math.Exp(-dipT * GameConfig.Feel.CamDipDecay);
                dipY = dipAmp * (float)Math.Sin(dipT * GameConfig.Feel.CamDipFreq) * env;
                if (env < 0.02f) dipAmp = 0f;
            }

            // Trauma shake: two incommensurate sines = cheap smooth noise, amplitude = trauma^2.
            float ox = 0f, oy = 0f;
            if (trauma > 0f)
            {
                trauma -= dt * GameConfig.Feel.CamTraumaDecay;
                if (trauma < 0f) trauma = 0f;
                // Screen-space amplitude (scaled by 1/zoom so it reads the same at every zoom).
                float s = trauma * trauma * GameConfig.Feel.CamMaxShakePx * zoomInv;
                ox = s * (float)Math.Sin(time * GameConfig.Feel.CamShakeFreqX + shakeSeed);
                oy = s * (float)Math.Sin(time * GameConfig.Feel.CamShakeFreqY + shakeSeed * 1.3f);
            }

            // Clamp so the view never leaves the world (midpoint when the world is smaller than the view).
            float halfW = viewport.Width * 0.5f * zoomInv;
            float halfH = viewport.Height * 0.5f * zoomInv;
            if (world != null)
            {
                float worldW = world.Width * world.TileSize;
                float worldH = world.Height * world.TileSize;
                basePos.X = ClampOrCentre(basePos.X, halfW, worldW - halfW);
                basePos.Y = ClampOrCentre(basePos.Y, halfH, worldH - halfH);
            }

            cam.Position = new Vector2(basePos.X + ox, basePos.Y + oy + dipY);
        }

        // --- EVENTS ---

        /// <summary>Starts a landing dip of the given amplitude (px). A bigger pending dip is kept.</summary>
        public void AddDip(float amplitudePx)
        {
            if (amplitudePx <= 0f) return;
            if (dipAmp > 0f && dipT < 0.15f && dipAmp > amplitudePx) return;
            dipAmp = amplitudePx;
            dipT = 0f;
        }

        /// <summary>Adds shake energy (0..1). Stacks and saturates at 1.</summary>
        public void AddTrauma(float amount)
        {
            if (amount <= 0f) return;
            trauma += amount;
            if (trauma > 1f) trauma = 1f;
        }

        /// <summary>Snaps the camera to a world position and clears shake/dip. Call on world start and load.</summary>
        public void Reset(Vector2 worldPos)
        {
            basePos = worldPos;
            lookAheadX = 0f;
            trauma = 0f;
            dipAmp = 0f;
            dipT = 0f;
            snapped = true;
        }

        // --- HELPERS ---

        /// <summary>Frame-rate independent lerp factor: 1 - e^(-rate*dt).</summary>
        private static float Damp(float rate, float dt)
        {
            return 1f - (float)Math.Exp(-rate * dt);
        }

        /// <summary>
        /// Player.IsGrounded flickers (true one frame in three while standing); probe 1 px under the feet when the
        /// player is not rising and not falling fast, so the settle lerp runs continuously on the ground.
        /// </summary>
        private static bool IsGroundedStable(Player player, World world)
        {
            if (player.IsGrounded) return true;
            if (world == null) return false;
            if (player.Velocity.Y < 0f || player.Velocity.Y > player.Gravity * 3f + 0.01f) return false;
            Rectangle b = player.Bounds;
            return world.CheckCollision(new Rectangle(b.X, b.Bottom, b.Width, 1));
        }

        private static float ClampOrCentre(float v, float min, float max)
        {
            if (max < min) return (min + max) * 0.5f;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
