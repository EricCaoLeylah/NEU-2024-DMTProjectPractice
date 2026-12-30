"""
文件名称：pose_detector.py
所属项目：PoseBackend

模块功能：
1. 加载MediaPipe人体姿态识别模型
2. 识别人体33个关键点
3. 输出人体关键点坐标及置信度
4. 统计识别耗时
5. 管理模型资源
"""

import cv2
import sys
import time
import mediapipe as mp

from pathlib import Path
from dataclasses import dataclass


# ==========================================
# 1. 获取项目路径
# ==========================================

# 源码运行时向上返回三级目录；冻结运行时从EXE旁读取模型

PROJECT_ROOT = (
    Path(sys.executable).resolve().parent
    if getattr(sys, "frozen", False)
    else Path(__file__).resolve().parents[2]
)

# 模型文件路径
MODEL_PATH = (
    PROJECT_ROOT
    / "models"
    / "pose_landmarker_lite.task"
)


# ==========================================
# 2. 人体姿态识别配置
# ==========================================

@dataclass(frozen=True)
class PoseConfig:

    # 模型文件路径
    model_path: Path = MODEL_PATH

    # 最大识别人数
    num_poses: int = 1

    # 人体检测最低置信度
    min_pose_detection_confidence: float = 0.5

    # 人体存在最低置信度
    min_pose_presence_confidence: float = 0.5

    # 人体追踪最低置信度
    min_tracking_confidence: float = 0.5


# ==========================================
# 3. 单个人体关键点的数据结构
# ==========================================

@dataclass(frozen=True)
class PosePoint:

    # 关键点编号
    index: int

    # 水平方向归一化坐标
    x: float

    # 竖直方向归一化坐标
    y: float

    # 相对深度坐标
    z: float

    # 关键点可见性
    visibility: float

    # 关键点存在置信度
    presence: float


# ==========================================
# 4. 单帧识别结果
# ==========================================

@dataclass(frozen=True)
class PoseResult:

    # 是否识别到人体
    detected: bool

    # 当前人体的关键点列表
    landmarks: list[PosePoint]

    # 当前帧推理耗时，单位毫秒
    inference_ms: float

    # 当前帧时间戳，单位毫秒
    timestamp_ms: int


# ==========================================
# 5. 人体姿态识别类
# ==========================================

class PoseDetector:

    def __init__(self, config: PoseConfig = PoseConfig()):

        # 保存识别配置
        self.config = config

        # 保存模型对象
        self._detector = None

        # 保存上一帧时间戳
        self._last_timestamp = -1

    def open(self):
        """
        加载MediaPipe人体姿态识别模型
        """

        # 避免重复加载
        if self._detector is not None:
            return self

        # 检查模型文件是否存在
        if not self.config.model_path.is_file():

            raise FileNotFoundError(
                f"未找到人体识别模型："
                f"{self.config.model_path}"
            )

        # 获取MediaPipe Tasks接口
        BaseOptions = mp.tasks.BaseOptions

        PoseLandmarker = mp.tasks.vision.PoseLandmarker

        PoseLandmarkerOptions = (
            mp.tasks.vision.PoseLandmarkerOptions
        )

        RunningMode = mp.tasks.vision.RunningMode

        # 创建模型配置
        options = PoseLandmarkerOptions(

            # 指定模型路径
            base_options=BaseOptions(
                model_asset_path=str(
                    self.config.model_path
                )
            ),

            # 使用同步视频识别模式
            running_mode=RunningMode.VIDEO,

            # 最大识别人数
            num_poses=self.config.num_poses,

            # 人体检测阈值
            min_pose_detection_confidence=(
                self.config.min_pose_detection_confidence
            ),

            # 人体存在阈值
            min_pose_presence_confidence=(
                self.config.min_pose_presence_confidence
            ),

            # 人体追踪阈值
            min_tracking_confidence=(
                self.config.min_tracking_confidence
            ),

            # 暂时不使用人体分割功能
            output_segmentation_masks=False
        )

        # 创建人体姿态识别器
        self._detector = (
            PoseLandmarker.create_from_options(options)
        )

        # 初始化时间戳
        self._last_timestamp = -1

        return self

    def detect(self, image, timestamp_ms: int):
        """
        对一帧摄像头图像进行人体识别

        参数：
            image：OpenCV读取的BGR图像
            timestamp_ms：当前帧时间戳，单位毫秒

        返回：
            PoseResult对象
        """

        # 检查模型是否加载
        if self._detector is None:

            raise RuntimeError(
                "人体姿态识别模型尚未加载"
            )

        # MediaPipe视频模式要求时间戳递增
        timestamp_ms = max(
            int(timestamp_ms),
            self._last_timestamp + 1
        )

        self._last_timestamp = timestamp_ms

        # ==================================
        # 6. 图像颜色空间转换
        # ==================================

        # OpenCV默认使用BGR
        # MediaPipe使用RGB

        rgb_image = cv2.cvtColor(
            image,
            cv2.COLOR_BGR2RGB
        )

        # 转换为MediaPipe图像对象
        mp_image = mp.Image(
            image_format=mp.ImageFormat.SRGB,
            data=rgb_image
        )

        # ==================================
        # 7. 执行人体姿态识别
        # ==================================

        # 记录推理开始时间
        start_time = time.perf_counter()

        # 执行模型推理
        result = self._detector.detect_for_video(
            mp_image,
            timestamp_ms
        )

        # 计算模型推理耗时
        inference_ms = (
            time.perf_counter() - start_time
        ) * 1000

        # ==================================
        # 8. 未检测到人体
        # ==================================

        if not result.pose_landmarks:

            return PoseResult(
                detected=False,
                landmarks=[],
                inference_ms=inference_ms,
                timestamp_ms=timestamp_ms
            )

        # ==================================
        # 9. 提取人体关键点
        # ==================================

        # 当前设置为单人模式
        # 因此读取第一个人体的数据

        raw_landmarks = result.pose_landmarks[0]

        # 创建关键点列表
        points = []

        # 遍历人体33个关键点
        for index, point in enumerate(raw_landmarks):

            # 获取关节可见性
            visibility = getattr(
                point,
                "visibility",
                None
            )

            # 获取关节存在置信度
            presence = getattr(
                point,
                "presence",
                None
            )

            # 创建关节数据对象
            pose_point = PosePoint(

                index=index,

                x=float(point.x),

                y=float(point.y),

                z=float(point.z),

                visibility=(
                    float(visibility)
                    if visibility is not None
                    else 0.0
                ),

                presence=(
                    float(presence)
                    if presence is not None
                    else 0.0
                )
            )

            # 加入关键点列表
            points.append(pose_point)

        # 返回识别结果
        return PoseResult(
            detected=True,
            landmarks=points,
            inference_ms=inference_ms,
            timestamp_ms=timestamp_ms
        )

    def close(self):
        """
        释放人体识别模型资源
        """

        if self._detector is not None:

            detector = self._detector

            self._detector = None

            detector.close()

    def __enter__(self):
        """
        进入with语句时自动加载模型
        """

        return self.open()

    def __exit__(
        self,
        exc_type,
        exc_value,
        traceback
    ):
        """
        退出with语句时自动释放模型
        """

        self.close()