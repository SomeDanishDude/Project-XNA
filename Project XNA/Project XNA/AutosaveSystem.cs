using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    /// <summary>
    /// Saves the world every few minutes without stalling the game loop. The game thread serializes the world into a
    /// byte buffer (a frame or two for the largest world), and a worker thread compresses that buffer and swaps it
    /// onto the disk (the slow, unpredictable part). Also owns the small "GAME SAVED" / "AUTOSAVE FAILED" notice
    /// under the clock.
    /// </summary>
    public class AutosaveSystem
    {
        private float timer;

        // --- WORKER ---
        // The buffer is handed over before Start and the error is read after Join, so the two threads never
        // touch these fields at the same time and no lock is needed.
        private Thread worker;
        private byte[] pendingPayload;
        private Exception workerError;

        // --- NOTICE ---
        private string notice;
        private float noticeTimer;
        private bool noticeIsError;

        /// <summary>Restarts the interval (a new or freshly loaded world).</summary>
        public void Reset()
        {
            timer = 0f;
        }

        // --- UPDATE ---

        /// <summary>Call once per frame while playing: counts play time and starts an autosave when the interval is up.</summary>
        public void Update(float dt, World world, int worldSeed, Player player, Inventory inventory,
            DayNightCycle dayNight, TreeSystem trees, List<ItemEntity> itemEntities)
        {
            if (noticeTimer > 0f) noticeTimer -= dt;

            // Result of the write that was running
            if (worker != null && worker.Join(0))
            {
                worker = null;
                if (workerError == null)
                    ShowNotice("GAME SAVED", false);
                else
                    ReportFailure(workerError);
            }

            timer += dt;
            if (timer < GameConfig.Saving.AutosaveIntervalSeconds || worker != null) return;
            timer = 0f;

            try
            {
                pendingPayload = SaveManager.Serialize(world, worldSeed, player, inventory, dayNight, trees, itemEntities);
                workerError = null;

                Thread thread = new Thread(new ThreadStart(WritePending));
                thread.Name = "Autosave";
                thread.IsBackground = false;   // the process stays alive until the file is complete
                thread.Start();
                worker = thread;
            }
            catch (Exception e)
            {
                pendingPayload = null;
                ReportFailure(e);
            }
        }

        private void WritePending()
        {
            try { SaveManager.WriteToDisk(pendingPayload); }
            catch (Exception e) { workerError = e; }
            pendingPayload = null;
        }

        /// <summary>
        /// Blocking save for Save and Quit and for closing the window. Waits for an autosave that is still writing,
        /// then writes the current state. Throws when the disk refuses; the previous save is then still in place.
        /// </summary>
        public void SaveNow(World world, int worldSeed, Player player, Inventory inventory,
            DayNightCycle dayNight, TreeSystem trees, List<ItemEntity> itemEntities)
        {
            if (worker != null)
            {
                worker.Join();
                worker = null;   // its result no longer matters: a newer save follows
            }

            SaveManager.Save(world, worldSeed, player, inventory, dayNight, trees, itemEntities);
            timer = 0f;
        }

        // --- NOTICE ---

        /// <summary>Shows one line under the clock for a few seconds. Errors stay longer and are tinted.</summary>
        public void ShowNotice(string text, bool isError)
        {
            notice = text;
            noticeIsError = isError;
            noticeTimer = isError ? GameConfig.Saving.ErrorNoticeSeconds : GameConfig.Saving.NoticeSeconds;
        }

        private void ReportFailure(Exception e)
        {
            System.Diagnostics.Trace.WriteLine("Autosave failed: " + e);
            ShowNotice("AUTOSAVE FAILED", true);
        }

        /// <summary>Draws the notice right-aligned under the clock. Call inside the HUD SpriteBatch block (screen space).</summary>
        public void DrawNotice(SpriteBatch sb, Texture2D pixel, int vpW)
        {
            if (notice == null || noticeTimer <= 0f) return;

            float alpha = MathHelper.Clamp(noticeTimer / GameConfig.Saving.NoticeFadeSeconds, 0f, 1f);
            int scale = PixelFont.MeasureText(notice, 2) <= vpW - 20 ? 2 : 1;
            int textW = PixelFont.MeasureText(notice, scale);
            int x = vpW - textW - 10;
            int y = GameConfig.Saving.NoticeY;

            sb.Draw(pixel, new Rectangle(x - 4, y - 4, textW + 8, PixelFont.CharH * scale + 8), new Color(0, 0, 0, 120) * alpha);
            Color textColor = noticeIsError ? new Color(255, 190, 90) : Color.White;
            PixelFont.DrawText(sb, pixel, notice, x, y, scale, textColor * alpha, Color.Black * alpha);
        }
    }
}
