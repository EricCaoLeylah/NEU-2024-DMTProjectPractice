using System.Collections.Generic;
using Dance.Contracts;
using Dance.Input;
using NUnit.Framework;

namespace Dance.Tests
{
    public sealed class FakePoseSourceTests
    {
        [Test]
        public void Advance_BeforeFirstInterval_HasNoFrame()
        {
            FakePoseSource source = new FakePoseSource(CreateFrames(1), 10.0);

            source.Advance(50.0);

            Assert.That(source.Latest, Is.Null);
            Assert.That(source.EmittedFrameCount, Is.Zero);
        }

        [Test]
        public void Advance_ReachingInterval_EmitsFrame()
        {
            PoseFrame[] frames = CreateFrames(1);
            FakePoseSource source = new FakePoseSource(frames, 10.0);

            source.Advance(100.0);

            Assert.That(source.Latest, Is.SameAs(frames[0]));
            Assert.That(source.EmittedFrameCount, Is.EqualTo(1));
            Assert.That(source.HasFinished, Is.True);
        }

        [Test]
        public void Advance_LargeDelta_KeepsConfiguredRecentFrames()
        {
            PoseFrame[] frames = CreateFrames(4);
            FakePoseSource source = new FakePoseSource(
                frames,
                framesPerSecond: 10.0,
                maxRecentFrames: 2);
            List<PoseFrame> results = new List<PoseFrame>();

            source.Advance(400.0);
            source.CopyRange(double.MinValue, double.MaxValue, results);

            Assert.That(source.EmittedFrameCount, Is.EqualTo(4));
            Assert.That(results.Count, Is.EqualTo(2));
            Assert.That(results[0], Is.SameAs(frames[2]));
            Assert.That(results[1], Is.SameAs(frames[3]));
        }

        [Test]
        public void CopyRange_UsesInclusiveCaptureTimeBounds()
        {
            PoseFrame[] frames = CreateFrames(3);
            FakePoseSource source = new FakePoseSource(frames, 10.0);
            List<PoseFrame> results = new List<PoseFrame>();

            source.Advance(300.0);
            source.CopyRange(100.0, 200.0, results);

            Assert.That(results.Count, Is.EqualTo(2));
            Assert.That(results[0], Is.SameAs(frames[1]));
            Assert.That(results[1], Is.SameAs(frames[2]));
        }

        [Test]
        public void Advance_WhenLooping_RepeatsFrames()
        {
            PoseFrame[] frames = CreateFrames(2);
            FakePoseSource source = new FakePoseSource(
                frames,
                framesPerSecond: 10.0,
                loop: true);

            source.Advance(400.0);

            Assert.That(source.EmittedFrameCount, Is.EqualTo(4));
            Assert.That(source.Latest, Is.SameAs(frames[1]));
            Assert.That(source.HasFinished, Is.False);
        }

        private static PoseFrame[] CreateFrames(int count)
        {
            PoseFrame[] frames = new PoseFrame[count];

            for (int i = 0; i < count; i++)
            {
                frames[i] = new PoseFrame(i * 100.0);
            }

            return frames;
        }
    }
}
