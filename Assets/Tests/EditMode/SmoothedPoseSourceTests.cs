using System;
using System.Collections.Generic;
using Dance.Contracts;
using Dance.Input;
using NUnit.Framework;
using UnityEngine;

namespace Dance.Tests
{
    public sealed class SmoothedPoseSourceTests
    {
        [Test]
        public void Latest_FirstFrame_KeepsPositionAndTimestamp()
        {
            PoseFrame first = CreateFrame(125.0, new Vector2(0.2f, 0.4f));
            SmoothedPoseSource source = CreateSource(first);

            PoseFrame smoothed = source.Latest;

            Assert.That(smoothed, Is.Not.SameAs(first));
            Assert.That(smoothed.CaptureTimeMs, Is.EqualTo(125.0));
            Assert.That(smoothed.GetJoint(JointId.LeftWrist).Position, Is.EqualTo(new Vector2(0.2f, 0.4f)));
        }

        [Test]
        public void Latest_NewFrame_BlendsOnlyPosition()
        {
            FakePoseSource fake = new FakePoseSource(new[]
            {
                CreateFrame(0.0, Vector2.zero),
                CreateFrame(100.0, new Vector2(1.0f, 2.0f))
            }, framesPerSecond: 10.0);
            SmoothedPoseSource source = new SmoothedPoseSource(fake, newFrameWeight: 0.5f);
            fake.Advance(100.0);
            _ = source.Latest;

            fake.Advance(100.0);
            PoseJoint smoothed = source.Latest.GetJoint(JointId.LeftWrist);

            Assert.That(smoothed.Position, Is.EqualTo(new Vector2(0.5f, 1.0f)));
            Assert.That(smoothed.Confidence, Is.EqualTo(1.0f));
        }

        [Test]
        public void Latest_UnchangedInput_ReturnsCachedFrame()
        {
            SmoothedPoseSource source = CreateSource(CreateFrame(0.0, Vector2.one));

            PoseFrame first = source.Latest;
            PoseFrame second = source.Latest;

            Assert.That(second, Is.SameAs(first));
        }

        [Test]
        public void Latest_LowConfidence_DoesNotUpdateStoredPosition()
        {
            FakePoseSource fake = new FakePoseSource(new[]
            {
                CreateFrame(0.0, Vector2.one),
                CreateFrame(100.0, new Vector2(5.0f, 5.0f), confidence: 0.1f)
            }, framesPerSecond: 10.0);
            SmoothedPoseSource source = new SmoothedPoseSource(fake);
            fake.Advance(100.0);
            _ = source.Latest;

            fake.Advance(100.0);
            PoseJoint smoothed = source.Latest.GetJoint(JointId.LeftWrist);

            Assert.That(smoothed.Position, Is.EqualTo(Vector2.one));
            Assert.That(smoothed.Confidence, Is.EqualTo(0.1f));
        }

        [Test]
        public void Latest_LongCaptureGap_UsesNewPositionDirectly()
        {
            FakePoseSource fake = new FakePoseSource(new[]
            {
                CreateFrame(0.0, Vector2.zero),
                CreateFrame(1000.0, Vector2.one)
            }, framesPerSecond: 10.0);
            SmoothedPoseSource source = new SmoothedPoseSource(
                fake,
                newFrameWeight: 0.5f,
                resetAfterMs: 500.0);
            fake.Advance(100.0);
            _ = source.Latest;

            fake.Advance(100.0);
            PoseJoint smoothed = source.Latest.GetJoint(JointId.LeftWrist);

            Assert.That(smoothed.Position, Is.EqualTo(Vector2.one));
        }

        [Test]
        public void CopyRange_SmoothsFramesInTimestampOrder()
        {
            FakePoseSource fake = new FakePoseSource(new[]
            {
                CreateFrame(0.0, new Vector2(0.0f, 0.0f)),
                CreateFrame(100.0, new Vector2(2.0f, 2.0f)),
                CreateFrame(200.0, new Vector2(4.0f, 4.0f))
            }, framesPerSecond: 10.0);
            SmoothedPoseSource source = new SmoothedPoseSource(fake, newFrameWeight: 0.5f);
            fake.Advance(300.0);
            List<PoseFrame> results = new List<PoseFrame>();

            source.CopyRange(0.0, 200.0, results);

            Assert.That(results.Count, Is.EqualTo(3));
            Assert.That(results[0].GetJoint(JointId.LeftWrist).Position.x, Is.EqualTo(0.0f));
            Assert.That(results[1].GetJoint(JointId.LeftWrist).Position.x, Is.EqualTo(1.0f));
            Assert.That(results[2].GetJoint(JointId.LeftWrist).Position.x, Is.EqualTo(2.5f));
        }

        [Test]
        public void Reset_SameInput_TreatsItAsFirstFrame()
        {
            PoseFrame input = CreateFrame(0.0, Vector2.one);
            SmoothedPoseSource source = CreateSource(input);
            PoseFrame first = source.Latest;

            source.Reset();
            PoseFrame afterReset = source.Latest;

            Assert.That(afterReset, Is.Not.SameAs(first));
            Assert.That(afterReset.GetJoint(JointId.LeftWrist).Position, Is.EqualTo(Vector2.one));
        }

        [Test]
        public void Dispose_OwnedSource_DisposesIt()
        {
            DisposablePoseSource inner = new DisposablePoseSource();
            SmoothedPoseSource source = new SmoothedPoseSource(inner, ownsSource: true);

            source.Dispose();

            Assert.That(inner.IsDisposed, Is.True);
        }

        private static SmoothedPoseSource CreateSource(PoseFrame frame)
        {
            FakePoseSource fake = new FakePoseSource(new[] { frame });
            fake.Advance(100.0);
            return new SmoothedPoseSource(fake);
        }

        private static PoseFrame CreateFrame(
            double captureTimeMs,
            Vector2 position,
            float confidence = 1.0f)
        {
            PoseFrame frame = new PoseFrame(captureTimeMs);
            frame.SetJoint(JointId.LeftWrist, position, confidence);
            return frame;
        }

        private sealed class DisposablePoseSource : IPoseSource, IDisposable
        {
            public PoseFrame Latest => null;
            public bool IsDisposed { get; private set; }

            public void CopyRange(
                double fromCaptureMs,
                double toCaptureMs,
                List<PoseFrame> results)
            {
                results.Clear();
            }

            public void Dispose()
            {
                IsDisposed = true;
            }
        }
    }
}
