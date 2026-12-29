using System;

namespace JustDanceLab.NeonDemo
{
    /// <summary>
    /// 一个关节点。x、y 为归一化坐标（左上角为原点），conf 为置信度。
    /// depth 是可选的前后深度：数值越大越靠近镜头，越小越靠后；0 是默认的中间层。
    /// 新的手腕/脚踝数据填负值即可让对应的肢体躲到躯干后面；旧数据不填 depth 时行为不变。
    /// </summary>
    [Serializable]
    public struct Joint
    {
        public float x;
        public float y;
        public float conf;
        public float depth;

        public Joint(float x, float y, float conf)
        {
            this.x = x;
            this.y = y;
            this.conf = conf;
            this.depth = 0f;
        }

        public Joint(float x, float y, float conf, float depth)
        {
            this.x = x;
            this.y = y;
            this.conf = conf;
            this.depth = depth;
        }
    }

    /// <summary>一帧姿态。后续接入 UDP 时，可以直接把解析后的 12 个点放进这里。</summary>
    public sealed class PosePacket
    {
        public Joint[] joints;
    }

    /// <summary>演示用判定类型，与后续打分模块对接时保持同名即可。</summary>
    public enum NeonJudge
    {
        None,
        Perfect,
        Good,
        Ok,
        Miss
    }
}
