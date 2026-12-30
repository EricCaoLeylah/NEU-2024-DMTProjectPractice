import sys
import unittest
from pathlib import Path
from unittest import mock

import cv2
import numpy as np

PROJECT_ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(PROJECT_ROOT))

from src.live import camera as camera_module
from src.live.camera import Camera, CameraConfig, CameraError


class FakeCapture:
    def __init__(self, backend_name, successful_frames=0, opened=True):
        self.backend_name = backend_name
        self.successful_frames = successful_frames
        self.opened = opened
        self.released = False

    def isOpened(self):
        return self.opened

    def set(self, *_):
        return True

    def read(self):
        if self.successful_frames > 0:
            self.successful_frames -= 1
            image = np.zeros((2, 2, 3), dtype=np.uint8)
            return True, image

        return False, None

    def release(self):
        self.released = True

    def getBackendName(self):
        return self.backend_name


class CameraFallbackTests(unittest.TestCase):
    def test_auto_backend_falls_back_after_msmf_read_failure(self):
        broken = FakeCapture("MSMF")
        working = FakeCapture("DSHOW", successful_frames=2)

        with mock.patch.object(
            camera_module.cv2,
            "VideoCapture",
            side_effect=[broken, working]
        ) as video_capture:
            with Camera(CameraConfig(read_attempts=2)) as camera:
                frame = camera.read()
                self.assertEqual(camera.backend_name, "DSHOW")
                self.assertEqual(frame.number, 1)

        self.assertTrue(broken.released)
        self.assertTrue(working.released)
        self.assertEqual(
            video_capture.call_args_list,
            [mock.call(0, cv2.CAP_MSMF), mock.call(0, cv2.CAP_DSHOW)]
        )

    def test_working_first_backend_does_not_open_another_camera(self):
        working = FakeCapture("MSMF", successful_frames=2)

        with mock.patch.object(
            camera_module.cv2,
            "VideoCapture",
            return_value=working
        ) as video_capture:
            with Camera(CameraConfig(read_attempts=2)) as camera:
                frame = camera.read()
                self.assertEqual(frame.number, 1)

        video_capture.assert_called_once_with(0, cv2.CAP_MSMF)

    def test_explicit_backend_does_not_fall_back(self):
        broken = FakeCapture("DSHOW")

        with mock.patch.object(
            camera_module.cv2,
            "VideoCapture",
            return_value=broken
        ) as video_capture:
            camera = Camera(
                CameraConfig(backend=cv2.CAP_DSHOW, read_attempts=1)
            )

            with self.assertRaises(CameraError):
                camera.open()

        video_capture.assert_called_once_with(0, cv2.CAP_DSHOW)
        self.assertTrue(broken.released)


if __name__ == "__main__":
    unittest.main()
