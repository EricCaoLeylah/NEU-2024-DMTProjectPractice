"""
文件名称：camera.py
模块功能：摄像头采集与管理
所属项目：DanceVision
开发模块：PoseBackend

主要功能：
1. 打开摄像头
2. 设置分辨率和帧率
3. 读取实时图像
4. 获取图像时间戳
5. 处理摄像头异常
6. 释放摄像头资源
"""

import cv2
import sys
import time
from dataclasses import dataclass


# ==========================================
# 1. 摄像头配置
# ==========================================

@dataclass(frozen=True)
class CameraConfig:
    """
    摄像头配置参数
    """

    # 摄像头编号，默认0为电脑自带摄像头
    device: int = 0

    # 目标图像宽度
    width: int = 1280

    # 目标图像高度
    height: int = 720

    # 目标采集帧率
    fps: int = 30

    # 摄像头驱动方式，默认自动选择并在读取失败时回退
    backend: int = cv2.CAP_ANY

    # 单次读取允许的最大尝试次数
    read_attempts: int = 3

    def __post_init__(self):
        """
        检查配置参数是否合法
        """
        if self.device < 0:
            raise ValueError("摄像头编号不能小于0")

        if min(
            self.width,
            self.height,
            self.fps,
            self.read_attempts
        ) < 1:
            raise ValueError("分辨率、帧率及读取次数必须大于0")


# ==========================================
# 2. 定义摄像头异常
# ==========================================

class CameraError(RuntimeError):
    """
    摄像头打开或读取失败时使用的异常
    """
    pass


# ==========================================
# 3. 定义单帧图像的数据结构
# ==========================================

@dataclass(frozen=True)
class CameraFrame:
    """
    保存摄像头采集到的一帧数据
    """

    # OpenCV读取的原始图像
    image: object

    # 当前图像的帧编号
    number: int

    # 图像读取完成时的时间戳，单位为秒
    received_s: float


# ==========================================
# 4. 摄像头管理类
# ==========================================

class Camera:

    def __init__(self, config: CameraConfig = CameraConfig()):
        """
        初始化摄像头对象
        """

        # 保存摄像头配置
        self.config = config

        # 保存OpenCV摄像头对象
        self._capture = None

        # 初始化帧编号
        self._number = 0

    @property
    def backend_name(self):
        if self._capture is None:
            return ""

        try:
            return self._capture.getBackendName()
        except cv2.error:
            return "UNKNOWN"

    def open(self):
        """
        打开摄像头、设置参数并验证能够读取实际画面
        """

        if self._capture is not None:
            return self

        errors = []

        for backend in self._candidate_backends():
            try:
                self._open_backend(backend)
                return self
            except (CameraError, cv2.error) as error:
                errors.append(
                    f"{self._backend_name(backend)}: {error}"
                )
                self.close()
            except BaseException:
                self.close()
                raise

        raise CameraError(
            f"无法从摄像头 {self.config.device} 读取画面。"
            + "；".join(errors)
        )

    def _candidate_backends(self):
        if self.config.backend != cv2.CAP_ANY:
            return (self.config.backend,)

        if sys.platform == "win32":
            return (
                cv2.CAP_MSMF,
                cv2.CAP_DSHOW,
                cv2.CAP_ANY
            )

        return (cv2.CAP_ANY,)

    def _open_backend(self, backend):
        cfg = self.config
        self._capture = cv2.VideoCapture(
            cfg.device,
            backend
        )

        if not self._capture.isOpened():
            raise CameraError("摄像头打开失败")

        self._capture.set(
            cv2.CAP_PROP_FRAME_WIDTH,
            cfg.width
        )
        self._capture.set(
            cv2.CAP_PROP_FRAME_HEIGHT,
            cfg.height
        )
        self._capture.set(
            cv2.CAP_PROP_FPS,
            cfg.fps
        )

        for _ in range(cfg.read_attempts):
            success, image = self._capture.read()

            if success and image is not None and image.size > 0:
                self._number = 0
                return

        raise CameraError(
            f"连续读取摄像头失败{cfg.read_attempts}次"
        )

    @staticmethod
    def _backend_name(backend):
        names = {
            cv2.CAP_ANY: "AUTO",
            cv2.CAP_MSMF: "MSMF",
            cv2.CAP_DSHOW: "DSHOW"
        }
        return names.get(backend, str(backend))

    def read(self) -> CameraFrame:
        """
        读取摄像头的一帧图像

        返回：
            CameraFrame对象
            包含图像、帧编号和时间戳
        """

        # 检查摄像头是否已经打开
        if self._capture is None:
            raise CameraError("请先打开摄像头")

        # 短时间读取失败时进行重试
        for _ in range(self.config.read_attempts):

            # 从摄像头读取图像
            success, image = self._capture.read()

            # 记录图像读取完成时间
            received_s = time.perf_counter()

            # 判断图像是否有效
            if success and image is not None and image.size > 0:

                # 帧编号增加
                self._number += 1

                # 返回当前帧数据
                return CameraFrame(
                    image=image,
                    number=self._number,
                    received_s=received_s
                )

        # 多次读取失败后抛出异常
        raise CameraError(
            f"连续读取摄像头失败"
            f"{self.config.read_attempts}次，"
            f"采集后端：{self.backend_name}"
        )

    def close(self):
        """
        关闭摄像头并释放设备资源
        """

        if self._capture is not None:

            capture = self._capture

            self._capture = None

            capture.release()

    def __enter__(self):
        """
        进入with语句时自动打开摄像头
        """

        return self.open()

    def __exit__(self, exc_type, exc_value, traceback):
        """
        退出with语句时自动释放摄像头
        """

        self.close()