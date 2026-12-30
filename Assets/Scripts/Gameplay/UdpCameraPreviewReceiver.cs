using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Dance.Gameplay
{
    public sealed class UdpCameraPreviewReceiver : IDisposable
    {
        private readonly object _sync = new object();
        private UdpClient _client;
        private Thread _receiveThread;
        private byte[] _latest;
        private volatile bool _stopRequested;
        private long _receivedFrameCount;
        private long _invalidPacketCount;

        public UdpCameraPreviewReceiver(int port = 5056)
        {
            if (port < 0 || port > 65535)
                throw new ArgumentOutOfRangeException(nameof(port));

            Port = port;
        }

        public int Port { get; }

        public int BoundPort
        {
            get
            {
                lock (_sync)
                {
                    return _client?.Client.LocalEndPoint is IPEndPoint endPoint ? endPoint.Port : 0;
                }
            }
        }

        public bool IsRunning
        {
            get
            {
                lock (_sync)
                {
                    return _receiveThread != null;
                }
            }
        }

        public long ReceivedFrameCount => Interlocked.Read(ref _receivedFrameCount);
        public long InvalidPacketCount => Interlocked.Read(ref _invalidPacketCount);

        public void Start()
        {
            lock (_sync)
            {
                if (_receiveThread != null)
                    return;

                _stopRequested = false;
                UdpClient client = new UdpClient(Port);
                client.Client.ReceiveTimeout = 200;
                _client = client;
                _receiveThread = new Thread(() => ReceiveLoop(client))
                {
                    IsBackground = true,
                    Name = "Dance UDP camera preview receiver"
                };
                _receiveThread.Start();
            }
        }

        public bool TryConsumeLatest(out byte[] jpeg)
        {
            lock (_sync)
            {
                jpeg = _latest;
                _latest = null;
                return jpeg != null;
            }
        }

        public void Stop()
        {
            Thread receiveThread;
            UdpClient client;

            lock (_sync)
            {
                _stopRequested = true;
                receiveThread = _receiveThread;
                client = _client;
                _receiveThread = null;
                _client = null;
                _latest = null;
            }

            client?.Close();

            if (receiveThread != null &&
                receiveThread != Thread.CurrentThread &&
                receiveThread.IsAlive)
                receiveThread.Join(1000);
        }

        public void Dispose()
        {
            Stop();
            GC.SuppressFinalize(this);
        }

        private void ReceiveLoop(UdpClient client)
        {
            while (!_stopRequested)
            {
                try
                {
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] packet = client.Receive(ref remote);

                    if (IsJpeg(packet))
                    {
                        lock (_sync)
                        {
                            _latest = packet;
                        }

                        Interlocked.Increment(ref _receivedFrameCount);
                    }
                    else
                    {
                        Interlocked.Increment(ref _invalidPacketCount);
                    }
                }
                catch (SocketException exception)
                {
                    if (_stopRequested || exception.SocketErrorCode == SocketError.OperationAborted)
                        break;
                    if (exception.SocketErrorCode == SocketError.TimedOut)
                        continue;

                    Thread.Sleep(100);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
            }
        }

        private static bool IsJpeg(byte[] packet)
        {
            return packet != null && packet.Length >= 4 &&
                   packet[0] == 0xFF && packet[1] == 0xD8 &&
                   packet[packet.Length - 2] == 0xFF && packet[packet.Length - 1] == 0xD9;
        }
    }
}
