using System;
using System.IO;
using System.Threading;
using Dance.Gameplay;
using NUnit.Framework;

namespace Dance.Tests
{
    public sealed class VisionBackendProcessTests
    {
        private string _backendDirectory;
        private string _mainPath;
        private VisionBackendProcess _backend;

        [SetUp]
        public void SetUp()
        {
            _backendDirectory = Path.Combine(
                Path.GetTempPath(),
                "DanceVisionBackendTests",
                Guid.NewGuid().ToString("N"));
            string mainDirectory = Path.Combine(_backendDirectory, "src", "live");
            Directory.CreateDirectory(mainDirectory);
            _mainPath = Path.Combine(mainDirectory, "main.py");
            File.WriteAllText(
                _mainPath,
                "import time\nprint('backend-ready', flush=True)\ntime.sleep(30)\n");
            _backend = new VisionBackendProcess(_backendDirectory, "python");
        }

        [TearDown]
        public void TearDown()
        {
            _backend?.Dispose();

            if (Directory.Exists(_backendDirectory))
            {
                Directory.Delete(_backendDirectory, true);
            }
        }

        [Test]
        public void Start_ValidBackend_StartsAndReadsOutput()
        {
            using (ManualResetEventSlim outputReceived = new ManualResetEventSlim(false))
            {
                _backend.OutputReceived += line =>
                {
                    if (line == "backend-ready")
                    {
                        outputReceived.Set();
                    }
                };

                _backend.Start();

                Assert.That(outputReceived.Wait(5000), Is.True);
                Assert.That(_backend.IsRunning, Is.True);
                int processId = _backend.ProcessId;
                Assert.That(processId, Is.GreaterThan(0));

                _backend.Start();

                Assert.That(_backend.ProcessId, Is.EqualTo(processId));
            }
        }

        [Test]
        public void Stop_RunningBackend_TerminatesProcess()
        {
            _backend.Start();

            _backend.Stop();

            Assert.That(_backend.IsRunning, Is.False);
            Assert.That(_backend.ProcessId, Is.Zero);
        }

        [Test]
        public void Start_ProcessExits_RaisesExitCode()
        {
            File.WriteAllText(_mainPath, "print('finished', flush=True)\n");

            using (ManualResetEventSlim exited = new ManualResetEventSlim(false))
            {
                int exitCode = -1;
                _backend.Exited += code =>
                {
                    exitCode = code;
                    exited.Set();
                };

                _backend.Start();

                Assert.That(exited.Wait(5000), Is.True);
                Assert.That(exitCode, Is.Zero);
                Assert.That(_backend.IsRunning, Is.False);
            }
        }

        [Test]
        public void Constructor_MissingVirtualEnvironment_Throws()
        {
            Assert.Throws<FileNotFoundException>(
                () => new VisionBackendProcess(_backendDirectory));
        }

        [Test]
        public void Constructor_MissingMainScript_Throws()
        {
            File.Delete(_mainPath);

            Assert.Throws<FileNotFoundException>(
                () => new VisionBackendProcess(_backendDirectory, "python"));
        }

        [Test]
        public void Constructor_PackagedBackend_DoesNotRequirePythonOrMainScript()
        {
            File.Delete(_mainPath);
            File.WriteAllBytes(
                Path.Combine(_backendDirectory, "DanceVisionPose.exe"),
                Array.Empty<byte>());

            VisionBackendProcess backend = new VisionBackendProcess(_backendDirectory);

            Assert.That(backend.UsesPackagedExecutable, Is.True);
        }

        [Test]
        public void Constructor_ExplicitPython_KeepsSourceBackendMode()
        {
            File.WriteAllBytes(
                Path.Combine(_backendDirectory, "DanceVisionPose.exe"),
                Array.Empty<byte>());

            Assert.That(_backend.UsesPackagedExecutable, Is.False);
        }
    }
}
