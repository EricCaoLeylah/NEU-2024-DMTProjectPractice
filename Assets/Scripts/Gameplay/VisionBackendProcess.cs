using System;
using System.Diagnostics;
using System.IO;

namespace Dance.Gameplay
{
    public sealed class VisionBackendProcess : IDisposable
    {
        private readonly object _sync = new object();
        private readonly string _backendDirectory;
        private readonly string _pythonExecutable;
        private readonly string _mainPath;
        private readonly string _host;
        private readonly int _port;
        private readonly bool _usesPackagedExecutable;
        private Process _process;

        public VisionBackendProcess(
            string backendDirectory,
            string pythonExecutable = null,
            string host = "127.0.0.1",
            int port = 5055)
        {
            if (string.IsNullOrWhiteSpace(backendDirectory))
            {
                throw new ArgumentException("A backend directory is required.", nameof(backendDirectory));
            }

            if (string.IsNullOrWhiteSpace(host))
            {
                throw new ArgumentException("A UDP host is required.", nameof(host));
            }

            if (port < 1 || port > 65535)
            {
                throw new ArgumentOutOfRangeException(nameof(port));
            }

            _backendDirectory = Path.GetFullPath(backendDirectory);

            if (!Directory.Exists(_backendDirectory))
            {
                throw new DirectoryNotFoundException(_backendDirectory);
            }

            _mainPath = Path.Combine(_backendDirectory, "src", "live", "main.py");
            string packagedExecutable = Path.Combine(_backendDirectory, "DanceVisionPose.exe");
            _usesPackagedExecutable = string.IsNullOrWhiteSpace(pythonExecutable) &&
                                      File.Exists(packagedExecutable);

            if (!_usesPackagedExecutable && !File.Exists(_mainPath))
            {
                throw new FileNotFoundException("The backend main script was not found.", _mainPath);
            }

            _pythonExecutable = _usesPackagedExecutable
                ? packagedExecutable
                : string.IsNullOrWhiteSpace(pythonExecutable)
                    ? Path.Combine(_backendDirectory, ".venv", "Scripts", "python.exe")
                    : pythonExecutable;

            if (string.IsNullOrWhiteSpace(pythonExecutable) && !File.Exists(_pythonExecutable))
            {
                throw new FileNotFoundException(
                    "The offline backend or virtual environment was not found.",
                    _pythonExecutable);
            }

            _host = host;
            _port = port;
        }

        public bool IsRunning
        {
            get
            {
                lock (_sync)
                {
                    return IsProcessRunning(_process);
                }
            }
        }

        public int ProcessId
        {
            get
            {
                lock (_sync)
                {
                    return IsProcessRunning(_process) ? _process.Id : 0;
                }
            }
        }

        public bool UsesPackagedExecutable => _usesPackagedExecutable;

        public event Action<string> OutputReceived;
        public event Action<string> ErrorReceived;
        public event Action<int> Exited;

        public void Start()
        {
            lock (_sync)
            {
                if (IsProcessRunning(_process))
                {
                    return;
                }

                DisposeProcessLocked();
                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = _pythonExecutable,
                    Arguments = _usesPackagedExecutable
                        ? $"--host {_host} --port {_port} --no-preview"
                        : $"-u \"{_mainPath}\" --host {_host} --port {_port} --no-preview",
                    WorkingDirectory = _backendDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                Process process = new Process
                {
                    StartInfo = startInfo,
                    EnableRaisingEvents = true
                };
                process.OutputDataReceived += OnOutputDataReceived;
                process.ErrorDataReceived += OnErrorDataReceived;
                process.Exited += OnProcessExited;

                try
                {
                    if (!process.Start())
                    {
                        throw new InvalidOperationException("The Python backend could not be started.");
                    }

                    _process = process;
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                }
                catch
                {
                    try
                    {
                        if (!process.HasExited)
                        {
                            process.Kill();
                        }
                    }
                    catch (InvalidOperationException)
                    {
                    }

                    Unsubscribe(process);
                    process.Dispose();
                    _process = null;
                    throw;
                }
            }
        }

        public void Stop()
        {
            Process process;

            lock (_sync)
            {
                process = _process;
                _process = null;
            }

            if (process == null)
            {
                return;
            }

            try
            {
                if (!process.HasExited)
                {
                    process.Kill();

                    if (!process.WaitForExit(3000))
                    {
                        throw new TimeoutException("The Python backend did not stop within 3 seconds.");
                    }
                }
            }
            finally
            {
                Unsubscribe(process);
                process.Dispose();
            }
        }

        public void Dispose()
        {
            Stop();
        }

        private static bool IsProcessRunning(Process process)
        {
            return process != null && !process.HasExited;
        }

        private void DisposeProcessLocked()
        {
            if (_process == null)
            {
                return;
            }

            Unsubscribe(_process);
            _process.Dispose();
            _process = null;
        }

        private void OnOutputDataReceived(object sender, DataReceivedEventArgs args)
        {
            if (args.Data != null)
            {
                OutputReceived?.Invoke(args.Data);
            }
        }

        private void OnErrorDataReceived(object sender, DataReceivedEventArgs args)
        {
            if (args.Data != null)
            {
                ErrorReceived?.Invoke(args.Data);
            }
        }

        private void OnProcessExited(object sender, EventArgs args)
        {
            if (sender is Process process)
            {
                Exited?.Invoke(process.ExitCode);
            }
        }

        private void Unsubscribe(Process process)
        {
            process.OutputDataReceived -= OnOutputDataReceived;
            process.ErrorDataReceived -= OnErrorDataReceived;
            process.Exited -= OnProcessExited;
        }
    }
}
