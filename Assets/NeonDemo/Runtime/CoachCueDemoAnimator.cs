using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JustDanceLab.NeonDemo
{
    /// <summary>
    /// 第二阶段演示用：模拟“已经收到离线关键姿态表”，并推进一条演示时间轴。
    /// 接真实数据时：禁用本组件，由流程控制脚本加载谱面并调用 strip.SetTime(videoPlayer.time + offset)。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CoachCueDemoAnimator : MonoBehaviour
    {
        public CoachCueStrip strip;

        [Header("演示时间轴")]
        [Min(3f)] public float loopDuration = 18f;
        // 动作源为 12 帧/秒：每 10 帧取 1 帧，10 / 12 ≈ 0.833 秒一个小人（正式模式也用它作为谱面抽样间隔）。
        [Min(0.2f)] public float cueInterval = 10f / 12f;
        public float firstCueAt = 0.4f;
        [Min(0f)] public float extraGeneratedLead = 7f;
        [Header("二维遮挡演示（可选，只在自动演示中按 H 切换）")]
        public bool allowDepthShowcaseKey = true;
        [Min(2f)] public float depthShowcaseLoopDuration = 6.4f;

        const float W = 480f;
        const float H = 540f;
        readonly Joint[] joints = new Joint[12];
        float startedAt;
        float depthShowcaseStartedAt;
        bool showingDepthShowcase;
        bool externalManaged;

        public bool IsShowingDepthShowcase { get { return showingDepthShowcase; } }

        void Start()
        {
            if (externalManaged) return;
            RestartDemoTimeline(false);
        }

        /// <summary>由整局流程调用：从 0 秒重置领舞提示时间轴，之后的 H 键遮挡演示仍然可用。</summary>
        public void BeginManagedTimeline()
        {
            externalManaged = true;
            RestartDemoTimeline(false);
        }

        /// <summary>立即重置演示时间轴并重建假数据；不改演示评分。</summary>
        public void RestartDemoTimeline(bool showDepth)
        {
            showingDepthShowcase = showDepth;
            float now = Time.unscaledTime;
            startedAt = now;
            depthShowcaseStartedAt = now;
            if (showDepth) BuildDepthShowcaseChart(); else BuildDemoChart();
            if (strip != null) strip.SetTime(0f);
        }

        void Update()
        {
            if (strip == null) return;
            if (allowDepthShowcaseKey && Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
                ToggleDepthShowcase();
            float duration = showingDepthShowcase ? depthShowcaseLoopDuration : loopDuration;
            float origin = showingDepthShowcase ? depthShowcaseStartedAt : startedAt;
            float songTime = Mathf.Repeat(Time.unscaledTime - origin, duration);
            strip.SetTime(songTime);
        }

        /// <summary>自动演示时按 H 在两套数据之间切换：普通假数据 ⇄ 手在身后/前方、下蹲、半转身的二维遮挡样例。</summary>
        public void ToggleDepthShowcase()
        {
            SetDepthShowcase(!showingDepthShowcase);
        }

        public void SetDepthShowcase(bool show)
        {
            showingDepthShowcase = show;
            float now = Time.unscaledTime;
            startedAt = now;
            depthShowcaseStartedAt = now;
            if (show) BuildDepthShowcaseChart(); else BuildDemoChart();
            if (strip != null) strip.SetTime(0f);
            Debug.Log("[CoachCue] DEPTH_SHOWCASE " + (show ? "ON（手在后/前、下蹲、半转身）" : "OFF（恢复普通假数据）"));
        }

        void BuildDemoChart()
        {
            var frames = new List<CoachKeyframe>();
            float end = loopDuration + extraGeneratedLead;
            for (float t = firstCueAt; t <= end; t += cueInterval)
            {
                BuildPose(t);
                frames.Add(new CoachKeyframe { time = t, joints = (Joint[])joints.Clone() });
            }

            strip.SetChart(new CoachCueChart
            {
                aspect = W / H,
                keyframes = frames.ToArray()
            });
        }

        // 按 H 后用的四个二维遮挡样例：右臂在后、右臂在前（XY 完全相同只换 depth）、下蹲、半转身。
        void BuildDepthShowcaseChart()
        {
            float[] times = { 0.4f, 2.0f, 3.6f, 5.2f };
            var frames = new List<CoachKeyframe>(times.Length);
            for (int i = 0; i < times.Length; i++)
            {
                BuildDepthShowcasePose(i + 1);
                frames.Add(new CoachKeyframe { time = times[i], joints = (Joint[])joints.Clone() });
            }
            strip.SetChart(new CoachCueChart
            {
                aspect = W / H,
                keyframes = frames.ToArray()
            });
        }

        void BuildDepthShowcasePose(int kind)
        {
            Vector2 ls = D(185f, 150f), rs = D(295f, 150f);
            Vector2 lh = D(210f, 295f), rh = D(270f, 295f);
            Vector2 le = D(165f, 230f), re = D(315f, 230f);
            Vector2 lw = D(160f, 310f), rw = D(320f, 310f);
            Vector2 lk = D(205f, 400f), rk = D(275f, 400f);
            Vector2 la = D(200f, 505f), ra = D(280f, 505f);
            float leDepth = 0f, lwDepth = 0f, reDepth = 0f, rwDepth = 0f;

            if (kind == 1 || kind == 2)
            {
                // 两个动作的 XY 完全一样，只交换 depth 正负，方便对比“同一姿势手在前/在后”。
                re = D(318f, 252f);
                rw = D(262f, 315f);
                reDepth = kind == 1 ? -0.30f : 0.40f;
                rwDepth = kind == 1 ? -0.95f : 1.00f;
            }
            else if (kind == 3)
            {
                ls = D(185f, 195f); rs = D(295f, 195f);
                lh = D(205f, 345f); rh = D(275f, 345f);
                le = D(135f, 290f); re = D(345f, 290f);
                lw = D(110f, 385f); rw = D(370f, 385f);
                lk = D(145f, 400f); rk = D(335f, 400f);
                la = D(170f, 465f); ra = D(310f, 465f);
            }
            else if (kind == 4)
            {
                ls = D(208f, 150f); rs = D(270f, 150f);
                lh = D(218f, 295f); rh = D(262f, 295f);
                le = D(176f, 232f); re = D(300f, 230f);
                lw = D(168f, 320f); rw = D(242f, 270f);
                lk = D(212f, 400f); rk = D(266f, 400f);
                la = D(207f, 505f); ra = D(270f, 505f);
                reDepth = 0.22f; rwDepth = 0.76f;
            }

            SetDepth(0, ls, 0f); SetDepth(1, rs, 0f);
            SetDepth(2, le, leDepth); SetDepth(3, re, reDepth);
            SetDepth(4, lw, lwDepth); SetDepth(5, rw, rwDepth);
            SetDepth(6, lh, 0f); SetDepth(7, rh, 0f);
            SetDepth(8, lk, 0f); SetDepth(9, rk, 0f);
            SetDepth(10, la, 0f); SetDepth(11, ra, 0f);
        }

        static Vector2 D(float x, float y) { return new Vector2(x, y); }

        void SetDepth(int index, Vector2 pixel, float depth)
        {
            joints[index] = new Joint
            {
                x = Mathf.Clamp(pixel.x, 8f, W - 8f) / W,
                y = Mathf.Clamp(pixel.y, 8f, H - 8f) / H,
                conf = 1f,
                depth = depth
            };
        }

        // 演示姿态：按 12fps 动作源每 10 帧取 1 帧的显示节奏（约 0.833 秒）截取“关键帧”，手臂、抬膝和重心都处于不同位置。
        void BuildPose(float t)
        {
            // 左右手/左右脚用不同的节奏，关键帧之间才会出现“双臂上举、双臂放低、
            // 单臂斜举、抬左膝、抬右膝”等明显不同的姿态，而不是排排站做同一个动作。
            float sway = Mathf.Sin(t * 1.55f);
            float bounce = Mathf.Sin(t * 3.4f);

            float cx = 240f + 8f * sway;
            float hipY = 300f - 4f * bounce;
            float shoulderY = 150f - 4f * bounce + 1.5f * sway;

            float shoulderTilt = 4f * Mathf.Sin(t * 1.55f + 0.6f);
            float hipTilt = 3.5f * Mathf.Sin(t * 1.55f + 0.3f);

            Vector2 ls = new Vector2(cx - 57f, shoulderY + shoulderTilt);
            Vector2 rs = new Vector2(cx + 57f, shoulderY - shoulderTilt);
            Vector2 lh = new Vector2(cx - 31f, hipY + hipTilt);
            Vector2 rh = new Vector2(cx + 31f, hipY - hipTilt);

            float upL = 22f + 23f * Mathf.Sin(t * 2.25f);
            float upR = 22f + 23f * Mathf.Sin(t * 1.72f + 1.05f);
            float bendL = Mathf.Lerp(52f, 10f, Mathf.InverseLerp(-1f, 45f, upL));
            float bendR = Mathf.Lerp(52f, 10f, Mathf.InverseLerp(-1f, 45f, upR));

            Vector2 le = End(ls, 180f - upL, 82f);
            Vector2 lw = End(le, 180f - (upL + bendL), 70f);
            Vector2 re = End(rs, upR, 82f);
            Vector2 rw = End(re, upR + bendR, 70f);

            float liftL = Mathf.Max(0f, bounce);
            float liftR = Mathf.Max(0f, -bounce);
            Vector2 lk = new Vector2(lh.x - 3f - 6f * liftL, lh.y + 104f - 10f * liftL);
            Vector2 la = new Vector2(lh.x + 1f, lh.y + 210f - 32f * liftL);
            Vector2 rk = new Vector2(rh.x + 3f + 6f * liftR, rh.y + 104f - 10f * liftR);
            Vector2 ra = new Vector2(rh.x - 1f, rh.y + 210f - 32f * liftR);

            Set(0, ls); Set(1, rs);
            Set(2, le); Set(3, re);
            Set(4, lw); Set(5, rw);
            Set(6, lh); Set(7, rh);
            Set(8, lk); Set(9, rk);
            Set(10, la); Set(11, ra);
        }

        static Vector2 End(Vector2 start, float angleDeg, float length)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            return new Vector2(
                start.x + Mathf.Cos(rad) * length,
                start.y - Mathf.Sin(rad) * length);
        }

        void Set(int index, Vector2 pixel)
        {
            joints[index] = new Joint
            {
                x = Mathf.Clamp(pixel.x, 8f, W - 8f) / W,
                y = Mathf.Clamp(pixel.y, 8f, H - 8f) / H,
                conf = 1f
            };
        }
    }
}
