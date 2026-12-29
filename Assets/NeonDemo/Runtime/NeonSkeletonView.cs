using UnityEngine;

namespace JustDanceLab.NeonDemo
{
    /// <summary>
    /// 把一帧 12 个归一化关节画成 LineRenderer 骨架，并控制霓虹颜色反馈。
    /// 该组件的公开方法只能在 Unity 主线程调用。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NeonSkeletonView : MonoBehaviour
    {
        [Header("由一键搭建脚本自动绑定")]
        public LineRenderer[] bones = new LineRenderer[12];
        public Camera skeletonCamera;

        [Header("绘制参数")]
        [Range(0.005f, 0.5f)] public float smoothingSeconds = 0.055f;
        [Range(0f, 1f)] public float minConfidence = 0.35f;
        [Min(0.05f)] public float staleAfterSeconds = 0.4f;

        [Header("霓虹颜色与 HDR 强度")]
        public Color idleColor = new Color(0.05f, 0.72f, 1f, 1f);
        public Color perfectGold = new Color(1f, 0.62f, 0.08f, 1f);
        public Color perfectCyan = new Color(0.04f, 0.85f, 1f, 1f);
        public Color goodColor = new Color(0.15f, 1f, 0.72f, 1f);
        public Color okColor = new Color(0.42f, 0.62f, 1f, 1f);
        public Color missColor = new Color(1f, 0.06f, 0.04f, 1f);
        [Min(1f)] public float hdrGain = 1.12f;
        [Min(1)] public int cyanComboThreshold = 10;

        // 关节索引：左肩0 右肩1 左肘2 右肘3 左腕4 右腕5
        //           左髋6 右髋7 左膝8 右膝9 左踝10 右踝11
        // 每根骨骼由 A[b] 连向 B[b]。
        static readonly int[] A = { 0, 0, 1, 6, 0, 1, 2, 3, 6, 7, 8, 9 };
        static readonly int[] B = { 1, 6, 7, 7, 2, 3, 4, 5, 8, 9, 10, 11 };
        static readonly int NeonColorId = Shader.PropertyToID("_NeonColor");

        readonly Vector2[] smoothed = new Vector2[12];
        readonly bool[] visible = new bool[12];

        PosePacket latest;
        float lastPacketAt = -999f;
        MaterialPropertyBlock block;
        Color currentColor;
        Color flashStart;
        float flashElapsed;
        float flashDuration;
        bool flashing;
        bool colorReady;

        void Awake()
        {
            currentColor = idleColor;
            ApplyColor(currentColor);
            colorReady = true;
        }

        /// <summary>实时姿态入口。后续由主线程从 UDP 最新帧调用。</summary>
        public void Push(PosePacket packet)
        {
            if (packet?.joints == null || packet.joints.Length < 12) return;
            latest = packet;
            lastPacketAt = Time.unscaledTime;
        }

        /// <summary>判定到达时调用。PERFECT 默认金色，连击达到阈值后为青色。</summary>
        public void Flash(NeonJudge judge, int combo = 0)
        {
            Color target;
            float duration;

            switch (judge)
            {
                case NeonJudge.Perfect:
                    target = combo >= cyanComboThreshold ? perfectCyan : perfectGold;
                    duration = 0.24f;
                    break;
                case NeonJudge.Good:
                    target = goodColor;
                    duration = 0.24f;
                    break;
                case NeonJudge.Ok:
                    target = okColor;
                    duration = 0.22f;
                    break;
                case NeonJudge.Miss:
                    target = missColor;
                    duration = 0.38f;
                    break;
                default:
                    return;
            }

            if (!colorReady) Awake();
            currentColor = target;
            flashStart = target;
            flashElapsed = 0f;
            flashDuration = duration;
            flashing = true;
            ApplyColor(currentColor);
        }

        void LateUpdate()
        {
            UpdateColor();

            if (latest == null) return;

            // 后端断流时不要一直显示一副“僵尸骨架”。
            if (Time.unscaledTime - lastPacketAt > staleAfterSeconds)
            {
                latest = null;
                HideAll();
                return;
            }

            float dt = Time.unscaledDeltaTime;
            float blend = 1f - Mathf.Exp(-dt / Mathf.Max(0.0001f, smoothingSeconds));
            Joint[] joints = latest.joints;

            for (int i = 0; i < 12; i++)
            {
                Joint j = joints[i];
                bool valid = j.conf >= minConfidence &&
                             j.x >= 0f && j.x <= 1f &&
                             j.y >= 0f && j.y <= 1f;

                if (!valid)
                {
                    visible[i] = false;
                    continue;
                }

                Vector2 target = MapToWorld(j.x, j.y);
                smoothed[i] = visible[i]
                    ? Vector2.Lerp(smoothed[i], target, blend)
                    : target;
                visible[i] = true;
            }

            int count = Mathf.Min(bones.Length, A.Length);
            for (int b = 0; b < count; b++)
            {
                LineRenderer line = bones[b];
                if (line == null) continue;

                bool show = visible[A[b]] && visible[B[b]];
                line.enabled = show;
                if (!show) continue;

                line.SetPosition(0, smoothed[A[b]]);
                line.SetPosition(1, smoothed[B[b]]);
            }
        }

        // 输入约定：左上角为原点，x 向右，y 向下。输出映射到骨架相机的正交世界坐标。
        Vector3 MapToWorld(float x, float y)
        {
            float halfH = skeletonCamera.orthographicSize;
            float halfW = halfH * skeletonCamera.aspect;
            return new Vector3(
                (x - 0.5f) * 2f * halfW,
                (0.5f - y) * 2f * halfH,
                0f);
        }

        void UpdateColor()
        {
            if (!flashing) return;

            flashElapsed += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(flashElapsed / Mathf.Max(0.001f, flashDuration));
            float eased = 1f - (1f - k) * (1f - k);
            currentColor = Color.Lerp(flashStart, idleColor, eased);
            ApplyColor(currentColor);

            if (k >= 1f)
            {
                flashing = false;
                currentColor = idleColor;
                ApplyColor(currentColor);
            }
        }

        void ApplyColor(Color color)
        {
            if (block == null) block = new MaterialPropertyBlock();

            Color hdr = new Color(
                color.r * hdrGain,
                color.g * hdrGain,
                color.b * hdrGain,
                1f);

            for (int i = 0; i < bones.Length; i++)
            {
                LineRenderer line = bones[i];
                if (line == null) continue;
                line.GetPropertyBlock(block);
                block.SetColor(NeonColorId, hdr);
                line.SetPropertyBlock(block);
            }
        }

        void HideAll()
        {
            for (int i = 0; i < 12; i++) visible[i] = false;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null) bones[i].enabled = false;
        }
    }
}
