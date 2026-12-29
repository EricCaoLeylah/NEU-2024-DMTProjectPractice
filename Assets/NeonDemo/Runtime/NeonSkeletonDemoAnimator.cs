using UnityEngine;

namespace JustDanceLab.NeonDemo
{
    /// <summary>
    /// 仅用于第一阶段验收：不接 Python，自己造一帧帧关节数据让骨架跳舞；
    /// 同时模拟打分事件，展示骨架变色。接真实数据后禁用或删除本组件。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NeonSkeletonDemoAnimator : MonoBehaviour
    {
        [Header("由一键搭建脚本自动绑定")]
        public NeonSkeletonView view;

        [Header("演示节奏")]
        [Min(0.1f)] public float judgementInterval = 0.6f;

        static readonly NeonJudge[] Pattern =
        {
            NeonJudge.Perfect, NeonJudge.Perfect, NeonJudge.Perfect, NeonJudge.Good,
            NeonJudge.Perfect, NeonJudge.Perfect, NeonJudge.Perfect, NeonJudge.Ok,
            NeonJudge.Perfect, NeonJudge.Perfect, NeonJudge.Miss
        };

        // 假数据坐标系：宽 480、高 540 的虚拟画布，左上角是 (0,0)。
        const float W = 480f;
        const float H = 540f;

        readonly Joint[] joints = new Joint[12];
        PosePacket packet;
        float nextJudgementAt;
        int patternIndex;
        int combo;

        void Awake()
        {
            packet = new PosePacket { joints = joints };
        }

        void Start()
        {
            nextJudgementAt = Time.unscaledTime + 0.35f;
        }

        void Update()
        {
            if (view == null) return;

            float t = Time.unscaledTime;
            BuildPose(t);
            view.Push(packet);

            if (t < nextJudgementAt) return;

            NeonJudge judge = Pattern[patternIndex];
            patternIndex = (patternIndex + 1) % Pattern.Length;

            if (judge == NeonJudge.Miss) combo = 0;
            else combo++;

            view.Flash(judge, combo);
            nextJudgementAt = t + Mathf.Max(0.1f, judgementInterval);
        }

        void BuildPose(float t)
        {
            float sway = Mathf.Sin(t * 2.15f);
            float bounce = Mathf.Sin(t * 4.3f);

            // 接近成年人的火柴人比例：肩宽约 114 px，肩到脚踝约 365 px，
            // 腰比肩窄，上臂比前臂略长。之前的版本肩太宽、四肢太短，所以显得 Q。
            float cx = 240f + 8f * sway;
            float hipY = 300f - 4f * bounce;
            float shoulderY = 150f - 4f * bounce + 1.5f * sway;

            float shoulderTilt = 4f * Mathf.Sin(t * 2.15f + 0.6f);
            float hipTilt = 3.5f * Mathf.Sin(t * 2.15f + 0.3f);

            Vector2 ls = new Vector2(cx - 57f, shoulderY + shoulderTilt);
            Vector2 rs = new Vector2(cx + 57f, shoulderY - shoulderTilt);
            Vector2 lh = new Vector2(cx - 31f, hipY + hipTilt);
            Vector2 rh = new Vector2(cx + 31f, hipY - hipTilt);

            // 两条胳膊交替斜上举、屈肘。幅度收小一点，避免一直像在“秀肌肉”。
            float wave = t * 3.05f;
            float upL = 22f + 26f * Mathf.Sin(wave);
            float upR = 22f + 26f * Mathf.Sin(wave + Mathf.PI);
            float bendL = Mathf.Lerp(52f, 10f, Mathf.InverseLerp(-4f, 48f, upL));
            float bendR = Mathf.Lerp(52f, 10f, Mathf.InverseLerp(-4f, 48f, upR));

            Vector2 le = End(ls, 180f - upL, 82f);
            Vector2 lw = End(le, 180f - (upL + bendL), 70f);
            Vector2 re = End(rs, upR, 82f);
            Vector2 rw = End(re, upR + bendR, 70f);

            // 左右脚交替抬起。大腿约 104 px，小腿约 106 px，腿更修长。
            float liftL = Mathf.Max(0f, bounce);
            float liftR = Mathf.Max(0f, -bounce);
            Vector2 lk = new Vector2(lh.x - 3f - 6f * liftL, lh.y + 104f - 10f * liftL);
            Vector2 la = new Vector2(lh.x + 1f, lh.y + 210f - 32f * liftL);
            Vector2 rk = new Vector2(rh.x + 3f + 6f * liftR, rh.y + 104f - 10f * liftR);
            Vector2 ra = new Vector2(rh.x - 1f, rh.y + 210f - 32f * liftR);

            Set(0, ls);
            Set(1, rs);
            Set(2, le);
            Set(3, re);
            Set(4, lw);
            Set(5, rw);
            Set(6, lh);
            Set(7, rh);
            Set(8, lk);
            Set(9, rk);
            Set(10, la);
            Set(11, ra);
        }

        static Vector2 End(Vector2 start, float angleDeg, float length)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            // 虚拟画布 y 向下，因此向上走要减 y。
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
