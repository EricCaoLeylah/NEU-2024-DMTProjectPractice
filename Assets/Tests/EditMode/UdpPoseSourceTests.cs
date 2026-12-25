using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Dance.Contracts;
using Dance.Input;
using NUnit.Framework;

namespace Dance.Tests
{
    public sealed class UdpPoseSourceTests
    {
        [Test]
        public void Constructor_DefaultPort_MatchesVisionBackend()
        {
            using (UdpPoseSource source = new UdpPoseSource())
            {
                Assert.That(source.Port, Is.EqualTo(5055));
            }
        }

        [Test]
        public void Receive_ValidDatagram_PublishesFrameAndHistory()
        {
            using (UdpPoseSource source = new UdpPoseSource(port: 0, maxRecentFrames: 2))
            {
                source.Start();
                Send(source.BoundPort, PoseJsonParserTests.CreatePacket());

                Assert.That(
                    WaitUntil(() => source.ReceivedFrameCount == 1),
                    Is.True,
                    source.LastError);

                PoseFrame frame = source.Latest;
                Assert.That(frame, Is.Not.Null);
                Assert.That(frame.CaptureTimeMs, Is.EqualTo(1234.0));
                Assert.That(frame.GetJoint(JointId.LeftWrist).Confidence, Is.EqualTo(0.9f));

                List<PoseFrame> results = new List<PoseFrame>();
                source.CopyRange(1234.0, 1234.0, results);
                Assert.That(results.Count, Is.EqualTo(1));
                Assert.That(results[0], Is.SameAs(frame));
            }
        }

        [Test]
        public void Receive_MalformedDatagram_CountsInvalidPacket()
        {
            using (UdpPoseSource source = new UdpPoseSource(port: 0))
            {
                source.Start();
                Send(source.BoundPort, "{broken");

                Assert.That(
                    WaitUntil(() => source.InvalidPacketCount == 1),
                    Is.True,
                    source.LastError);
                Assert.That(source.Latest, Is.Null);
                Assert.That(source.ReceivedFrameCount, Is.Zero);
            }
        }

        private static void Send(int port, string json)
        {
            using (UdpClient sender = new UdpClient(AddressFamily.InterNetwork))
            {
                sender.Connect(IPAddress.Loopback, port);
                byte[] payload = Encoding.UTF8.GetBytes(json);
                sender.Send(payload, payload.Length);
            }
        }

        private static bool WaitUntil(Func<bool> condition)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();

            while (stopwatch.ElapsedMilliseconds < 3000)
            {
                if (condition())
                {
                    return true;
                }

                Thread.Sleep(10);
            }

            return condition();
        }
    }
}
