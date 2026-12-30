import cv2
import socket


class CameraPreviewSender:
    def __init__(self, host="127.0.0.1", port=5056, width=320, height=180, quality=60):
        if port < 1 or port > 65535:
            raise ValueError("预览端口必须在1到65535之间")
        if width < 1 or height < 1:
            raise ValueError("预览尺寸必须大于0")
        if not 1 <= quality <= 100:
            raise ValueError("JPEG质量必须在1到100之间")

        self.address = (host, port)
        self.width = width
        self.height = height
        self.quality = quality
        self.sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)

    def send(self, image):
        if image is None or image.size == 0:
            raise ValueError("预览图像为空")

        preview = cv2.resize(
            image,
            (self.width, self.height),
            interpolation=cv2.INTER_AREA
        )
        success, encoded = cv2.imencode(
            ".jpg",
            preview,
            [cv2.IMWRITE_JPEG_QUALITY, self.quality]
        )

        if not success:
            raise ValueError("预览图像编码失败")

        data = encoded.tobytes()

        if len(data) > 65507:
            raise ValueError("预览数据超过UDP单包大小限制")

        return self.sock.sendto(data, self.address)

    def close(self):
        self.sock.close()

    def __enter__(self):
        return self

    def __exit__(self, exc_type, exc_value, traceback):
        self.close()
