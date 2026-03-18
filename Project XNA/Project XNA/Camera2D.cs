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
    }
}
