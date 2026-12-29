using System;
using System.Collections.Generic;
using System.IO;
using Dance.Contracts;
using Dance.Gameplay.Songs;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Dance.Tests
{
    public sealed class PoseChartLoaderTests
    {
        [Test]
        public void FromJson_ValidChart_PreservesTimesAndJointOrder()
        {
            PoseFrame first = CreateFrame(0.0);
            PoseFrame second = CreateFrame(100.0);
            string json = CreateChartJson(first, second);

            IReadOnlyList<PoseFrame> frames = PoseChartLoader.FromJson(json);

            Assert.That(frames.Count, Is.EqualTo(2));
            Assert.That(frames[0].CaptureTimeMs, Is.Zero);
            Assert.That(frames[1].CaptureTimeMs, Is.EqualTo(100.0));

            for (int i = 0; i < PoseFrame.JointCount; i++)
            {
                PoseJoint joint = frames[0].GetJoint((JointId)i);
                Assert.That(joint.Position.x, Is.EqualTo(first.Joints[i].Position.x).Within(0.00001f));
                Assert.That(joint.Position.y, Is.EqualTo(first.Joints[i].Position.y).Within(0.00001f));
                Assert.That(joint.Confidence, Is.EqualTo(1.0f));
            }
        }

        [Test]
        public void Load_MissingFile_ThrowsWithPath()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "chart.json");

            FileNotFoundException exception = Assert.Throws<FileNotFoundException>(
                () => PoseChartLoader.Load(path));
            Assert.That(exception.FileName, Is.EqualTo(path));
        }

        [Test]
        public void FromJson_MalformedOrEmptyChart_Throws()
        {
            Assert.Throws<InvalidDataException>(() => PoseChartLoader.FromJson("{not json"));
            Assert.Throws<InvalidDataException>(() => PoseChartLoader.FromJson("{}"));
            Assert.Throws<InvalidDataException>(() => PoseChartLoader.FromJson("{\"Frames\":[]}"));
        }

        [Test]
        public void FromJson_MissingTimestamp_Throws()
        {
            JObject root = JObject.Parse(CreateChartJson(CreateFrame(0.0)));
            root["Frames"][0]["CaptureTimeMs"] = null;

            Assert.Throws<InvalidDataException>(
                () => PoseChartLoader.FromJson(root.ToString(Formatting.None)));
        }

        [Test]
        public void FromJson_WrongJointCount_Throws()
        {
            PoseFrame frame = CreateFrame(0.0);
            Array.Resize(ref frame.Joints, PoseFrame.JointCount - 1);

            Assert.Throws<InvalidDataException>(
                () => PoseChartLoader.FromJson(CreateChartJson(frame)));
        }

        [Test]
        public void FromJson_NonFiniteNumber_Throws()
        {
            JObject nanRoot = JObject.Parse(CreateChartJson(CreateFrame(0.0)));
            nanRoot["Frames"][0]["CaptureTimeMs"] = double.NaN;
            JObject infinityRoot = JObject.Parse(CreateChartJson(CreateFrame(0.0)));
            infinityRoot["Frames"][0]["Joints"][0]["Confidence"] = double.PositiveInfinity;

            Assert.Throws<InvalidDataException>(
                () => PoseChartLoader.FromJson(nanRoot.ToString(Formatting.None)));
            Assert.Throws<InvalidDataException>(
                () => PoseChartLoader.FromJson(infinityRoot.ToString(Formatting.None)));
        }

        [Test]
        public void FromJson_InvalidConfidenceOrPosition_Throws()
        {
            PoseFrame lowConfidence = CreateFrame(0.0);
            lowConfidence.SetJoint(JointId.LeftShoulder, new Vector2(0.5f, 0.5f), -0.1f);
            PoseFrame invalidPosition = CreateFrame(0.0);
            invalidPosition.SetJoint(JointId.LeftShoulder, new Vector2(1.1f, 0.5f), 1.0f);

            Assert.Throws<InvalidDataException>(
                () => PoseChartLoader.FromJson(CreateChartJson(lowConfidence)));
            Assert.Throws<InvalidDataException>(
                () => PoseChartLoader.FromJson(CreateChartJson(invalidPosition)));
        }

        [Test]
        public void FromJson_DuplicateOrDescendingTimes_Throws()
        {
            Assert.Throws<InvalidDataException>(() => PoseChartLoader.FromJson(
                CreateChartJson(CreateFrame(100.0), CreateFrame(100.0))));
            Assert.Throws<InvalidDataException>(() => PoseChartLoader.FromJson(
                CreateChartJson(CreateFrame(100.0), CreateFrame(50.0))));
        }

        [Test]
        public void FromJson_NegativeTimestamp_Throws()
        {
            Assert.Throws<InvalidDataException>(
                () => PoseChartLoader.FromJson(CreateChartJson(CreateFrame(-1.0))));
        }

        [Test]
        public void FromJson_ReturnedFrames_AreReadOnly()
        {
            IReadOnlyList<PoseFrame> frames = PoseChartLoader.FromJson(
                CreateChartJson(CreateFrame(0.0)));

            Assert.Throws<NotSupportedException>(
                () => ((IList<PoseFrame>)frames).Add(CreateFrame(100.0)));
        }

        [Test]
        public void FromJson_WithVideoDimensions_ReturnsReferenceAspect()
        {
            JObject root = JObject.Parse(CreateChartJson(CreateFrame(0.0)));
            root["VideoWidth"] = 1080;
            root["VideoHeight"] = 1440;

            PoseChartLoader.FromJson(root.ToString(Formatting.None), out float aspect);

            Assert.That(aspect, Is.EqualTo(0.75f).Within(0.00001f));
        }

        [Test]
        public void FromJson_InvalidVideoDimensions_Throws()
        {
            JObject root = JObject.Parse(CreateChartJson(CreateFrame(0.0)));
            root["VideoWidth"] = 0;
            root["VideoHeight"] = 1440;

            Assert.Throws<InvalidDataException>(() =>
                PoseChartLoader.FromJson(root.ToString(Formatting.None), out _));
        }

        private static PoseFrame CreateFrame(double captureTimeMs)
        {
            PoseFrame frame = new PoseFrame(captureTimeMs);

            for (int i = 0; i < PoseFrame.JointCount; i++)
            {
                frame.SetJoint(
                    (JointId)i,
                    new Vector2(i / 20.0f, 1.0f - i / 20.0f),
                    1.0f);
            }

            return frame;
        }

        private static string CreateChartJson(params PoseFrame[] frames)
        {
            return JsonUtility.ToJson(new ChartData { Frames = frames });
        }

        [Serializable]
        private sealed class ChartData
        {
            public PoseFrame[] Frames;
        }
    }
}
