namespace Dance.Gameplay.Songs
{
    public static class PoseChartLoader
    {
        // TODO: B01 与 A 确认最终谱面是 JSON 还是 NPZ，并保存一份真实样例及字段说明。
        // TODO: B01 明确 CaptureTimeMs 单位、12 关节顺序、归一化坐标、Y 轴方向和镜像约定。
        // TODO: B02 将谱面转换为按 CaptureTimeMs 升序排列的 IReadOnlyList<PoseFrame>。
        // TODO: B02 处理文件缺失、空谱面、字段缺失、关节数错误、非法数值和时间戳乱序。
    }
}
