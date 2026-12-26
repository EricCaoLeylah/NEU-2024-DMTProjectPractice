using System;
using System.IO;
using System.Reflection;
using System.Threading;
using Dance.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Dance.Tests
{
    public sealed class VisionBackendLauncherTests
    {
        private string _testDirectory;
        private string _backendDirectory;
        private GameObject _gameObject;
        private VisionBackendLauncher _launcher;

        [SetUp]
        public void SetUp()
        {
            _testDirectory = Path.Combine(
                Path.GetTempPath(),
                "DanceVisionBackendLauncherTests",
                Guid.NewGuid().ToString("N"));
            _backendDirectory = Path.Combine(_testDirectory, "PoseBackend");
            string mainDirectory = Path.Combine(_backendDirectory, "src", "live");
            Directory.CreateDirectory(mainDirectory);
            File.WriteAllText(
                Path.Combine(mainDirectory, "main.py"),
                "import sys\nprint('backend-ready', flush=True)\nprint('backend-error', file=sys.stderr, flush=True)\n");
            _gameObject = new GameObject("VisionBackendLauncherTests");
            _launcher = _gameObject.AddComponent<VisionBackendLauncher>();
            _launcher.StartOnPlay = false;
            _launcher.BackendDirectory = _backendDirectory;
            _launcher.PythonExecutable = "python";
        }

        [TearDown]
        public void TearDown()
        {
            _launcher?.StopBackend();

            if (_gameObject != null)
            {
                UnityEngine.Object.DestroyImmediate(_gameObject);
            }

            if (Directory.Exists(_testDirectory))
            {
                Directory.Delete(_testDirectory, true);
            }
        }

        [Test]
        public void ResolveBackendDirectory_EditorDataPath_UsesProjectRoot()
        {
            string projectRoot = Path.Combine(_testDirectory, "Dance");
            string dataPath = Path.Combine(projectRoot, "Assets");

            string resolved = VisionBackendLauncher.ResolveBackendDirectory(dataPath, "PoseBackend");

            Assert.That(resolved, Is.EqualTo(Path.GetFullPath(Path.Combine(projectRoot, "PoseBackend"))));
        }

        [Test]
        public void ResolveBackendDirectory_PlayerDataPath_UsesExecutableDirectory()
        {
            string playerDirectory = Path.Combine(_testDirectory, "Build");
            string dataPath = Path.Combine(playerDirectory, "Dance_Data");

            string resolved = VisionBackendLauncher.ResolveBackendDirectory(dataPath, "PoseBackend");

            Assert.That(resolved, Is.EqualTo(Path.GetFullPath(Path.Combine(playerDirectory, "PoseBackend"))));
        }

        [Test]
        public void ResolveBackendDirectory_AbsoluteOverride_ReturnsAbsolutePath()
        {
            string resolved = VisionBackendLauncher.ResolveBackendDirectory(
                Path.Combine(_testDirectory, "Dance", "Assets"),
                _backendDirectory);

            Assert.That(resolved, Is.EqualTo(Path.GetFullPath(_backendDirectory)));
        }

        [Test]
        public void StartBackend_RunningBackend_KeepsOriginalProcess()
        {
            File.WriteAllText(
                Path.Combine(_backendDirectory, "src", "live", "main.py"),
                "import time\ntime.sleep(30)\n");
            _launcher.StartBackend();
            int processId = _launcher.ProcessId;

            _launcher.StartBackend();

            Assert.That(_launcher.ProcessId, Is.EqualTo(processId));
            Assert.That(_launcher.IsRunning, Is.True);
        }

        [Test]
        public void StopBackend_RunningBackend_StopsProcess()
        {
            File.WriteAllText(
                Path.Combine(_backendDirectory, "src", "live", "main.py"),
                "import time\ntime.sleep(30)\n");
            _launcher.StartBackend();

            _launcher.StopBackend();

            Assert.That(_launcher.IsRunning, Is.False);
            Assert.That(_launcher.ProcessId, Is.Zero);
        }

        [Test]
        public void Update_BackendEvents_DispatchesOnCallerThread()
        {
            string output = null;
            string error = null;
            int? exitCode = null;
            int callbackThreadId = 0;
            _launcher.OutputReceived += line =>
            {
                output = line;
                callbackThreadId = Thread.CurrentThread.ManagedThreadId;
            };
            _launcher.ErrorReceived += line => error = line;
            _launcher.Exited += code => exitCode = code;
            _launcher.StartBackend();

            bool received = SpinWait.SpinUntil(() =>
            {
                InvokeUpdate();
                return output != null && error != null && exitCode.HasValue;
            }, 5000);

            Assert.That(received, Is.True);
            Assert.That(output, Is.EqualTo("backend-ready"));
            Assert.That(error, Is.EqualTo("backend-error"));
            Assert.That(exitCode, Is.Zero);
            Assert.That(callbackThreadId, Is.EqualTo(Thread.CurrentThread.ManagedThreadId));
        }

        [Test]
        public void Destroy_BackendRunning_StopsProcess()
        {
            File.WriteAllText(
                Path.Combine(_backendDirectory, "src", "live", "main.py"),
                "import time\ntime.sleep(30)\n");
            _launcher.StartBackend();

            InvokeLifecycleMethod("OnDestroy");

            Assert.That(_launcher.IsRunning, Is.False);
            Assert.That(_launcher.ProcessId, Is.Zero);
        }

        private void InvokeUpdate()
        {
            InvokeLifecycleMethod("Update");
        }

        private void InvokeLifecycleMethod(string methodName)
        {
            typeof(VisionBackendLauncher)
                .GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_launcher, null);
        }
    }
}
