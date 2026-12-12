using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RedCub.Presentation
{
    // All simultaneous scoring and obstacle impacts share one transparent UI mesh.
    public sealed class BoardImpactGraphic : MaskableGraphic
    {
        private const float Lifetime = .15f;
        private const int Sides = 24;

        private struct Impact
        {
            public Vector2 Center;
            public float Size;
            public Color Color;
            public float Start;
        }

        private readonly List<Impact> bursts = new List<Impact>();
        private float elapsed;

        internal void Burst(Vector2 center, float cellSize, Color tint, float time)
        {
            bursts.Add(new Impact { Center = center, Size = cellSize, Color = tint, Start = time });
            SetVerticesDirty();
        }

        internal void SetTime(float time)
        {
            if (bursts.Count == 0) return;
            elapsed = time;
            for (int i = bursts.Count - 1; i >= 0; i--)
                if (time >= bursts[i].Start + Lifetime) bursts.RemoveAt(i);
            SetVerticesDirty();
        }

        internal void ClearBursts()
        {
            if (bursts.Count == 0) return;
            bursts.Clear();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach (var burst in bursts)
            {
                float t = Mathf.Clamp01((elapsed - burst.Start) / Lifetime);
                float radius = burst.Size * Mathf.Lerp(.12f, .40f, t);
                float stroke = burst.Size * .045f * (1f - t);
                var tint = burst.Color;
                tint.a = (1f - t) * .9f;
                int start = mesh.currentVertCount;
                for (int i = 0; i < Sides; i++)
                {
                    float angle = i * (2f * Mathf.PI / Sides);
                    var unit = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    mesh.AddVert(burst.Center + unit * radius, tint, Vector2.zero);
                    mesh.AddVert(burst.Center + unit * (radius - stroke), tint, Vector2.zero);
                }
                for (int i = 0; i < Sides; i++)
                {
                    int a = start + i * 2;
                    int b = start + ((i + 1) % Sides) * 2;
                    mesh.AddTriangle(a, a + 1, b);
                    mesh.AddTriangle(b, a + 1, b + 1);
                }
                // Four short glints separate the disappearing pair from the next spawn.
                for (int i = 0; i < 4; i++)
                {
                    float angle = (i + .5f) * Mathf.PI * .5f;
                    var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var side = new Vector2(-axis.y, axis.x);
                    var center = burst.Center + axis * (radius + burst.Size * .075f);
                    float length = burst.Size * .06f * (1f - t);
                    int first = mesh.currentVertCount;
                    mesh.AddVert(center + axis * length, tint, Vector2.zero);
                    mesh.AddVert(center + side * length * .45f, tint, Vector2.zero);
                    mesh.AddVert(center - axis * length, tint, Vector2.zero);
                    mesh.AddVert(center - side * length * .45f, tint, Vector2.zero);
                    mesh.AddTriangle(first, first + 1, first + 2);
                    mesh.AddTriangle(first, first + 2, first + 3);
                }
            }
        }
    }
}
