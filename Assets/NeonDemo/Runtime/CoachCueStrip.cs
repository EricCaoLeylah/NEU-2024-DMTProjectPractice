using System;
using UnityEngine;

namespace JustDanceLab.NeonDemo
{
    /// <summary>
    /// 右下角的“领舞提示条”。输入带时间戳的关键姿态表，按当前歌曲时间滚动：
    /// 越接近当前时间的提示越靠左，未来动作从右侧滑入，过期动作继续向左滑出画面。
    /// 真正播放时每帧调用 SetTime(videoPlayer.time + previewOffset)；本脚本不依赖摄像头或 UDP。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CoachCueStrip : MonoBehaviour
    {
        [Header("图标对象池与配色（由搭建脚本自动绑定）")]
        public CoachCueIconView[] pool = Array.Empty<CoachCueIconView>();
        public Color[] palette =
        {
            new Color(0.10f, 0.90f, 0.96f, 1f), // 青
            new Color(1.00f, 0.58f, 0.18f, 1f), // 橙
            new Color(1.00f, 0.84f, 0.24f, 1f)  // 黄
        };
        [Min(0.1f)] public float colorGain = 1.0f;

        [Header("横向滚动")]
        [Tooltip("当前时间到达某关键帧时，该图标所在的 X 世界坐标。")]
        public float xAtCueTime = -1.55f;
        [Tooltip("每秒向左移动多少世界单位（100 单位 = 画布 100 像素）。")]
        public float scrollSpeed = 3.072f;
        [Tooltip("小人脚底的 Y 偏移，决定整排在画幅中的上下位置。")]
        public float columnY = -0.12f;
        [Tooltip("提示条相机横向一半可见宽度。")]
        public float stripHalfWidth = 2.6f;
        [Tooltip("用于剔除刚刚完全滑出画面的图标。")]
        public float iconHalfWidth = 0.85f;

        [Header("中间放大 → 爆炸消失")]
        [Tooltip("小人滑到这个 X（世界单位）时已经放大到 highlightScale 倍。默认 -1.55，沿用原淡出起点，也就是屏幕中间偏右的位置。")]
        public float highlightAtX = -1.55f;
        [Tooltip("到达 highlightAtX 之前，从多远开始由 1 倍平滑放大；0 = 到点瞬间放大。")]
        [Min(0f)] public float highlightRampDistance = 0.35f;
        [Tooltip("放大时额外把该小人向左偏移多少世界单位（负数=向左，默认 -0.56）；给右侧下一位小人让出空隙，避免放大后手臂互相遮挡。0 = 不额外偏移。")]
        public float highlightShiftX = -0.56f;
        [Tooltip("到达 highlightAtX 时的放大倍数，默认 1.5 倍。")]
        [Min(1f)] public float highlightScale = 1.5f;
        [Tooltip("放大到 1.5 倍后继续向前滑多久（秒）再爆炸；0 = 到点立刻爆炸。默认 0.24 秒，足够看清放大后的小人。")]
        [Min(0f)] public float explosionHold = 0.24f;
        [Tooltip("每次爆炸飞出的玻璃碎片数量；只保留这一种碎片，不生成光环、爆闪或火星。")]
        [Range(6, 24)] public int explosionShardCount = 16;
        [Tooltip("由搭建菜单自动绑定；没有绑定时小人仍会放大并在爆炸点直接隐藏。")]
        public CoachCueExplosionFx explosionFx;

        CoachKeyframe[] cues = Array.Empty<CoachKeyframe>();
        int[] boundKeys = Array.Empty<int>();
        float[] previousX = Array.Empty<float>();
        float sourceAspect = 480f / 540f;
        float currentTime;
        float lastSongTime;
        bool hasLastTime;

        public int CueCount => cues.Length;

        /// <summary>小人到了这里就不再显示（从上一帧还在这个 X 右侧，到这一帧越过它时触发爆炸）。</summary>
        public float ExplosionAtX
        {
            get { return highlightAtX - Mathf.Max(0f, scrollSpeed) * Mathf.Max(0f, explosionHold); }
        }

        /// <summary>给定世界 X 时应显示的小人倍数；经过 highlightAtX 时正好是 highlightScale（默认 1.5）。</summary>
        public float ScaleAtX(float x)
        {
            float boost = Mathf.Max(1f, highlightScale);
            if (x <= highlightAtX) return boost;
            float ramp = Mathf.Max(0f, highlightRampDistance);
            if (ramp <= 0.0001f) return 1f;
            float t = Mathf.Clamp01((highlightAtX + ramp - x) / ramp);
            t = t * t * (3f - 2f * t);
            return Mathf.LerpUnclamped(1f, boost, t);
        }

        /// <summary>
        /// 小人实际渲染到的 X：放大时额外向左偏移，给右侧未放大的下一位留出空隙，
        /// 避免 1.5 倍的手臂和旁边小人的手臂叠在一起。previousX / 爆炸时间仍按未偏移的“逻辑 X”计算。
        /// </summary>
        public float VisualXAt(float x)
        {
            float scale = ScaleAtX(x);
            float denom = Mathf.Max(0.0001f, Mathf.Max(1f, highlightScale) - 1f);
            float boostAmount = Mathf.Clamp01((scale - 1f) / denom);
            return x + highlightShiftX * boostAmount;
        }

        /// <summary>接入离线制谱结果。keyframes 会被按时间升序排列。</summary>
        public void SetChart(CoachCueChart chart)
        {
            if (chart == null || chart.keyframes == null)
            {
                cues = Array.Empty<CoachKeyframe>();
                ResetTracking(true);
                HideAllFrom(0);
                return;
            }

            cues = (CoachKeyframe[])chart.keyframes.Clone();
            Array.Sort(cues, (x, y) => x.time.CompareTo(y.time));
            sourceAspect = chart.aspect > 0.05f ? chart.aspect : 480f / 540f;

            if (boundKeys.Length != pool.Length) boundKeys = new int[pool.Length];
            for (int i = 0; i < boundKeys.Length; i++) boundKeys[i] = -1;

            ResetTracking(true);
            Refresh();
        }

        /// <summary>每帧传入用于提示的歌曲时间（秒）。实时游玩时传 videoPlayer.time 加一个预看提前量。</summary>
        public void SetTime(float songTime)
        {
            if (hasLastTime && songTime < lastSongTime - 0.0001f)
            {
                // 演示循环从末尾回到开头，或外部时间轴回退/重播：清掉旧的越界记录与残余爆炸。
                ResetTracking(true);
            }
            currentTime = songTime;
            lastSongTime = songTime;
            hasLastTime = true;
            Refresh();
        }

        /// <summary>调试或手动驱动时直接给关键帧数组。</summary>
        public void SetCues(CoachKeyframe[] frames, float aspect)
        {
            SetChart(new CoachCueChart { aspect = aspect, keyframes = frames });
        }

        void Refresh()
        {
            if (pool == null || pool.Length == 0) return;
            if (boundKeys.Length != pool.Length) boundKeys = new int[pool.Length];
            if (previousX.Length != cues.Length)
            {
                previousX = new float[cues.Length];
                for (int i = 0; i < previousX.Length; i++) previousX[i] = float.NaN;
            }

            float explodeX = ExplosionAtX;
            float explodeColorY = columnY + 0.16f;
            int used = 0;
            for (int i = 0; i < cues.Length && used < pool.Length; i++)
            {
                float x = xAtCueTime + (cues[i].time - currentTime) * scrollSpeed;
                bool wasInFront = i < previousX.Length && !float.IsNaN(previousX[i]);
                // 从还在显示的位置跨过爆炸线：不再淡出，直接炸开。
                if (wasInFront && previousX[i] >= explodeX && x < explodeX)
                {
                    if (explosionFx != null)
                    {
                        Color burstColor = palette != null && palette.Length > 0
                            ? palette[PositiveMod(i, palette.Length)]
                            : Color.white;
                        Vector2 localOrigin = new Vector2(
                            VisualXAt(explodeX) * explosionFx.pixelsPerWorldUnit,
                            explodeColorY * explosionFx.pixelsPerWorldUnit);
                        explosionFx.Play(localOrigin, burstColor, Mathf.Max(1f, highlightScale), explosionShardCount);
                    }
                }
                if (i < previousX.Length) previousX[i] = x;
                if (x < explodeX) continue;
                if (x > stripHalfWidth + iconHalfWidth) break;    // 后续更晚，更在右侧画外

                CoachCueIconView icon = pool[used];
                if (icon == null) { used++; continue; }

                icon.SetVisible(true);
                float displayScale = ScaleAtX(x);
                // 放大时把图向左让出一点空隙：大图右臂不再和右侧邻座的手臂叠在一起。
                // 爆炸碎片仍从放大的实际位置（VisualXAt）炸开。
                icon.transform.localPosition = new Vector3(VisualXAt(x), columnY, 0f);
                icon.transform.localScale = new Vector3(displayScale, displayScale, 1f);
                // 放大的那一个要盖在邻座上方，否则它的手臂/腿会被还没轮到的小人盖住。
                icon.SetRenderOrder(displayScale > 1.001f ? 10 : 0);

                if (boundKeys[used] != i)
                {
                    bool ok = icon.SetPose(cues[i].joints, sourceAspect);
                    boundKeys[used] = ok ? i : -1;
                    if (!ok)
                    {
                icon.SetVisible(false);
                used++;
                        continue;
                    }
                }

                // 不再按 X 逐渐变透明：到 highlightAtX 放大到 1.5 倍，保持清晰，越线后只炸出一把玻璃碎片。
                if (palette != null && palette.Length > 0)
                    icon.SetColor(palette[PositiveMod(i, palette.Length)], colorGain, 1f);
                used++;
            }

            HideAllFrom(used);
        }

        void ResetTracking(bool clearFx)
        {
            previousX = new float[cues.Length];
            for (int i = 0; i < previousX.Length; i++) previousX[i] = float.NaN;
            hasLastTime = false;
            if (clearFx && explosionFx != null) explosionFx.Clear();
        }

        void HideAllFrom(int start)
        {
            if (pool == null) return;
            for (int i = Mathf.Max(0, start); i < pool.Length; i++)
                if (pool[i] != null) pool[i].SetVisible(false);
        }

        static int PositiveMod(int value, int mod)
        {
            int r = value % mod;
            return r < 0 ? r + mod : r;
        }
    }
}
