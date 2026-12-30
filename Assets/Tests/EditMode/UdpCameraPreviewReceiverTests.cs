using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Dance.Gameplay;
using NUnit.Framework;

namespace Dance.Tests
{
    public sealed class UdpCameraPreviewReceiverTests
    {
        [Test]
        public void Receive_JpegPacket_PublishesLatestFrame()
        {
            using (UdpCameraPreviewReceiver receiver = new UdpCameraPreviewReceiver(port: 0))
            {
                receiver.Start();
                byte[] expected = { 0xFF, 0xD8, 0x01, 0x02, 0xFF, 0xD9 };
                Send(receiver.BoundPort, expected);

                Assert.That(
                    WaitUntil(() => receiver.ReceivedFrameCount == 1),
                    Is.True);

                Assert.That(receiver.TryConsumeLatest(out byte[] actual), Is.True);
                Assert.That(actual, Is.EqualTo(expected));
                Assert.That(receiver.TryConsumeLatest(out _), Is.False);
            }
        }

        [Test]
        public void Receive_NonJpegPacket_CountsInvalidPacket()
        {
            using (UdpCameraPreviewReceiver receiver = new UdpCameraPreviewReceiver(port: 0))
            {
                receiver.Start();
                Send(receiver.BoundPort, new byte[] { 1, 2, 3, 4 });

                Assert.That(
                    WaitUntil(() => receiver.InvalidPacketCount == 1),
                    Is.True);
                Assert.That(receiver.TryConsumeLatest(out _), Is.False);
            }
        }

        [Test]
        public void Stop_Receiver_StopsBackgroundThread()
        {
            UdpCameraPreviewReceiver receiver = new UdpCameraPreviewReceiver(port: 0);
            receiver.Start();

            receiver.Stop();

            Assert.That(receiver.IsRunning, Is.False);
        }

        private static void Send(int port, byte[] payload)
        {
            using (UdpClient sender = new UdpClient(AddressFamily.InterNetwork))
            {
                sender.Connect(IPAddress.Loopback, port);
                sender.Send(payload, payload.Length);
            }
        }

        private static bool WaitUntil(Func<bool> condition)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();

            while (stopwatch.ElapsedMilliseconds < 3000)
            {
                if (condition())
                    return true;

                Thread.Sleep(10);
            }

            return condition();
        }
    }
}
