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

    # 摄像头驱动方式，默认自动选择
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

    def open(self):
        """
        打开摄像头并设置参数
        """

        # 如果摄像头已经打开，避免重复打开
        if self._capture is not None:
            return self

        cfg = self.config

        try:
            # 创建摄像头采集对象
            self._capture = cv2.VideoCapture(
                cfg.device,
                cfg.backend
            )

            # 检查摄像头是否成功打开
            if not self._capture.isOpened():
                raise CameraError(
                    f"无法打开摄像头 {cfg.device}，"
                    "请检查设备编号、摄像头权限或占用情况"
                )

            # 设置目标图像宽度
            self._capture.set(
                cv2.CAP_PROP_FRAME_WIDTH,
                cfg.width
            )

            # 设置目标图像高度
            self._capture.set(
                cv2.CAP_PROP_FRAME_HEIGHT,
                cfg.height
            )

            # 设置目标帧率
            self._capture.set(
                cv2.CAP_PROP_FPS,
                cfg.fps
            )

            # 重置帧编号
            self._number = 0

            return self

        except BaseException:
            # 初始化过程中发生异常时释放摄像头
            self.close()
            raise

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
            f"{self.config.read_attempts}次"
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