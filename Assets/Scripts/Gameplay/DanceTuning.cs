using UnityEngine;

namespace Dance.Gameplay
{
    public sealed class DanceTuning : ScriptableObject
    {
        // TODO: B14 集中配置倒计时、判定间隔、匹配窗口、评级阈值和置信度阈值。
        // TODO: B14 集中配置姿态平滑参数及上下肢权重，避免实机调参时修改多个模块。
        // TODO: B14 为参数设置合法范围，并让控制器、评分和平滑器读取同一份配置。
    }
}
