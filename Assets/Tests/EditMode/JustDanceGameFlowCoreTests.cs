using System;
using System.Collections.Generic;
using Dance.Contracts;
using Dance.Gameplay;
using Dance.Scoring;
using JustDanceLab.NeonDemo;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using UnityEngine.TestTools;

namespace Dance.Tests
{
    public sealed class JustDanceGameFlowCoreTests
    {
        [Test]
        public void ToRunResult_CoreResult_MapsAccuracyCountsAndTimestamp()
        {
            SongResult result = new SongResult
            {
                SongId = "dance_01",
                TotalScore = 450,
                Accuracy = 0.9f,
                Rank = "S",
                MaxCombo = 4,
                JudgedCount = 5,
                PerfectCount = 4,
                GoodCount = 1,
                OkCount = 2,
                MissCount = 3,
                CompletedAtUtcTicks = 638123456789000000
            };

            DanceRunResult converted = JustDanceGameFlow.ToRunResult(result, "真实歌曲");

            Assert.That(converted.songId, Is.EqualTo("dance_01"));
            Assert.That(converted.songTitle, Is.EqualTo("真实歌曲"));
            Assert.That(converted.score, Is.EqualTo(90));
            Assert.That(converted.grade, Is.EqualTo("S"));
            Assert.That(converted.maxCombo, Is.EqualTo(4));
            Assert.That(converted.perfectCount, Is.EqualTo(4));
            Assert.That(converted.goodCount, Is.EqualTo(1));
            Assert.That(converted.okCount, Is.EqualTo(2));
            Assert.That(converted.missCount, Is.EqualTo(3));
            Assert.That(converted.playedAtTicks, Is.EqualTo(result.CompletedAtUtcTicks));
            Assert.That(converted.demo, Is.False);
        }

        [Test]
        public void CalculateScoreProgress_UsesSongBeatCount()
        {
            Assert.That(JustDanceGameFlow.CalculateScoreProgress(250, 2000.0, 500.0),
                Is.EqualTo(0.5f).Within(0.00001f));
            Assert.That(JustDanceGameFlow.CalculateScoreProgress(1000, 2000.0, 500.0),
                Is.EqualTo(1.0f));
            Assert.That(JustDanceGameFlow.CalculateScoreProgress(100, 0.0, 500.0),
                Is.Zero);
        }

        [Test]
        public void ToCueChart_ConvertsMillisecondsSkipsUnreliableAndPreservesJointOrder()
        {
            PoseFrame empty = CreateFrame(0.0, 0.0f);
            PoseFrame first = CreateFrame(500.0, 1.0f);
            PoseFrame second = CreateFrame(1000.0, 1.0f);

            CoachCueChart chart = JustDanceGameFlow.ToCueChart(
                new[] { empty, first, second },
                500.0,
                0.75f);

            Assert.That(chart.aspect, Is.EqualTo(0.75f));
            Assert.That(chart.keyframes.Length, Is.EqualTo(2));
            Assert.That(chart.keyframes[0].time, Is.EqualTo(0.5f).Within(0.00001f));
            Assert.That(chart.keyframes[1].time, Is.EqualTo(1.0f).Within(0.00001f));

            for (int i = 0; i < PoseFrame.JointCount; i++)
            {
                Assert.That(chart.keyframes[0].joints[i].x,
                    Is.EqualTo(first.Joints[i].Position.x).Within(0.00001f));
                Assert.That(chart.keyframes[0].joints[i].y,
                    Is.EqualTo(first.Joints[i].Position.y).Within(0.00001f));
                Assert.That(chart.keyframes[0].joints[i].conf, Is.EqualTo(1.0f));
            }
        }

        [Test]
        public void CoachDemoScene_CoreModeSharesOneVideoPlayer()
        {
            Scene scene = EditorSceneManager.OpenScene(
                "Assets/NeonDemo/CoachCueDemo.unity",
                OpenSceneMode.Single);
            JustDanceGameFlow flow = UnityEngine.Object.FindAnyObjectByType<JustDanceGameFlow>();

            Assert.That(scene.IsValid(), Is.True);
            Assert.That(flow, Is.Not.Null);
            Assert.That(flow.useCoreGameplay, Is.True);
            Assert.That(flow.coreController, Is.Not.Null);
            Assert.That(flow.cueStrip, Is.Not.Null);
            Assert.That(flow.cueStrip.scrollSpeed, Is.EqualTo(1.2f).Within(0.00001f));
            Assert.That(flow.cueDemo.cueInterval, Is.EqualTo(2.2f).Within(0.00001f));
            Assert.That(flow.coreStatusRoot, Is.Not.Null);
            Assert.That(flow.coreStatusLabel, Is.Not.Null);
            Assert.That(flow.coreStatusButton, Is.Not.Null);
            Assert.That(flow.coreStatusRoot.activeSelf, Is.False);
            Assert.That(flow.videoBackdrop.defaultClip, Is.Null);
            Assert.That(flow.videoBackdrop.loop, Is.False);
            Assert.That(flow.videoBackdrop.startPlayback, Is.False);
            Assert.That(flow.videoBackdrop.externallyControlled, Is.True);
            Assert.That(flow.coreController.gameObject, Is.SameAs(flow.videoBackdrop.gameObject));

            VideoPlayer[] players = flow.videoBackdrop.GetComponents<VideoPlayer>();
            Assert.That(players.Length, Is.EqualTo(1));
            VisionBackendLauncher backend = flow.coreController.GetComponent<VisionBackendLauncher>();
            Assert.That(backend.StartOnPlay, Is.False);
        }

        [Test]
        public void CoreFailure_DisplaysVisibleErrorPanel()
        {
            EditorSceneManager.OpenScene(
                "Assets/NeonDemo/CoachCueDemo.unity",
                OpenSceneMode.Single);
            JustDanceGameFlow flow = UnityEngine.Object.FindAnyObjectByType<JustDanceGameFlow>();
            LogAssert.Expect(
                LogType.Error,
                new System.Text.RegularExpressions.Regex("核心运行失败.*测试错误"));

            typeof(JustDanceGameFlow)
                .GetMethod(
                    "OnCoreFailure",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(flow, new object[] { "测试错误" });

            Assert.That(flow.coreStatusRoot.activeSelf, Is.True);
            Assert.That(flow.coreStatusLabel.text, Does.Contain("测试错误"));
        }

        [Test]
        public void CoreHealthWarning_DisplaysVisibleStatusPanel()
        {
            EditorSceneManager.OpenScene(
                "Assets/NeonDemo/CoachCueDemo.unity",
                OpenSceneMode.Single);
            JustDanceGameFlow flow = UnityEngine.Object.FindAnyObjectByType<JustDanceGameFlow>();

            typeof(JustDanceGameFlow)
                .GetMethod(
                    "OnCoreHealthChanged",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(flow, new object[] { PoseHealthStatus.FrameStalled, "姿态数据已停滞" });

            Assert.That(flow.coreStatusRoot.activeSelf, Is.True);
            Assert.That(flow.coreStatusLabel.text, Is.EqualTo("姿态数据已停滞"));

            typeof(JustDanceGameFlow)
                .GetMethod(
                    "OnCoreHealthChanged",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(flow, new object[] { PoseHealthStatus.Healthy, "姿态输入正常" });

            Assert.That(flow.coreStatusRoot.activeSelf, Is.True);
            float hideAfter = (float)typeof(JustDanceGameFlow)
                .GetField(
                    "coreStatusHideAfter",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(flow);
            Assert.That(hideAfter, Is.GreaterThanOrEqualTo(Time.unscaledTime + 0.9f));
        }

        private static PoseFrame CreateFrame(double captureTimeMs, float confidence)
        {
            PoseFrame frame = new PoseFrame(captureTimeMs);

            for (int i = 0; i < PoseFrame.JointCount; i++)
            {
                frame.SetJoint(
                    (JointId)i,
                    new Vector2(i / 20.0f, 1.0f - i / 20.0f),
                    confidence);
            }

            return frame;
        }
    }
}
