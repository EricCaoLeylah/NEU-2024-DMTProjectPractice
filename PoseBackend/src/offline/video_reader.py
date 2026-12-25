"""
文件名称：video_reader.py

所属模块：离线舞蹈谱面生成系统

主要功能：
1. 打开本地舞蹈视频
2. 获取视频宽度和高度
3. 获取视频帧率
4. 获取视频总帧数
5. 计算视频时长
6. 逐帧读取视频
7. 获取每帧时间戳
8. 判断视频方向
9. 自动释放视频资源
"""

import cv2
import math

from pathlib import Path
from dataclasses import dataclass


# ==========================================
# 1. 视频读取异常
# ==========================================

class VideoReaderError(RuntimeError):

    pass


# ==========================================
# 2. 视频基本信息
# ==========================================

@dataclass(frozen=True)
class VideoInfo:

    # 文件路径
    path: Path

    # 视频宽度
    width: int

    # 视频高度
    height: int

    # 视频帧率
    fps: float

    # 视频元数据中的总帧数
    frame_count: int

    # 估算视频时长，单位毫秒
    duration_ms: float

    @property
    def aspect_ratio(self):
        """
        视频宽高比
        """

        return self.width / self.height

    @property
    def is_vertical(self):
        """
        判断是否为竖屏视频
        """

        return self.height > self.width

    @property
    def duration_seconds(self):
        """
        视频时长，单位秒
        """

        return self.duration_ms / 1000

    @property
    def frame_interval_ms(self):
        """
        相邻两帧的平均时间间隔
        """

        return 1000 / self.fps


# ==========================================
# 3. 单帧视频数据
# ==========================================

@dataclass(frozen=True)
class VideoFrame:

    # 当前帧图像
    image: object

    # 当前帧编号，从0开始
    index: int

    # 当前帧时间戳，单位毫秒
    timestamp_ms: int

    # 是否采用帧率估算时间戳
    estimated_timestamp: bool


# ==========================================
# 4. 视频读取器
# ==========================================

class VideoReader:

    def __init__(self, video_path):

        # 保存视频文件路径
        self.video_path = Path(video_path).resolve()

        # OpenCV视频读取对象
        self._capture = None

        # 视频信息
        self.info = None

        # 当前帧编号
        self._frame_index = 0

        # 上一帧时间戳
        self._last_timestamp_ms = -1

        # 视频原始起始时间戳
        self._first_raw_ms = None

        # 时间戳估算次数
        self.estimated_count = 0

    def open(self):
        """
        打开视频并读取基本信息
        """

        # 避免重复打开
        if self._capture is not None:

            return self

        # 检查视频文件是否存在
        if not self.video_path.is_file():

            raise FileNotFoundError(
                f"未找到视频文件：{self.video_path}"
            )

        try:

            # 创建视频读取对象
            self._capture = cv2.VideoCapture(
                str(self.video_path)
            )

            # 判断视频是否打开成功
            if not self._capture.isOpened():

                raise VideoReaderError(
                    f"无法打开视频：{self.video_path}"
                )

            # 获取视频图像宽度
            width = int(
                self._capture.get(
                    cv2.CAP_PROP_FRAME_WIDTH
                )
            )

            # 获取视频图像高度
            height = int(
                self._capture.get(
                    cv2.CAP_PROP_FRAME_HEIGHT
                )
            )

            # 获取视频平均帧率
            fps = self._capture.get(
                cv2.CAP_PROP_FPS
            )

            # 获取视频元数据中的总帧数
            frame_count_value = self._capture.get(
                cv2.CAP_PROP_FRAME_COUNT
            )

            if math.isfinite(frame_count_value):

                frame_count = max(
                    0,
                    int(frame_count_value)
                )

            else:

                frame_count = 0

            # 检查视频参数
            if width <= 0 or height <= 0:

                raise VideoReaderError(
                    "无法正确读取视频分辨率"
                )

            if not math.isfinite(fps) or fps <= 0:

                raise VideoReaderError(
                    "无法正确读取视频帧率"
                )

            # 根据元数据估算视频时长
            duration_ms = (
                frame_count / fps
            ) * 1000

            # 创建视频信息对象
            self.info = VideoInfo(

                path=self.video_path,

                width=width,

                height=height,

                fps=fps,

                frame_count=frame_count,

                duration_ms=duration_ms
            )

            # 初始化帧编号及时间戳
            self._frame_index = 0

            self._last_timestamp_ms = -1

            self._first_raw_ms = None

            self.estimated_count = 0

            return self

        except BaseException:

            self.close()

            raise

    def read(self):
        """
        读取下一帧视频

        成功时返回VideoFrame对象
        视频结束或读取失败时返回None
        """

        if self._capture is None:

            raise VideoReaderError(
                "视频尚未打开"
            )

        # 读取视频图像
        success, image = self._capture.read()

        if not success or image is None:

            return None

        # 获取当前帧编号
        index = self._frame_index

        # 获取视频原始时间戳
        raw_ms = self._capture.get(
            cv2.CAP_PROP_POS_MSEC
        )

        # 默认使用视频提供的真实时间戳
        estimated = False

        # 初始化视频起始时间
        if index == 0:

            if math.isfinite(raw_ms) and raw_ms >= 0:

                self._first_raw_ms = raw_ms

            else:

                self._first_raw_ms = 0.0

                estimated = True

            timestamp_ms = 0

        else:

            # 检查时间戳是否有效
            if math.isfinite(raw_ms) and raw_ms >= 0:

                timestamp_ms = round(
                    raw_ms - self._first_raw_ms
                )

            else:

                timestamp_ms = -1

            # 时间戳异常时，采用帧率进行估算
            if timestamp_ms <= self._last_timestamp_ms:

                timestamp_ms = round(
                    index * 1000 / self.info.fps
                )

                estimated = True

            # 确保时间戳严格递增
            timestamp_ms = max(

                timestamp_ms,

                self._last_timestamp_ms + 1
            )

        # 记录估算次数
        if estimated:

            self.estimated_count += 1

        # 更新时间戳
        self._last_timestamp_ms = timestamp_ms

        # 更新帧编号
        self._frame_index += 1

        # 返回单帧视频数据
        return VideoFrame(

            image=image,

            index=index,

            timestamp_ms=timestamp_ms,

            estimated_timestamp=estimated
        )

    def __iter__(self):
        """
        支持使用for循环逐帧读取
        """

        while True:

            frame = self.read()

            if frame is None:

                break

            yield frame

    def close(self):
        """
        释放视频读取资源
        """

        if self._capture is not None:

            self._capture.release()

            self._capture = None

    def __enter__(self):

        return self.open()

    def __exit__(
        self,
        exc_type,
        exc_value,
        traceback
    ):

        self.close()