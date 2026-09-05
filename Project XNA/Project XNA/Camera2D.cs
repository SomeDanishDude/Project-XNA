using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Project_XNA
{
    public class Camera2D
    {
        public Vector2 Position { get; set; }
        public float Zoom { get; set; }
        public float Rotation { get; set; }

        public Camera2D()
        {
            Position = Vector2.Zero;
            Zoom = 1.0f;
            Rotation = 0.0f;
        }

        public Matrix GetViewMatrix(Viewport viewport)
        {
            // Floor the translation components to prevent sub-pixel texture jittering
            return Matrix.CreateTranslation(new Vector3(-(int)Math.Floor(Position.X), -(int)Math.Floor(Position.Y), 0)) *
                   Matrix.CreateRotationZ(Rotation) *
                   Matrix.CreateScale(new Vector3(Zoom, Zoom, 1)) *
                   Matrix.CreateTranslation(new Vector3(viewport.Width * 0.5f, viewport.Height * 0.5f, 0));
        }

        public Vector2 ScreenToWorld(Vector2 screenPosition, Viewport viewport)
        {
            return Vector2.Transform(screenPosition, Matrix.Invert(GetViewMatrix(viewport)));
        }

        /// <summary>Half extents of the visible world area in pixels (viewport / 2 / zoom).</summary>
        public Vector2 GetHalfViewSize(Viewport viewport)
        {
            return new Vector2((viewport.Width / 2f) / Zoom, (viewport.Height / 2f) / Zoom);
        }

        /// <summary>
        /// Tile range currently on screen (with a one-tile margin), clamped to the world.
        /// Exclusive upper bounds: iterate x in [startX, endX) and y in [startY, endY).
        /// </summary>
        public void GetVisibleTileBounds(Viewport viewport, int tileSize, int worldWidth, int worldHeight,
            out int startX, out int startY, out int endX, out int endY)
        {
            float halfViewW = (viewport.Width / 2f) / Zoom;
            float halfViewH = (viewport.Height / 2f) / Zoom;
            startX = Math.Max(0, (int)Math.Floor((Position.X - halfViewW) / tileSize) - 1);
            endX = Math.Min(worldWidth, (int)Math.Floor((Position.X + halfViewW) / tileSize) + 2);
            startY = Math.Max(0, (int)Math.Floor((Position.Y - halfViewH) / tileSize) - 1);
            endY = Math.Min(worldHeight, (int)Math.Floor((Position.Y + halfViewH) / tileSize) + 2);
        }
    }
}
