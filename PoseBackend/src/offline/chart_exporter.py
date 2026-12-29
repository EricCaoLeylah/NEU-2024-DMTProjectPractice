"""
DanceVision 标准动作JSON导出模块

主要功能：
1. 读取平滑后的人体动作缓存
2. 按照Unity关节数据结构组织数据
3. 计算每帧有效骨骼权重
4. 标记不可评分帧
5. 处理人工确认的异常动作区间
6. 导出完整歌曲标准动作JSON文件
"""

from dataclasses import dataclass
from pathlib import Path
import json
import time

import numpy as np


# ============================================================
# 项目路径
# ============================================================

PROJECT_ROOT = Path(__file__).resolve().parents[2]

TEMP_DIR = PROJECT_ROOT / "data" / "temp"

CHART_DIR = PROJECT_ROOT / "data" / "charts"


# ============================================================
# Unity骨骼评分配置
# ============================================================

BONES = (

    # 左右上臂
    (0, 2, 0.200),
    (1, 3, 0.200),

    # 左右前臂
    (2, 4, 0.125),
    (3, 5, 0.125),

    # 左右大腿
    (6, 8, 0.100),
    (7, 9, 0.100),

    # 左右小腿
    (8, 10, 0.075),
    (9, 11, 0.075)
)


# ============================================================
# 人工确认的异常区间
# 包含起始帧和结束帧
# ============================================================

EXCLUDED_RANGES = {

    "dance_01": (
        (1547, 1559),
    )

}


# ============================================================
# 标准动作导出配置
# ============================================================

@dataclass(frozen=True)
class ChartConfig:

    song_id: str = "dance_01"

    version: int = 1

    joint_count: int = 12

    confidence_threshold: float = 0.50

    minimum_coverage: float = 0.60

    # Unity实际播放视频尺寸
    video_width: int = 1080

    video_height: int = 1440

    # 当前不对标准动作进行镜像
    mirror: bool = False

    @property
    def input_path(self) -> Path:

        return (
            TEMP_DIR
            / f"{self.song_id}_smoothed.npz"
        )

    @property
    def output_path(self) -> Path:

        return (
            CHART_DIR
            / f"{self.song_id}.json"
        )


# ============================================================
# 标准动作导出器
# ============================================================

class ChartExporter:

    def __init__(self, config: ChartConfig):

        self.config = config

    def calculate_coverage(
        self,
        landmarks: np.ndarray,
        valid_mask: np.ndarray
    ) -> float:
        """
        计算当前标准动作帧的有效骨骼权重。
        """

        coverage = 0.0

        for start, end, weight in BONES:

            if not (
                valid_mask[start]
                and valid_mask[end]
            ):
                continue

            start_point = landmarks[start]

            end_point = landmarks[end]

            if (
                start_point[2]
                < self.config.confidence_threshold
            ):
                continue

            if (
                end_point[2]
                < self.config.confidence_threshold
            ):
                continue

            # 计算骨骼方向
            direction = (
                end_point[:2]
                - start_point[:2]
            )

            length_squared = float(
                np.dot(direction, direction)
            )

            # 排除长度过小的骨骼
            if (
                not np.isfinite(length_squared)
                or length_squared < 1e-6
            ):
                continue

            coverage += weight

        return coverage

    def is_excluded(
        self,
        frame_index: int
    ) -> bool:
        """判断当前帧是否属于人工排除区间。"""

        ranges = EXCLUDED_RANGES.get(
            self.config.song_id,
            ()
        )

        for start, end in ranges:

            if start <= frame_index <= end:

                return True

        return False

    @staticmethod
    def empty_joint() -> dict:
        """生成无效关节。"""

        return {
            "Position": {
                "x": 0.0,
                "y": 0.0
            },
            "Confidence": 0.0
        }

    def create_joint(
        self,
        point: np.ndarray,
        valid: bool
    ) -> dict:
        """生成与Unity PoseJoint兼容的数据。"""

        if not valid:

            return self.empty_joint()

        if not np.all(np.isfinite(point)):

            return self.empty_joint()

        x = float(point[0])

        y = float(point[1])

        confidence = float(point[2])

        if not (
            0.0 <= x <= 1.0
            and 0.0 <= y <= 1.0
            and self.config.confidence_threshold
            <= confidence <= 1.0
        ):

            return self.empty_joint()

        return {

            "Position": {

                "x": round(x, 6),

                "y": round(y, 6)

            },

            "Confidence": round(confidence, 6)

        }

    def create_frame(
        self,
        frame_index: int,
        timestamp_ms: int,
        landmarks: np.ndarray,
        valid_mask: np.ndarray
    ) -> dict:
        """创建一帧标准动作。"""

        excluded = self.is_excluded(
            frame_index
        )

        joints = []

        for joint_id in range(
            self.config.joint_count
        ):

            joint = self.create_joint(
                point=landmarks[joint_id],
                valid=bool(valid_mask[joint_id])
            )

            joints.append(joint)

        # 根据实际导出的坐标重新计算评分覆盖率
        exported_points = np.array(
            [
                [
                    joint["Position"]["x"],
                    joint["Position"]["y"],
                    joint["Confidence"]
                ]
                for joint in joints
            ],
            dtype=np.float32
        )

        exported_valid = (
            exported_points[:, 2]
            >= self.config.confidence_threshold
        )

        coverage = self.calculate_coverage(
            exported_points,
            exported_valid
        )

        scoreable = (
            coverage
            >= self.config.minimum_coverage - 1e-9
            and not excluded
        )

        # 无效标准动作不作为评分参考
        # 即使Unity忽略Scoreable字段，
        # 也无法将这些关节作为有效骨骼参与比较
        if not scoreable:

            joints = [
                self.empty_joint()
                for _ in range(
                    self.config.joint_count
                )
            ]

        return {

            "CaptureTimeMs": int(timestamp_ms),

            "Scoreable": bool(scoreable),

            "Joints": joints

        }

    def export(self) -> Path:
        """执行标准动作JSON导出。"""

        cfg = self.config

        print("=" * 70)
        print("DanceVision 标准动作JSON导出")
        print("=" * 70)

        if not cfg.input_path.is_file():

            raise FileNotFoundError(
                f"未找到平滑动作缓存："
                f"{cfg.input_path}"
            )

        print(f"输入文件：{cfg.input_path.name}")

        print(f"输出文件：{cfg.output_path.name}")

        start_time = time.perf_counter()

        # 读取平滑后的动作数据
        with np.load(
            cfg.input_path,
            allow_pickle=False
        ) as data:

            landmarks = (
                data["core_landmarks"].copy()
            )

            valid_mask = (
                data["valid_mask"].astype(bool)
            )

            timestamps = (
                data["timestamps"].copy()
            )

            fps = float(data["fps"])

            source_width = int(data["width"])

            source_height = int(data["height"])

        frame_count = len(timestamps)

        # ====================================================
        # 输入数据检查
        # ====================================================

        if frame_count == 0:

            raise ValueError("动作数据为空")

        if (
            not np.isfinite(fps)
            or fps <= 0
        ):

            raise ValueError("视频帧率异常")

        if landmarks.shape != (
            frame_count,
            cfg.joint_count,
            3
        ):

            raise ValueError("关节数据尺寸错误")

        if valid_mask.shape != (
            frame_count,
            cfg.joint_count
        ):

            raise ValueError("关节有效性数据尺寸错误")

        if not np.all(np.isfinite(timestamps)):

            raise ValueError("时间戳存在非法数值")

        timestamps = np.rint(
            timestamps
        ).astype(np.int64)

        if timestamps[0] != 0:

            raise ValueError("首帧时间戳必须为0")

        if np.any(np.diff(timestamps) <= 0):

            raise ValueError(
                "动作时间戳必须严格递增"
            )

        if cfg.mirror:

            raise ValueError(
                "当前版本尚未启用镜像转换"
            )

        # 最后一帧时间加上一帧的持续时间
        duration_ms = round(
            float(timestamps[-1])
            + 1000.0 / fps
        )

        print("-" * 70)

        print(f"歌曲编号：{cfg.song_id}")

        print(f"原始视频尺寸：{source_width} x {source_height}")

        print(
            f"Unity视频尺寸："
            f"{cfg.video_width} x {cfg.video_height}"
        )

        print(f"视频帧率：{fps:.3f} FPS")

        print(f"视频总帧数：{frame_count}")

        print(f"视频时长：{duration_ms} ms")

        print(f"关节数量：{cfg.joint_count}")

        print("-" * 70)

        print("正在生成标准动作数据...")

        frames = []

        scoreable_count = 0

        excluded_count = 0

        # ====================================================
        # 逐帧生成标准动作
        # ====================================================

        for frame_index in range(frame_count):

            frame = self.create_frame(
                frame_index=frame_index,
                timestamp_ms=int(
                    timestamps[frame_index]
                ),
                landmarks=landmarks[frame_index],
                valid_mask=valid_mask[frame_index]
            )

            frames.append(frame)

            if frame["Scoreable"]:

                scoreable_count += 1

            if self.is_excluded(frame_index):

                excluded_count += 1

            if (frame_index + 1) % 500 == 0:

                progress = (
                    (frame_index + 1)
                    / frame_count
                    * 100
                )

                print(
                    f"导出进度："
                    f"{frame_index + 1}/{frame_count}"
                    f"  ({progress:.1f}%)"
                )

        print(
            f"导出进度："
            f"{frame_count}/{frame_count}  (100.0%)"
        )

        # ====================================================
        # 创建完整歌曲数据
        # ====================================================

        chart = {

            "Version": cfg.version,

            "SongId": cfg.song_id,

            "VideoFile": f"{cfg.song_id}.mp4",

            "Fps": fps,

            "DurationMs": duration_ms,

            "FrameCount": frame_count,

            "JointCount": cfg.joint_count,

            "SourceWidth": source_width,

            "SourceHeight": source_height,

            "VideoWidth": cfg.video_width,

            "VideoHeight": cfg.video_height,

            "Mirror": cfg.mirror,

            "Frames": frames

        }

        # 创建输出目录
        CHART_DIR.mkdir(
            parents=True,
            exist_ok=True
        )

        # 先写入临时文件
        temp_path = cfg.output_path.with_suffix(
            ".json.tmp"
        )

        with temp_path.open(
            "w",
            encoding="utf-8"
        ) as file:

            json.dump(
                chart,
                file,
                ensure_ascii=False,
                allow_nan=False,
                separators=(",", ":")
            )

        # 完整写入后替换正式文件
        temp_path.replace(
            cfg.output_path
        )

        elapsed = time.perf_counter() - start_time

        file_size = (
            cfg.output_path.stat().st_size
            / 1024
            / 1024
        )

        print()
        print("=" * 70)
        print("标准动作JSON导出结果")
        print("=" * 70)

        print(f"歌曲编号：{cfg.song_id}")

        print(f"动作总帧数：{frame_count}")

        print(
            f"动作关节总数："
            f"{frame_count * cfg.joint_count}"
        )

        print(f"可评分帧数：{scoreable_count}")

        print(
            f"不可评分帧数："
            f"{frame_count - scoreable_count}"
        )

        print(f"人工排除帧数：{excluded_count}")

        print(
            f"标准动作可评分率："
            f"{scoreable_count / frame_count * 100:.2f}%"
        )

        print(
            f"首帧时间戳："
            f"{int(timestamps[0])} ms"
        )

        print(
            f"末帧时间戳："
            f"{int(timestamps[-1])} ms"
        )

        print(f"JSON文件大小：{file_size:.3f} MiB")

        print(f"导出耗时：{elapsed:.3f} 秒")

        print("-" * 70)

        print(f"保存位置：{cfg.output_path}")

        print("=" * 70)

        print("标准动作JSON导出完成")

        return cfg.output_path


# ============================================================
# 程序入口
# ============================================================

def main():

    config = ChartConfig()

    exporter = ChartExporter(config)

    exporter.export()


if __name__ == "__main__":
    main()