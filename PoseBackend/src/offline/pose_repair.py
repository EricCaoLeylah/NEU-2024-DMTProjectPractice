"""
DanceVision 离线人体关节数据修复模块

主要功能：
1. 读取原始人体动作缓存
2. 查找每个关节的连续缺失区间
3. 对短时间缺失的关节进行线性插值
4. 保留长时间缺失的数据
5. 记录所有经过修复的关节
6. 保存修复后的动作数据

注意：
不会修改原始动作缓存文件。
"""

from dataclasses import dataclass
from pathlib import Path
import time

import numpy as np


# ============================================================
# 项目路径
# ============================================================

PROJECT_ROOT = Path(__file__).resolve().parents[2]

TEMP_DIR = PROJECT_ROOT / "data" / "temp"


# ============================================================
# 核心关节名称
# ============================================================

JOINT_NAMES = (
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
)


# ============================================================
# 数据修复配置
# ============================================================

@dataclass(frozen=True)
class RepairConfig:
    """人体关节修复参数。"""

    # 歌曲编号
    song_id: str = "dance_01"

    # 最大允许连续缺失帧数
    max_missing_frames: int = 5

    # 最大允许缺失时间，单位毫秒
    max_missing_ms: int = 170

    # 前后有效关节的最大允许位移
    # 使用原始图像高度作为归一化单位
    max_displacement: float = 0.25

    # 修复后的置信度衰减系数
    confidence_decay: float = 0.90

    # 最低有效置信度
    min_confidence: float = 0.50

    @property
    def input_path(self) -> Path:
        """原始缓存路径。"""

        return TEMP_DIR / f"{self.song_id}_raw.npz"

    @property
    def output_path(self) -> Path:
        """修复后的缓存路径。"""

        return TEMP_DIR / f"{self.song_id}_repaired.npz"


# ============================================================
# 查找连续缺失区间
# ============================================================

def find_missing_segments(
    valid: np.ndarray
) -> list[tuple[int, int]]:
    """
    查找单个关节的连续缺失区间。

    输入：
        valid：长度为总帧数的布尔数组

    返回：
        [(起始帧, 结束帧), ...]

    起始帧和结束帧均包含在缺失区间内。
    """

    segments = []

    start = None

    for index, is_valid in enumerate(valid):

        if not is_valid:

            if start is None:
                start = index

        elif start is not None:

            segments.append(
                (start, index - 1)
            )

            start = None

    # 处理视频结尾仍然缺失的情况
    if start is not None:

        segments.append(
            (start, len(valid) - 1)
        )

    return segments


# ============================================================
# 关节修复器
# ============================================================

class PoseRepair:
    """离线人体关节数据修复器。"""

    def __init__(self, config: RepairConfig):

        self.config = config

    def repair(
        self,
        landmarks: np.ndarray,
        valid_mask: np.ndarray,
        detected: np.ndarray,
        timestamps: np.ndarray,
        width: int,
        height: int,
        fps: float
    ):
        """
        对12个核心关节分别进行修复。

        landmarks：
            (帧数, 12, 3)
            每个关节包含 x、y、confidence

        valid_mask：
            (帧数, 12)

        detected：
            (帧数,)

        timestamps：
            (帧数,)
        """

        cfg = self.config

        frame_count = len(timestamps)

        # 检查输入数据
        if landmarks.shape != (frame_count, 12, 3):
            raise ValueError("核心关节数据尺寸错误")

        if valid_mask.shape != (frame_count, 12):
            raise ValueError("有效关节掩码尺寸错误")

        if detected.shape != (frame_count,):
            raise ValueError("人体检测数组尺寸错误")

        if width <= 0 or height <= 0 or fps <= 0:
            raise ValueError("视频尺寸或帧率错误")

        if not np.all(np.isfinite(timestamps)):
            raise ValueError("时间戳中存在无效数据")

        if np.any(np.diff(timestamps) <= 0):
            raise ValueError("时间戳必须严格递增")

        # 复制数据，避免修改原始数组
        repaired_landmarks = landmarks.copy()

        repaired_valid = valid_mask.copy()

        # 记录哪些关节经过插值修复
        repair_mask = np.zeros(
            (frame_count, 12),
            dtype=bool
        )

        # 统计修复情况
        statistics = {
            "total_segments": 0,
            "repaired_segments": 0,
            "too_long": 0,
            "boundary": 0,
            "person_missing": 0,
            "large_displacement": 0,
            "low_confidence": 0,
            "invalid_data": 0
        }

        # 原始视频宽高比
        aspect_ratio = width / height

        # 视频单帧时长
        frame_duration_ms = 1000.0 / fps

        # 逐个处理12个核心关节
        for joint_id in range(12):

            joint_valid = valid_mask[:, joint_id]

            segments = find_missing_segments(
                joint_valid
            )

            for start, end in segments:

                statistics["total_segments"] += 1

                missing_frames = end - start + 1

                # --------------------------------------------
                # 条件1：不能位于视频开头或结尾
                # --------------------------------------------

                if start == 0 or end == frame_count - 1:

                    statistics["boundary"] += 1
                    continue

                previous_index = start - 1

                next_index = end + 1

                # --------------------------------------------
                # 条件2：不能连续缺失过长
                # --------------------------------------------

                missing_ms = (
                    timestamps[next_index]
                    - timestamps[start]
                )

                if (
                    missing_frames > cfg.max_missing_frames
                    or missing_ms > cfg.max_missing_ms
                ):

                    statistics["too_long"] += 1
                    continue

                # --------------------------------------------
                # 条件3：人体整体丢失时不进行修复
                # --------------------------------------------

                if (
                    not np.all(detected[start:end + 1])
                    or np.any(
                        ~valid_mask[start:end + 1].any(axis=1)
                    )
                ):

                    statistics["person_missing"] += 1
                    continue

                # 前后两个有效关节
                previous_point = landmarks[
                    previous_index,
                    joint_id
                ]

                next_point = landmarks[
                    next_index,
                    joint_id
                ]

                # --------------------------------------------
                # 条件4：前后数据必须为正常数值
                # --------------------------------------------

                if (
                    not np.all(np.isfinite(previous_point))
                    or not np.all(np.isfinite(next_point))
                ):

                    statistics["invalid_data"] += 1
                    continue

                # --------------------------------------------
                # 条件5：前后关节位移不能过大
                # --------------------------------------------

                dx = (
                    next_point[0] - previous_point[0]
                ) * aspect_ratio

                dy = (
                    next_point[1] - previous_point[1]
                )

                displacement = float(
                    np.hypot(dx, dy)
                )

                if displacement > cfg.max_displacement:

                    statistics["large_displacement"] += 1
                    continue

                # --------------------------------------------
                # 条件6：计算修复后的置信度
                # --------------------------------------------

                confidence = float(
                    min(
                        previous_point[2],
                        next_point[2]
                    )
                ) * cfg.confidence_decay

                if confidence < cfg.min_confidence:

                    statistics["low_confidence"] += 1
                    continue

                # --------------------------------------------
                # 条件7：检查前后时间跨度
                # --------------------------------------------

                start_time = float(
                    timestamps[previous_index]
                )

                end_time = float(
                    timestamps[next_index]
                )

                time_range = end_time - start_time

                if (
                    time_range <= 0
                    or time_range >
                    cfg.max_missing_ms + frame_duration_ms + 1.0
                ):

                    statistics["invalid_data"] += 1
                    continue

                # --------------------------------------------
                # 正式进行线性插值
                # --------------------------------------------

                for frame_id in range(start, end + 1):

                    current_time = float(
                        timestamps[frame_id]
                    )

                    # 插值比例
                    alpha = (
                        (current_time - start_time)
                        / time_range
                    )

                    # 计算插值后的二维坐标
                    position = (
                        (1.0 - alpha) * previous_point[:2]
                        + alpha * next_point[:2]
                    )

                    repaired_landmarks[
                        frame_id,
                        joint_id,
                        :2
                    ] = position

                    repaired_landmarks[
                        frame_id,
                        joint_id,
                        2
                    ] = confidence

                    # 标记为有效关节
                    repaired_valid[
                        frame_id,
                        joint_id
                    ] = True

                    # 标记该关节经过修复
                    repair_mask[
                        frame_id,
                        joint_id
                    ] = True

                statistics["repaired_segments"] += 1

        return (
            repaired_landmarks,
            repaired_valid,
            repair_mask,
            statistics
        )


# ============================================================
# 主程序
# ============================================================

def main():

    config = RepairConfig()

    print("=" * 70)
    print("DanceVision 离线人体关节数据修复")
    print("=" * 70)

    if not config.input_path.is_file():

        raise FileNotFoundError(
            f"未找到原始动作缓存：{config.input_path}"
        )

    print(f"输入文件：{config.input_path.name}")
    print(f"输出文件：{config.output_path.name}")

    print("-" * 70)

    print(
        f"最大修复帧数："
        f"{config.max_missing_frames}"
    )

    print(
        f"最大缺失时间："
        f"{config.max_missing_ms} ms"
    )

    print(
        f"最大关节位移："
        f"{config.max_displacement}"
    )

    print(
        f"置信度衰减系数："
        f"{config.confidence_decay}"
    )

    print("-" * 70)

    start_time = time.perf_counter()

    # 读取全部原始缓存
    with np.load(
        config.input_path,
        allow_pickle=False
    ) as data:

        cache = {
            key: data[key].copy()
            for key in data.files
        }

    landmarks = cache["core_landmarks"]

    valid_mask = cache["valid_mask"].astype(bool)

    detected = cache["detected"].astype(bool)

    timestamps = cache["timestamps"]

    width = int(cache["width"])

    height = int(cache["height"])

    fps = float(cache["fps"])

    print(f"视频总帧数：{len(timestamps)}")
    print(f"视频帧率：{fps:.3f} FPS")
    print(f"视频尺寸：{width} x {height}")

    print("正在修复关节数据...")

    repairer = PoseRepair(config)

    (
        repaired_landmarks,
        repaired_valid,
        repair_mask,
        statistics
    ) = repairer.repair(
        landmarks=landmarks,
        valid_mask=valid_mask,
        detected=detected,
        timestamps=timestamps,
        width=width,
        height=height,
        fps=fps
    )

    # 保留原始数据，方便后续比较
    cache["original_core_landmarks"] = landmarks

    cache["original_valid_mask"] = valid_mask

    # 保存修复后的数据
    cache["core_landmarks"] = repaired_landmarks

    cache["valid_mask"] = repaired_valid

    cache["repair_mask"] = repair_mask

    # 保存本次使用的修复参数
    cache["repair_max_missing_frames"] = (
        config.max_missing_frames
    )

    cache["repair_max_missing_ms"] = (
        config.max_missing_ms
    )

    cache["repair_max_displacement"] = (
        config.max_displacement
    )

    cache["repair_confidence_decay"] = (
        config.confidence_decay
    )

    TEMP_DIR.mkdir(
        parents=True,
        exist_ok=True
    )

    # 只写入修复后的缓存，不覆盖原始缓存
    np.savez_compressed(
        config.output_path,
        **cache
    )

    elapsed = time.perf_counter() - start_time

    original_count = int(valid_mask.sum())

    repaired_count = int(repaired_valid.sum())

    total_count = valid_mask.size

    print()
    print("=" * 70)
    print("关节修复结果")
    print("=" * 70)

    print(
        f"原始有效关节数量："
        f"{original_count}"
    )

    print(
        f"修复后有效关节数量："
        f"{repaired_count}"
    )

    print(
        f"成功修复关节数量："
        f"{int(repair_mask.sum())}"
    )

    print(
        f"涉及视频帧数量："
        f"{int(repair_mask.any(axis=1).sum())}"
    )

    print(
        f"修复前关节有效率："
        f"{original_count / total_count * 100:.2f}%"
    )

    print(
        f"修复后关节有效率："
        f"{repaired_count / total_count * 100:.2f}%"
    )

    print("-" * 70)

    print(
        f"总缺失区间："
        f"{statistics['total_segments']}"
    )

    print(
        f"成功修复区间："
        f"{statistics['repaired_segments']}"
    )

    print(
        f"超出缺失限制："
        f"{statistics['too_long']}"
    )

    print(
        f"位于视频边界："
        f"{statistics['boundary']}"
    )

    print(
        f"人体整体丢失："
        f"{statistics['person_missing']}"
    )

    print(
        f"关节位移过大："
        f"{statistics['large_displacement']}"
    )

    print(
        f"置信度不足："
        f"{statistics['low_confidence']}"
    )

    print(
        f"数据异常："
        f"{statistics['invalid_data']}"
    )

    print("-" * 70)

    print(f"处理耗时：{elapsed:.3f} 秒")

    print(
        f"保存位置：{config.output_path}"
    )

    print("=" * 70)
    print("关节数据修复完成")


if __name__ == "__main__":
    main()