using System;
using System.Collections.Generic;
using Dance.Scoring;
using UnityEngine;

namespace Dance.Gameplay
{
    public sealed class LocalLeaderboard
    {
        private readonly string _songId;
        private readonly string _storageKey;
        private readonly int _maxEntries;

        public LocalLeaderboard(string songId, int maxEntries = 10)
        {
            if (string.IsNullOrWhiteSpace(songId))
            {
                throw new ArgumentException("A song ID is required.", nameof(songId));
            }

            if (maxEntries <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxEntries));
            }

            _songId = songId;
            _storageKey = "Dance.Leaderboard." + songId;
            _maxEntries = maxEntries;
        }

        public IReadOnlyList<SongResult> Load()
        {
            return LoadEntries();
        }

        public IReadOnlyList<SongResult> Submit(SongResult result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            if (!string.Equals(result.SongId, _songId, StringComparison.Ordinal))
            {
                throw new ArgumentException("The result belongs to a different song.", nameof(result));
            }

            List<SongResult> entries = LoadEntries();
            entries.Add(result);
            entries.Sort(CompareResults);

            if (entries.Count > _maxEntries)
            {
                entries.RemoveRange(_maxEntries, entries.Count - _maxEntries);
            }

            LeaderboardData data = new LeaderboardData { Entries = entries };
            PlayerPrefs.SetString(_storageKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();

            return new List<SongResult>(entries);
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(_storageKey);
            PlayerPrefs.Save();
        }

        private List<SongResult> LoadEntries()
        {
            string json = PlayerPrefs.GetString(_storageKey, string.Empty);

            if (string.IsNullOrEmpty(json))
            {
                return new List<SongResult>();
            }

            LeaderboardData data = JsonUtility.FromJson<LeaderboardData>(json);
            return data?.Entries == null
                ? new List<SongResult>()
                : new List<SongResult>(data.Entries);
        }

        private static int CompareResults(SongResult left, SongResult right)
        {
            int scoreComparison = right.TotalScore.CompareTo(left.TotalScore);
            return scoreComparison != 0
                ? scoreComparison
                : left.CompletedAtUtcTicks.CompareTo(right.CompletedAtUtcTicks);
        }

        [Serializable]
        private sealed class LeaderboardData
        {
            public List<SongResult> Entries;
        }
    }
}
