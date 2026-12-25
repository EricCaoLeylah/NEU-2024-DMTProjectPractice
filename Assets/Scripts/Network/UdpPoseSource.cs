using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Dance.Contracts;

namespace Dance.Input
{
    public sealed class UdpPoseSource : IPoseSource, IDisposable
    {
        private readonly object _sync = new object();
        private readonly int _maxRecentFrames;
        private readonly List<PoseFrame> _recentFrames = new List<PoseFrame>();

        private UdpClient _client;
        private Thread _receiveThread;
        private PoseFrame _latest;
        private string _lastError;
        private volatile bool _stopRequested;
        private long _receivedFrameCount;
        private long _invalidPacketCount;

        public UdpPoseSource(int port = 5005, int maxRecentFrames = 120)
        {
            if (port < 0 || port > 65535)
            {
                throw new ArgumentOutOfRangeException(nameof(port));
            }

            if (maxRecentFrames <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxRecentFrames));
            }

            Port = port;
            _maxRecentFrames = maxRecentFrames;
        }

        public int Port { get; }

        public int BoundPort
        {
            get
            {
                lock (_sync)
                {
                    if (_client?.Client.LocalEndPoint is IPEndPoint endPoint)
                    {
                        return endPoint.Port;
                    }

                    return 0;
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

        public PoseFrame Latest
        {
            get
            {
                lock (_sync)
                {
                    return _latest;
                }
            }
        }

        public string LastError
        {
            get
            {
                lock (_sync)
                {
                    return _lastError;
                }
            }
        }

        public void Start()
        {
            lock (_sync)
            {
                if (_receiveThread != null)
                {
                    return;
                }

                _stopRequested = false;
                _lastError = null;
                UdpClient client = new UdpClient(Port);
                client.Client.ReceiveTimeout = 200;
                _client = client;
                _receiveThread = new Thread(() => ReceiveLoop(client))
                {
                    IsBackground = true,
                    Name = "Dance UDP pose receiver"
                };
                _receiveThread.Start();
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
            }

            client?.Close();

            if (receiveThread != null &&
                receiveThread != Thread.CurrentThread &&
                receiveThread.IsAlive)
            {
                receiveThread.Join(1000);
            }
        }

        public void Dispose()
        {
            Stop();
            GC.SuppressFinalize(this);
        }

        public void CopyRange(
            double fromCaptureMs,
            double toCaptureMs,
            List<PoseFrame> results)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            lock (_sync)
            {
                results.Clear();

                foreach (PoseFrame frame in _recentFrames)
                {
                    if (frame.CaptureTimeMs >= fromCaptureMs &&
                        frame.CaptureTimeMs <= toCaptureMs)
                    {
                        results.Add(frame);
                    }
                }
            }
        }

        private void ReceiveLoop(UdpClient client)
        {
            while (!_stopRequested)
            {
                try
                {
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] packet = client.Receive(ref remote);
                    string json = Encoding.UTF8.GetString(packet);

                    if (PoseJsonParser.TryParse(json, out PoseFrame frame))
                    {
                        AddFrame(frame);
                        Interlocked.Increment(ref _receivedFrameCount);
                    }
                    else
                    {
                        Interlocked.Increment(ref _invalidPacketCount);
                    }
                }
                catch (SocketException exception)
                {
                    if (_stopRequested ||
                        exception.SocketErrorCode == SocketError.OperationAborted)
                    {
                        break;
                    }

                    if (exception.SocketErrorCode == SocketError.TimedOut)
                    {
                        continue;
                    }

                    SetLastError(exception.Message);
                    Thread.Sleep(100);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
            }
        }

        private void AddFrame(PoseFrame frame)
        {
            lock (_sync)
            {
                _latest = frame;
                _recentFrames.Add(frame);

                if (_recentFrames.Count > _maxRecentFrames)
                {
                    _recentFrames.RemoveAt(0);
                }
            }
        }

        private void SetLastError(string message)
        {
            lock (_sync)
            {
                _lastError = message;
            }
        }
    }
}
