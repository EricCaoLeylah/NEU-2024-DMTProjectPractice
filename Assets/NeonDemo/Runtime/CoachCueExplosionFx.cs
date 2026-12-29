using System;
using UnityEngine;
using UnityEngine.UI;

namespace JustDanceLab.NeonDemo
{
    /// <summary>
    /// 领舞小人消失时的极简爆炸：只保留一把同色玻璃碎片，向外飞散、受重力下坠并缩小淡出。
    /// 不再生成冲击光环、中心爆闪、大星芒或火星。UGUI 对象池由搭建菜单生成，运行时只复用。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CoachCueExplosionFx : MonoBehaviour
    {
        [Header("由搭建菜单生成的玻璃碎片对象池")]
        public Image[] images = Array.Empty<Image>();
        [Tooltip("相对领舞视口中心的像素换算；由搭建菜单按当前相机正交尺寸写入（现在约 78.79 像素/世界单位）。")]
        public float pixelsPerWorldUnit = 100f;

        struct Shard
        {
            public bool alive;
            public float age;
            public float delay;
            public float life;
            public Vector2 origin;
            public Vector2 velocity;
            public float gravity;
            public float angle;
            public float spin;
            public float sizeStart;
            public float sizeEnd;
            public float aspect;
            public Color color;
        }

        Shard[] shards = Array.Empty<Shard>();
        System.Random rng;
        int cursor;

        public int ActiveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < shards.Length; i++) if (shards[i].alive) n++;
                return n;
            }
        }

        public int TotalBursts { get; private set; }
        public Vector2 LastOrigin { get; private set; }

        void Awake()
        {
            EnsureState();
            Clear();
        }

        void EnsureState()
        {
            if (rng == null) rng = new System.Random(20261225);
            int n = images != null ? images.Length : 0;
            if (shards == null || shards.Length != n)
            {
                shards = new Shard[n];
                for (int i = 0; i < n; i++)
                    if (images[i] != null) images[i].enabled = false;
            }
        }

        /// <summary>清空正在播放的碎片（时间跳转或回到起点时调用）。</summary>
        public void Clear()
        {
            EnsureState();
            for (int i = 0; i < shards.Length; i++) shards[i].alive = false;
            if (images == null) return;
            for (int i = 0; i < images.Length; i++)
                if (images[i] != null) images[i].enabled = false;
        }

        /// <summary>
        /// 在 localOrigin（相对 CueViewport 中心、y 向上）炸出一把同色玻璃碎片。
        /// figureScale 是小人消失时的放大倍数，碎片速度和尺寸会随之略增。
        /// </summary>
        public void Play(Vector2 localOrigin, Color color, float figureScale = 1.5f, int shardCount = 16)
        {
            EnsureState();
            if (shards.Length == 0) return;

            TotalBursts++;
            LastOrigin = localOrigin;
            float boost = Mathf.Clamp(figureScale, 1f, 2.5f);
            float sqrtBoost = Mathf.Sqrt(boost);
            color.a = 1f;
            int count = Mathf.Clamp(shardCount, 6, 24);
            float baseAngle = (float)rng.NextDouble() * Mathf.PI * 2f;

            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + (i + (float)rng.NextDouble() * 0.7f - 0.35f) / count * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float speed = (145f + (float)rng.NextDouble() * 275f) * boost;
                float size = (15f + (float)rng.NextDouble() * 17f) * sqrtBoost;
                var s = new Shard
                {
                    alive = true,
                    age = 0f,
                    delay = (float)rng.NextDouble() * 0.025f,
                    life = 0.42f + (float)rng.NextDouble() * 0.26f,
                    origin = localOrigin + dir * ((float)rng.NextDouble() * 18f * boost),
                    velocity = dir * speed + new Vector2(0f, 50f * boost),
                    gravity = 350f * boost,
                    angle = (float)rng.NextDouble() * 360f,
                    spin = -480f + (float)rng.NextDouble() * 960f,
                    sizeStart = size,
                    sizeEnd = size * (0.34f + (float)rng.NextDouble() * 0.22f),
                    aspect = 0.65f + (float)rng.NextDouble() * 0.75f,
                    color = Color.Lerp(color, Color.white, (float)rng.NextDouble() * 0.28f)
                };
                Spawn(s);
            }
        }

        void Spawn(Shard shard)
        {
            if (images == null || images.Length == 0) return;
            for (int n = 0; n < images.Length; n++)
            {
                int index = (cursor + n) % images.Length;
                if (shards[index].alive || images[index] == null) continue;

                shards[index] = shard;
                cursor = (index + 1) % images.Length;
                Image im = images[index];
                im.enabled = true;
                im.rectTransform.anchoredPosition = shard.origin;
                im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, shard.angle);
                im.rectTransform.sizeDelta = new Vector2(shard.sizeStart * shard.aspect, shard.sizeStart / shard.aspect);
                Color c = shard.color;
                c.a = 0f;
                im.color = c;
                return;
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || shards.Length == 0) return;

            for (int i = 0; i < shards.Length; i++)
            {
                if (!shards[i].alive) continue;
                Shard s = shards[i];
                s.age += dt;
                if (s.age < s.delay) { shards[i] = s; continue; }
                float t = s.age - s.delay;
                float u = t / Mathf.Max(0.01f, s.life);
                Image im = images[i];

                if (u >= 1f)
                {
                    s.alive = false;
                    shards[i] = s;
                    if (im != null) im.enabled = false;
                    continue;
                }

                s.angle += s.spin * dt;
                Vector2 pos = s.origin + s.velocity * t + new Vector2(0f, -0.5f * s.gravity * t * t);
                float size = Mathf.LerpUnclamped(s.sizeStart, s.sizeEnd, u);
                if (im != null)
                {
                    im.rectTransform.anchoredPosition = pos;
                    im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, s.angle);
                    im.rectTransform.sizeDelta = new Vector2(size * s.aspect, size / s.aspect);
                    Color c = s.color;
                    c.a = 1f - Mathf.SmoothStep(0.64f, 1f, u);
                    im.color = c;
                }
                shards[i] = s;
            }
        }
    }
}
