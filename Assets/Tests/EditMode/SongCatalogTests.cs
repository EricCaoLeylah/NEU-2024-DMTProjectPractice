using System;
using System.Collections.Generic;
using System.IO;
using Dance.Gameplay.Songs;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Dance.Tests
{
    public sealed class SongCatalogTests
    {
        [Test]
        public void FromJson_ValidCatalog_LoadsAndFindsSongsCaseInsensitively()
        {
            SongCatalog catalog = SongCatalog.FromJson(ValidCatalogJson());

            Assert.That(catalog.Songs.Count, Is.EqualTo(1));
            Assert.That(catalog.Songs[0].DisplayName, Is.EqualTo("测试歌曲"));
            Assert.That(catalog.GetById("SONG_01").VideoRelativePath, Is.EqualTo("Songs/song_01/video.mp4"));
            Assert.That(catalog.GetById("song_01").ChartRelativePath, Is.EqualTo("Songs/song_01/chart.json"));
            Assert.That(catalog.TryGetById("missing", out SongDefinition missing), Is.False);
            Assert.That(missing, Is.Null);
        }

        [Test]
        public void Songs_ReturnsReadOnlyList()
        {
            SongCatalog catalog = SongCatalog.FromJson(ValidCatalogJson());
            IList<SongDefinition> songs = (IList<SongDefinition>)catalog.Songs;

            Assert.Throws<NotSupportedException>(() => songs.Add(new SongDefinition()));
        }

        [Test]
        public void Load_MissingFile_ThrowsWithPath()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "catalog.json");

            FileNotFoundException exception = Assert.Throws<FileNotFoundException>(
                () => SongCatalog.Load(path));
            Assert.That(exception.FileName, Is.EqualTo(path));
        }

        [Test]
        public void FromJson_MalformedJson_ThrowsInvalidData()
        {
            Assert.Throws<InvalidDataException>(() => SongCatalog.FromJson("{not json"));
        }

        [Test]
        public void FromJson_EmptyCatalog_Throws()
        {
            Assert.Throws<InvalidDataException>(() => SongCatalog.FromJson("{\"Songs\":[]}"));
            Assert.Throws<InvalidDataException>(() => SongCatalog.FromJson("{}"));
        }

        [Test]
        public void FromJson_DuplicateSongIds_Throws()
        {
            JObject root = JObject.Parse(ValidCatalogJson());
            JArray songs = (JArray)root["Songs"];
            songs.Add(songs[0].DeepClone());

            Assert.Throws<InvalidDataException>(() => SongCatalog.FromJson(root.ToString(Formatting.None)));
        }

        [Test]
        public void FromJson_MissingRequiredField_Throws()
        {
            JObject root = JObject.Parse(ValidCatalogJson());
            root["Songs"][0]["DisplayName"] = null;

            InvalidDataException exception = Assert.Throws<InvalidDataException>(
                () => SongCatalog.FromJson(root.ToString(Formatting.None)));
            Assert.That(exception.Message, Does.Contain("DisplayName"));
        }

        [Test]
        public void FromJson_AbsoluteOrEscapingAssetPath_Throws()
        {
            JObject absoluteRoot = JObject.Parse(ValidCatalogJson());
            absoluteRoot["Songs"][0]["VideoRelativePath"] = Path.GetTempPath() + "video.mp4";
            JObject escapingRoot = JObject.Parse(ValidCatalogJson());
            escapingRoot["Songs"][0]["ChartRelativePath"] = "../chart.json";

            Assert.Throws<InvalidDataException>(
                () => SongCatalog.FromJson(absoluteRoot.ToString(Formatting.None)));
            Assert.Throws<InvalidDataException>(
                () => SongCatalog.FromJson(escapingRoot.ToString(Formatting.None)));
        }

        [Test]
        public void FromJson_InvalidJudgementInterval_Throws()
        {
            JObject root = JObject.Parse(ValidCatalogJson());
            root["Songs"][0]["JudgementIntervalMs"] = -1.0;

            Assert.Throws<InvalidDataException>(
                () => SongCatalog.FromJson(root.ToString(Formatting.None)));
        }

        [Test]
        public void GetById_UnknownSong_ThrowsClearException()
        {
            SongCatalog catalog = SongCatalog.FromJson(ValidCatalogJson());

            KeyNotFoundException exception = Assert.Throws<KeyNotFoundException>(
                () => catalog.GetById("unknown"));
            Assert.That(exception.Message, Does.Contain("unknown"));
        }

        [Test]
        public void ResolveAssetPath_ReturnsContainedFullPath()
        {
            string root = Path.Combine(Path.GetTempPath(), "DanceCatalogTests");

            string result = SongCatalog.ResolveAssetPath(root, "Songs/song_01/chart.json");

            Assert.That(result, Is.EqualTo(Path.GetFullPath(Path.Combine(
                root,
                "Songs/song_01/chart.json"))));
        }

        private static string ValidCatalogJson()
        {
            return JsonConvert.SerializeObject(new
            {
                Songs = new[]
                {
                    new SongDefinition
                    {
                        SongId = "song_01",
                        DisplayName = "测试歌曲",
                        VideoRelativePath = "Songs/song_01/video.mp4",
                        ChartRelativePath = "Songs/song_01/chart.json",
                        CoverRelativePath = "Songs/song_01/cover.png",
                        Difficulty = "Easy",
                        JudgementIntervalMs = 500.0
                    }
                }
            });
        }
    }
}
