"""
文件名称：keypoints.py

模块功能：
1. 从MediaPipe的33个关键点中提取12个核心关节
2. 统一关节编号
3. 提取归一化坐标及置信度
4. 判断关键点有效性
5. 为后续UDP通信提供数据
"""

from dataclasses import dataclass
from math import isfinite

from .pose_detector import PoseResult


# ==========================================
# 1. 核心关节编号映射
# ==========================================

# 列表顺序即游戏内部关节编号
# 数值为MediaPipe原始关节编号

KEYPOINT_INDICES = [

    11,  # 0  左肩
    12,  # 1  右肩

    13,  # 2  左肘
    14,  # 3  右肘

    15,  # 4  左腕
    16,  # 5  右腕

    23,  # 6  左髋
    24,  # 7  右髋

    25,  # 8  左膝
    26,  # 9  右膝

    27,  # 10 左踝
    28   # 11 右踝
]


# ==========================================
# 2. 关节名称
# ==========================================

KEYPOINT_NAMES = [

    "left_shoulder",
    "right_shoulder",

    "left_elbow",
    "right_elbow",

    "left_wrist",
    "right_wrist",

    "left_hip",
    "right_hip",

    "left_knee",
    "right_knee",

    "left_ankle",
    "right_ankle"
]


# ==========================================
# 3. 骨骼连接关系
# ==========================================

SKELETON_CONNECTIONS = [

    # 肩部
    (0, 1),

    # 左手臂
    (0, 2),
    (2, 4),

    # 右手臂
    (1, 3),
    (3, 5),

    # 躯干
    (0, 6),
    (1, 7),
    (6, 7),

    # 左腿
    (6, 8),
    (8, 10),

    # 右腿
    (7, 9),
    (9, 11)
]


# ==========================================
# 4. 用于动作评分的8条肢体向量
# ==========================================

SCORING_CONNECTIONS = [

    (0, 2),    # 左大臂
    (2, 4),    # 左小臂

    (1, 3),    # 右大臂
    (3, 5),    # 右小臂

    (6, 8),    # 左大腿
    (8, 10),   # 左小腿

    (7, 9),    # 右大腿
    (9, 11)    # 右小腿
]


# ==========================================
# 5. 单个核心关节的数据结构
# ==========================================

@dataclass(frozen=True)
class Keypoint:

    # 游戏内部编号
    index: int

    # 关节名称
    name: str

    # 水平归一化坐标
    x: float

    # 竖直归一化坐标
    y: float

    # 关节可见性置信度
    confidence: float

    # 关节是否有效
    valid: bool

    def to_list(self):
        """
        转换为后续UDP通信所需的列表格式
        """

        return [
            round(self.x, 3),
            round(self.y, 3),
            round(self.confidence, 3) if self.valid else 0.0
        ]


# ==========================================
# 6. 单帧核心关节数据结构
# ==========================================

@dataclass(frozen=True)
class KeypointFrame:

    # 是否检测到人体
    detected: bool

    # 12个核心关节
    points: list[Keypoint]

    # 时间戳
    timestamp_ms: int

    @property
    def valid_count(self):
        """
        统计有效关节数量
        """

        return sum(
            1 for point in self.points
            if point.valid
        )

    @property
    def full_body(self):
        """
        判断12个核心关节是否全部有效
        """

        return self.detected and self.valid_count == 12

    def to_list(self):
        """
        转换为二维列表
        """

        return [
            point.to_list()
            for point in self.points
        ]


# ==========================================
# 7. 核心关节提取类
# ==========================================

class KeypointExtractor:

    def __init__(self, confidence_threshold=0.5):
        """
        初始化关键点提取器
        """

        # 检查置信度阈值是否合法
        if not 0 <= confidence_threshold <= 1:

            raise ValueError(
                "置信度阈值应在0到1之间"
            )

        self.confidence_threshold = confidence_threshold

    def extract(self, pose_result: PoseResult):
        """
        从33个关键点中提取12个核心关节
        """

        points = []

        # 判断输入人体数据是否完整
        detected = (
            pose_result.detected
            and len(pose_result.landmarks) >= 29
        )

        # 按照固定顺序提取关节
        for game_index, mp_index in enumerate(
            KEYPOINT_INDICES
        ):

            # 获取关节名称
            name = KEYPOINT_NAMES[game_index]

            # 没有识别到人体时填充无效数据
            if not detected:

                point = Keypoint(
                    index=game_index,
                    name=name,
                    x=0.0,
                    y=0.0,
                    confidence=0.0,
                    valid=False
                )

                points.append(point)

                continue

            # 获取MediaPipe原始关节
            raw_point = pose_result.landmarks[mp_index]

            # 提取坐标
            x = raw_point.x
            y = raw_point.y

            # 当前使用visibility作为置信度
            confidence = raw_point.visibility

            # 排除异常数值
            if not all(
                isfinite(value)
                for value in (x, y, confidence)
            ):

                x = 0.0
                y = 0.0
                confidence = 0.0

                valid = False

            else:

                # 判断坐标是否位于画面内部
                in_frame = (
                    0.0 <= x <= 1.0
                    and 0.0 <= y <= 1.0
                )

                # 判断置信度是否足够
                valid = (
                    confidence >= self.confidence_threshold
                    and in_frame
                )

            # 保存处理后的关节
            point = Keypoint(

                index=game_index,

                name=name,

                x=x,

                y=y,

                confidence=confidence,

                valid=valid
            )

            points.append(point)

        # 返回本帧完整数据
        return KeypointFrame(

            detected=detected,

            points=points,

            timestamp_ms=pose_result.timestamp_ms
        )