import socket
import sys
import unittest
from pathlib import Path

import cv2
import numpy as np

PROJECT_ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(PROJECT_ROOT))

from src.live.camera_preview import CameraPreviewSender


class CameraPreviewSenderTests(unittest.TestCase):
    def test_send_produces_decodable_jpeg_datagram(self):
        receiver = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        receiver.bind(("127.0.0.1", 0))
        receiver.settimeout(3.0)

        try:
            with CameraPreviewSender(
                port=receiver.getsockname()[1]
            ) as sender:
                image = np.zeros((720, 1280, 3), dtype=np.uint8)
                image[:, :, 1] = 255
                sent = sender.send(image)

            data, _ = receiver.recvfrom(65507)
            self.assertEqual(sent, len(data))
            self.assertLessEqual(len(data), 65507)
            encoded = np.frombuffer(data, dtype=np.uint8)
            decoded = cv2.imdecode(encoded, cv2.IMREAD_COLOR)
            self.assertEqual(decoded.shape, (180, 320, 3))
        finally:
            receiver.close()


if __name__ == "__main__":
    unittest.main()
