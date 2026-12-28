using System;

namespace Dance.Gameplay.Songs
{
    [Serializable]
    public sealed class SongDefinition
    {
        public string SongId;
        public string DisplayName;
        public string VideoRelativePath;
        public string ChartRelativePath;
        public string CoverRelativePath;
        public string Difficulty;
        public double JudgementIntervalMs = 500.0;

        // TODO: B03 与 A、C 确认歌曲配置字段、难度表示和封面路径约定。
    }
}
