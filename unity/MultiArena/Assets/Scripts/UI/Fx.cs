using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MultiArena.UI
{
    /// <summary>
    /// Tiny particle layer built from uGUI images/text (hearts, confetti, Zzz, sound rings...).
    /// Call <see cref="Update"/> every frame. Particles fade in/out, drift, fall and spin; they are destroyed when their life ends.
    /// </summary>
    public sealed class ParticleLayer
    {
        private sealed class P
        {
            public Graphic G;
            public RectTransform Rt;
            public Vector2 Pos, Vel;
            public float Life, Age, Gravity, Spin, Rot, Grow, Size;
            public float BaseAlpha;
        }

        private readonly List<P> _list = new List<P>();
        public RectTransform Root { get; }

        public ParticleLayer(Transform parent)
        {
            Root = Ui.NewRect(parent, "Particles");
            Ui.Stretch(Root);
        }

        public Image Emit(Sprite sprite, Color color, Vector2 pos, Vector2 vel, float size, float life, float gravity = 0f, float spin = 0f, float grow = 0f)
        {
            var img = Ui.Box(Root, "P", color);
            img.sprite = sprite;
            img.raycastTarget = false;
            Register(img, pos, vel, size, life, gravity, spin, grow, color.a);
            return img;
        }

        public Text EmitText(string text, int fontSize, Color color, Vector2 pos, Vector2 vel, float life, float gravity = 0f, float grow = 0f)
        {
            var t = Ui.Label(Root, text, fontSize, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            Register(t, pos, vel, fontSize * 1.4f, life, gravity, 0f, grow, color.a);
            return t;
        }

        private void Register(Graphic g, Vector2 pos, Vector2 vel, float size, float life, float gravity, float spin, float grow, float alpha)
        {
            var rt = g.rectTransform;
            Ui.At(rt, pos, new Vector2(size, size));
            _list.Add(new P { G = g, Rt = rt, Pos = pos, Vel = vel, Life = life, Gravity = gravity, Spin = spin, Grow = grow, Size = size, BaseAlpha = alpha });
        }

        public void Update(float dt)
        {
            for (var i = _list.Count - 1; i >= 0; i--)
            {
                var p = _list[i];
                p.Age += dt;
                if (p.Age >= p.Life || p.G == null)
                {
                    if (p.G != null) Object.Destroy(p.G.gameObject);
                    _list.RemoveAt(i);
                    continue;
                }
                p.Vel.y -= p.Gravity * dt;
                p.Pos += p.Vel * dt;
                p.Rot += p.Spin * dt;
                var t = p.Age / p.Life;
                var fade = Mathf.Min(1f, t * 8f) * Mathf.Min(1f, (1f - t) * 3f);
                Ui.SetAlpha(p.G, p.BaseAlpha * fade);
                var scale = (0.6f + 0.4f * Mathf.Min(1f, t * 6f)) * (1f + p.Grow * t);
                p.Rt.anchoredPosition = p.Pos;
                p.Rt.localScale = new Vector3(scale, scale, 1f);
                p.Rt.localRotation = Quaternion.Euler(0, 0, p.Rot);
            }
        }

        public void Clear()
        {
            foreach (var p in _list) if (p.G != null) Object.Destroy(p.G.gameObject);
            _list.Clear();
        }
    }
}
