using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Dance.Gameplay.Songs
{
    public sealed class SongCatalog
    {
        public const string DefaultCatalogRelativePath = "Songs/catalog.json";

        private readonly Dictionary<string, SongDefinition> _songsById;

        private SongCatalog(IList<SongDefinition> songs)
        {
            Songs = new ReadOnlyCollection<SongDefinition>(songs);
            _songsById = new Dictionary<string, SongDefinition>(StringComparer.OrdinalIgnoreCase);

            foreach (SongDefinition song in songs)
            {
                _songsById.Add(song.SongId, song);
            }
        }

        public IReadOnlyList<SongDefinition> Songs { get; }

        // TODO: B03 与 A、C 确认歌曲配置字段、难度表示和封面路径约定。
        public static SongCatalog LoadFromStreamingAssets()
        {
            return Load(Path.Combine(
                Application.streamingAssetsPath,
                DefaultCatalogRelativePath));
        }

        public static SongCatalog Load(string catalogPath)
        {
            if (string.IsNullOrWhiteSpace(catalogPath))
            {
                throw new ArgumentException("A catalog path is required.", nameof(catalogPath));
            }

            if (!File.Exists(catalogPath))
            {
                throw new FileNotFoundException("The song catalog was not found.", catalogPath);
            }

            return FromJson(File.ReadAllText(catalogPath));
        }

        public static SongCatalog FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new InvalidDataException("The song catalog is empty.");
            }

            try
            {
                JObject root = JObject.Parse(json);
                JArray songTokens = root["Songs"] as JArray;

                if (songTokens == null)
                {
                    throw new InvalidDataException("The song catalog requires a Songs array.");
                }

                if (songTokens.Count == 0)
                {
                    throw new InvalidDataException("The song catalog contains no songs.");
                }

                List<SongDefinition> songs = new List<SongDefinition>();
                HashSet<string> songIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < songTokens.Count; i++)
                {
                    SongDefinition song = songTokens[i].ToObject<SongDefinition>();
                    ValidateSong(song, i);

                    if (!songIds.Add(song.SongId))
                    {
                        throw new InvalidDataException($"Duplicate song ID: {song.SongId}");
                    }

                    songs.Add(song);
                }

                return new SongCatalog(songs);
            }
            catch (InvalidDataException)
            {
                throw;
            }
            catch (Exception exception) when (IsJsonException(exception))
            {
                throw new InvalidDataException("The song catalog JSON is invalid.", exception);
            }
        }

        public SongDefinition GetById(string songId)
        {
            if (string.IsNullOrWhiteSpace(songId))
            {
                throw new ArgumentException("A song ID is required.", nameof(songId));
            }

            if (!_songsById.TryGetValue(songId, out SongDefinition song))
            {
                throw new KeyNotFoundException($"Song not found: {songId}");
            }

            return song;
        }

        public bool TryGetById(string songId, out SongDefinition song)
        {
            if (string.IsNullOrWhiteSpace(songId))
            {
                song = null;
                return false;
            }

            return _songsById.TryGetValue(songId, out song);
        }

        public static string ResolveAssetPath(string streamingAssetsRoot, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(streamingAssetsRoot))
            {
                throw new ArgumentException("A StreamingAssets root is required.", nameof(streamingAssetsRoot));
            }

            ValidateRelativePath(relativePath, "Asset");
            string root = Path.GetFullPath(streamingAssetsRoot);
            string fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
            string rootPrefix = root.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

            if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Asset path leaves StreamingAssets: {relativePath}");
            }

            return fullPath;
        }

        private static void ValidateSong(SongDefinition song, int index)
        {
            if (song == null)
            {
                throw new InvalidDataException($"Song at index {index} is null.");
            }

            ValidateRequired(song.SongId, nameof(song.SongId));
            ValidateRequired(song.DisplayName, nameof(song.DisplayName));
            ValidateRelativePath(song.VideoRelativePath, nameof(song.VideoRelativePath));
            ValidateRelativePath(song.ChartRelativePath, nameof(song.ChartRelativePath));

            if (!string.IsNullOrWhiteSpace(song.CoverRelativePath))
            {
                ValidateRelativePath(song.CoverRelativePath, nameof(song.CoverRelativePath));
            }

            if (!IsFinite(song.JudgementIntervalMs) || song.JudgementIntervalMs <= 0.0)
            {
                throw new InvalidDataException(
                    $"Song {song.SongId} has an invalid judgement interval.");
            }
        }

        private static void ValidateRequired(string value, string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidDataException($"Song field {fieldName} is required.");
            }
        }

        private static void ValidateRelativePath(string path, string fieldName)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new InvalidDataException($"Song field {fieldName} is required.");
            }

            bool rooted;

            try
            {
                rooted = Path.IsPathRooted(path);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException($"Song field {fieldName} has an invalid path.", exception);
            }

            if (rooted)
            {
                throw new InvalidDataException($"Song field {fieldName} must be a relative path.");
            }

            string[] segments = path.Split('/', '\\');

            foreach (string segment in segments)
            {
                if (segment == "..")
                {
                    throw new InvalidDataException(
                        $"Song field {fieldName} cannot leave its asset directory.");
                }
            }
        }

        private static bool IsJsonException(Exception exception)
        {
            return exception is JsonException ||
                exception is ArgumentException ||
                exception is FormatException ||
                exception is OverflowException ||
                exception is InvalidCastException;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
