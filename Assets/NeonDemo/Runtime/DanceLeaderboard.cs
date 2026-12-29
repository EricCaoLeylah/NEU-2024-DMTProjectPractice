using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace JustDanceLab.NeonDemo
{
    /// <summary>一次完整游玩的结果，同时用于结算成绩单和本地排行榜。</summary>
    [Serializable]
    public sealed class DanceRunResult
    {
        public string runId;
        public string songId;
        public string songTitle;
        public int score;
        public int stars;
        public string grade;
        public int maxCombo;
        public int perfectCount;
        public int goodCount;
        public int okCount;
        public int missCount;
        public string playedAt;
        public long playedAtTicks;
        public bool demo;
    }

    [Serializable]
    internal sealed class DanceLeaderboardFile
    {
        public int version = 1;
        public DanceRunResult[] entries = Array.Empty<DanceRunResult>();
    }

    /// <summary>
    /// 本地排行榜（纯 C# + JsonUtility，不依赖 PlayerPrefs 或第三方 JSON 库）。
    /// 每首歌分别排序、最多保留 50 条；成绩写入 Application.persistentDataPath 下的 JSON 文件。
    /// 编辑器中按工程路径区分文件，避免隔离测试副本把成绩写进实际工程。
    /// </summary>
    public sealed class DanceLeaderboard
    {
        public const int MaxEntriesPerSong = 50;

        readonly string filePath;
        readonly List<DanceRunResult> entries = new List<DanceRunResult>();

        public string FilePath { get { return filePath; } }
        public int EntryCount { get { return entries.Count; } }

        public DanceLeaderboard(string path = null)
        {
            filePath = string.IsNullOrEmpty(path) ? ResolveDefaultPath() : path;
            Load();
        }

        /// <summary>S 档 ≥90 分，A 档 ≥75 分，B 档 ≥60 分，其余 C 档。</summary>
        public static string GradeForScore(int score)
        {
            score = Mathf.Clamp(score, 0, 100);
            if (score >= 90) return "S";
            if (score >= 75) return "A";
            if (score >= 60) return "B";
            return "C";
        }

        public static int StarsForScore(int score)
        {
            return PoseMatchEvaluator.SimilarityToStars(Mathf.Clamp(score, 0, 100) / 100f);
        }

        public static string ResolveDefaultPath()
        {
            string directory = Application.persistentDataPath;
            if (!Application.isEditor)
                return Path.Combine(directory, "justdancelab_leaderboard.json");

            // 仅编辑器里按工程 dataPath 分文件：实际工程与 _unity_test_project 的测试成绩互不影响。
            string dataPath = (Application.dataPath ?? "JustDanceLab").ToLowerInvariant();
            uint hash = 2166136261u;
            for (int i = 0; i < dataPath.Length; i++)
            {
                hash ^= dataPath[i];
                hash *= 16777619u;
            }
            return Path.Combine(directory, "justdancelab_leaderboard_editor_" + hash.ToString("x8") + ".json");
        }

        public void Load()
        {
            entries.Clear();
            if (!File.Exists(filePath)) return;
            try
            {
                string json = File.ReadAllText(filePath);
                DanceLeaderboardFile file = JsonUtility.FromJson<DanceLeaderboardFile>(json);
                if (file == null || file.entries == null) return;
                for (int i = 0; i < file.entries.Length; i++)
                {
                    DanceRunResult entry = file.entries[i];
                    if (entry == null || string.IsNullOrEmpty(entry.songId)) continue;
                    entry.score = Mathf.Clamp(entry.score, 0, 100);
                    entry.stars = Mathf.Clamp(entry.stars, 0, 5);
                    entry.grade = string.IsNullOrEmpty(entry.grade) ? GradeForScore(entry.score) : entry.grade;
                    entries.Add(entry);
                }
            }
            catch (Exception e)
            {
                entries.Clear();
                Debug.LogWarning("[DanceLeaderboard] 读取本地排行榜失败，本次按空榜单处理: " + e.Message);
            }
        }

        public void Save()
        {
            try
            {
                string directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                DanceLeaderboardFile file = new DanceLeaderboardFile
                {
                    version = 1,
                    entries = entries.ToArray()
                };
                File.WriteAllText(filePath, JsonUtility.ToJson(file, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DanceLeaderboard] 保存本地排行榜失败，本次成绩仍可在当前画面查看: " + e.Message);
            }
        }

        public List<DanceRunResult> GetTop(string songId, int maxCount)
        {
            List<DanceRunResult> result = new List<DanceRunResult>();
            if (maxCount <= 0 || string.IsNullOrEmpty(songId)) return result;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].songId == songId) result.Add(entries[i]);
            }
            result.Sort(CompareEntries);
            if (result.Count > maxCount) result.RemoveRange(maxCount, result.Count - maxCount);
            return result;
        }

        /// <summary>没有该曲目成绩时返回 -1；否则返回最高分 0～100。</summary>
        public int BestScore(string songId)
        {
            List<DanceRunResult> top = GetTop(songId, 1);
            return top.Count > 0 ? top[0].score : -1;
        }

        public int CountForSong(string songId)
        {
            int count = 0;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && entries[i].songId == songId) count++;
            return count;
        }

        /// <summary>加入一次成绩并立刻保存；返回该成绩在这首歌全部本地记录里的 1 起始名次。</summary>
        public int Add(DanceRunResult result)
        {
            if (result == null || string.IsNullOrEmpty(result.songId)) return 0;
            result.score = Mathf.Clamp(result.score, 0, 100);
            result.stars = Mathf.Clamp(result.stars, 0, 5);
            if (string.IsNullOrEmpty(result.grade)) result.grade = GradeForScore(result.score);
            if (string.IsNullOrEmpty(result.runId)) result.runId = Guid.NewGuid().ToString("N");
            entries.Add(result);

            List<DanceRunResult> sameSong = new List<DanceRunResult>();
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && entries[i].songId == result.songId) sameSong.Add(entries[i]);
            sameSong.Sort(CompareEntries);

            int rank = sameSong.IndexOf(result) + 1;
            // 每首歌只保留前 50 条，避免本地文件无限增长。
            for (int i = MaxEntriesPerSong; i < sameSong.Count; i++)
                entries.Remove(sameSong[i]);

            Save();
            Debug.Log("[DanceLeaderboard] SCORE_SAVED song=" + result.songId + " score=" + result.score +
                      " rank=" + rank + " entries=" + entries.Count + " file=" + filePath);
            return rank;
        }

        public void ClearAll()
        {
            entries.Clear();
            Save();
        }

        static int CompareEntries(DanceRunResult a, DanceRunResult b)
        {
            int c = b.score.CompareTo(a.score);
            if (c != 0) return c;
            c = b.maxCombo.CompareTo(a.maxCombo);
            if (c != 0) return c;
            c = a.playedAtTicks.CompareTo(b.playedAtTicks); // 同分同连击时，先达成的排名靠前
            if (c != 0) return c;
            return string.CompareOrdinal(a.runId, b.runId);
        }
    }
}
