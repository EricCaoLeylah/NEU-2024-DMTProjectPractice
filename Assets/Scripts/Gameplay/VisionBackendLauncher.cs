using System;
using System.Collections.Concurrent;
using System.IO;
using UnityEngine;

namespace Dance.Gameplay
{
    public sealed class VisionBackendLauncher : MonoBehaviour
    {
        [SerializeField] private bool _startOnPlay = true;
        [SerializeField] private string _backendDirectory = "PoseBackend";
        [SerializeField] private string _pythonExecutable;
        [SerializeField] private int _port = 5055;

        private readonly ConcurrentQueue<Action> _pendingEvents = new ConcurrentQueue<Action>();
        private VisionBackendProcess _backend;

        public bool StartOnPlay
        {
            get => _startOnPlay;
            set => _startOnPlay = value;
        }

        public string BackendDirectory
        {
            get => _backendDirectory;
            set => _backendDirectory = value;
        }

        public string PythonExecutable
        {
            get => _pythonExecutable;
            set => _pythonExecutable = value;
        }

        public int Port
        {
            get => _port;
            set => _port = value;
        }

        public string ResolvedBackendDirectory => ResolveBackendDirectory(
            Application.dataPath,
            _backendDirectory);

        public bool IsRunning => _backend != null && _backend.IsRunning;
        public int ProcessId => _backend?.ProcessId ?? 0;

        public event Action<string> OutputReceived;
        public event Action<string> ErrorReceived;
        public event Action<int> Exited;

        private void Start()
        {
            if (_startOnPlay)
            {
                StartBackend();
            }
        }

        // TODO: B11 从统一配置读取端口，并同步给 UDP 接收器和姿态调试预览。
        // TODO: B12 将摄像头启动失败、运行中退出和恢复策略接入 PoseSourceHealthMonitor。
        // TODO: B20 验证 Release 包中的 Python 运行时、依赖和后端目录解析。
        public void StartBackend()
        {
            if (IsRunning)
            {
                return;
            }

            StopBackend();
            VisionBackendProcess backend = new VisionBackendProcess(
                ResolvedBackendDirectory,
                _pythonExecutable,
                port: _port);
            backend.OutputReceived += OnOutputReceived;
            backend.ErrorReceived += OnErrorReceived;
            backend.Exited += OnExited;
            _backend = backend;

            try
            {
                backend.Start();
            }
            catch
            {
                StopBackend();
                throw;
            }
        }

        public void StopBackend()
        {
            VisionBackendProcess backend = _backend;
            _backend = null;

            if (backend != null)
            {
                backend.OutputReceived -= OnOutputReceived;
                backend.ErrorReceived -= OnErrorReceived;
                backend.Exited -= OnExited;
                backend.Dispose();
            }

            while (_pendingEvents.TryDequeue(out _))
            {
            }
        }

        public static string ResolveBackendDirectory(string dataPath, string configuredDirectory)
        {
            if (string.IsNullOrWhiteSpace(dataPath))
            {
                throw new ArgumentException("An application data path is required.", nameof(dataPath));
            }

            if (string.IsNullOrWhiteSpace(configuredDirectory))
            {
                throw new ArgumentException("A backend directory is required.", nameof(configuredDirectory));
            }

            if (Path.IsPathRooted(configuredDirectory))
            {
                return Path.GetFullPath(configuredDirectory);
            }

            DirectoryInfo applicationDirectory = Directory.GetParent(Path.GetFullPath(dataPath));

            if (applicationDirectory == null)
            {
                throw new ArgumentException("The application data path must have a parent directory.", nameof(dataPath));
            }

            return Path.GetFullPath(Path.Combine(applicationDirectory.FullName, configuredDirectory));
        }

        private void Update()
        {
            while (_pendingEvents.TryDequeue(out Action pendingEvent))
            {
                pendingEvent();
            }
        }

        private void OnApplicationQuit()
        {
            StopBackend();
        }

        private void OnDestroy()
        {
            StopBackend();
        }

        private void OnOutputReceived(string line)
        {
            _pendingEvents.Enqueue(() => OutputReceived?.Invoke(line));
        }

        private void OnErrorReceived(string line)
        {
            _pendingEvents.Enqueue(() => ErrorReceived?.Invoke(line));
        }

        private void OnExited(int exitCode)
        {
            _pendingEvents.Enqueue(() => Exited?.Invoke(exitCode));
        }
    }
}
