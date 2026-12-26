"""
DanceVision 离线人体关节坐标平滑模块

功能：
1. 读取修复后的人体动作缓存
2. 查找每个关节的连续有效区间
3. 使用 Savitzky-Golay 滤波进行坐标平滑
4. 保留原始时间戳和置信度
5. 避免跨越缺失区间进行平滑
6. 保存平滑后的动作数据
"""

from dataclasses import dataclass
from pathlib import Path
import time

import numpy as np
from scipy.signal import savgol_filter


# ============================================================
# 项目路径
# ============================================================

PROJECT_ROOT = Path(__file__).resolve().parents[2]

TEMP_DIR = PROJECT_ROOT / "data" / "temp"


# ============================================================
# 平滑参数
# ============================================================

@dataclass(frozen=True)
class SmoothConfig:
    """关节坐标平滑配置。"""

    song_id: str = "dance_01"

    # 滤波窗口长度，必须为奇数
    window_length: int = 5

    # 多项式阶数
    polyorder: int = 2

    @property
    def input_path(self) -> Path:
        """修复后的缓存文件。"""

        return TEMP_DIR / f"{self.song_id}_repaired.npz"

    @property
    def output_path(self) -> Path:
        """平滑后的缓存文件。"""

        return TEMP_DIR / f"{self.song_id}_smoothed.npz"


# ============================================================
# 查找连续有效区间
# ============================================================

def find_valid_segments(
    valid: np.ndarray
) -> list[tuple[int, int]]:
    """
    查找单个关节的连续有效区间。

    返回的起始帧和结束帧均包含在区间内。
    """

    segments = []

    start = None

    for index, is_valid in enumerate(valid):

        if is_valid:

            if start is None:
                start = index

        elif start is not None:

            segments.append(
                (start, index - 1)
            )

            start = None

    # 处理最后一个连续有效区间
    if start is not None:

        segments.append(
            (start, len(valid) - 1)
        )

    return segments


# ============================================================
# 关节平滑器
# ============================================================

class PoseSmoother:
    """离线人体关节坐标平滑器。"""

    def __init__(self, config: SmoothConfig):

        self.config = config

        if config.window_length < 3:
            raise ValueError("滤波窗口长度不能小于3")

        if config.window_length % 2 == 0:
            raise ValueError("滤波窗口长度必须为奇数")

        if not 0 <= config.polyorder < config.window_length:

            raise ValueError(
                "多项式阶数必须非负且小于窗口长度"
            )

    def smooth(
        self,
        landmarks: np.ndarray,
        valid_mask: np.ndarray
    ):
        """
        对12个核心关节的二维坐标进行平滑。

        landmarks：
            (帧数, 12, 3)

        valid_mask：
            (帧数, 12)

        只修改 x、y 坐标。
        不修改 confidence。
        """

        cfg = self.config

        frame_count = len(landmarks)

        if landmarks.shape != (frame_count, 12, 3):
            raise ValueError("核心关节数据尺寸错误")

        if valid_mask.shape != (frame_count, 12):
            raise ValueError("有效关节掩码尺寸错误")

        if not np.issubdtype(landmarks.dtype, np.floating):
            raise ValueError("关节坐标必须使用浮点类型")

        if not np.all(np.isfinite(landmarks[valid_mask])):
            raise ValueError("有效关节中存在异常数值")

        # 复制原始数据，避免直接修改输入
        smoothed = landmarks.copy()

        # 记录经过平滑处理的关节
        smooth_mask = np.zeros(
            (frame_count, 12),
            dtype=bool
        )

        # 统计信息
        statistics = {
            "total_segments": 0,
            "smoothed_segments": 0,
            "short_segments": 0,
            "rejected_points": 0
        }

        # 每段首尾需要保留的帧数
        half_window = cfg.window_length // 2

        # 逐个关节进行处理
        for joint_id in range(12):

            joint_valid = valid_mask[:, joint_id]

            segments = find_valid_segments(
                joint_valid
            )

            for start, end in segments:

                statistics["total_segments"] += 1

                length = end - start + 1

                # 连续有效区间太短，不进行平滑
                if length < cfg.window_length:

                    statistics["short_segments"] += 1
                    continue

                # 读取当前区间内的二维坐标
                positions = landmarks[
                    start:end + 1,
                    joint_id,
                    :2
                ].astype(np.float64)

                # Savitzky-Golay 滤波
                filtered = savgol_filter(
                    positions,
                    window_length=cfg.window_length,
                    polyorder=cfg.polyorder,
                    axis=0,
                    mode="interp"
                )

                # 保留连续区间的首尾原始数据
                local_indices = np.arange(
                    half_window,
                    length - half_window
                )

                candidate = filtered[local_indices]

                # 检查平滑后的坐标是否合法
                accepted = (
                    np.all(np.isfinite(candidate), axis=1)
                    & np.all(candidate >= 0.0, axis=1)
                    & np.all(candidate <= 1.0, axis=1)
                )

                statistics["rejected_points"] += int(
                    np.sum(~accepted)
                )

                # 转换为原视频的帧编号
                frame_indices = (
                    start + local_indices[accepted]
                )

                if len(frame_indices) == 0:
                    continue

                # 只修改二维坐标
                smoothed[
                    frame_indices,
                    joint_id,
                    :2
                ] = candidate[accepted]

                # 记录平滑位置
                smooth_mask[
                    frame_indices,
                    joint_id
                ] = True

                statistics["smoothed_segments"] += 1

        return smoothed, smooth_mask, statistics


# ============================================================
# 主程序
# ============================================================

def main():

    config = SmoothConfig()

    print("=" * 70)
    print("DanceVision 离线人体关节坐标平滑")
    print("=" * 70)

    if not config.input_path.is_file():

        raise FileNotFoundError(
            f"未找到修复后缓存：{config.input_path}"
        )

    print(f"输入文件：{config.input_path.name}")
    print(f"输出文件：{config.output_path.name}")

    print("-" * 70)

    print("滤波算法：Savitzky-Golay")
    print(f"窗口长度：{config.window_length}")
    print(f"多项式阶数：{config.polyorder}")

    print("-" * 70)

    start_time = time.perf_counter()

    # 加载修复后的动作缓存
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

    timestamps = cache["timestamps"]

    fps = float(cache["fps"])

    width = int(cache["width"])

    height = int(cache["height"])

    if len(timestamps) != len(landmarks):
        raise ValueError("时间戳与关节数据帧数不一致")

    if fps <= 0 or width <= 0 or height <= 0:
        raise ValueError("视频参数异常")

    # SG滤波要求采样时间基本均匀
    intervals = np.diff(
        timestamps.astype(np.float64)
    )

    if (
        not np.all(np.isfinite(timestamps))
        or np.any(intervals <= 0)
        or np.any(
            np.abs(intervals - 1000.0 / fps) > 2.0
        )
    ):

        raise ValueError(
            "时间戳间隔异常，请检查原始视频数据"
        )

    print(f"视频总帧数：{len(timestamps)}")

    print(f"视频帧率：{fps:.3f} FPS")

    print(f"视频尺寸：{width} x {height}")

    print("正在进行关节坐标平滑...")

    # 创建平滑器
    smoother = PoseSmoother(config)

    # 执行平滑
    (
        smoothed,
        smooth_mask,
        statistics
    ) = smoother.smooth(
        landmarks=landmarks,
        valid_mask=valid_mask
    )

    # 计算平滑前后的坐标变化
    # 转换为原始视频像素距离
    scale = np.array(
        [width, height],
        dtype=np.float64
    )

    if np.any(smooth_mask):

        delta = (
            smoothed[smooth_mask][:, :2]
            - landmarks[smooth_mask][:, :2]
        ) * scale

        distances = np.linalg.norm(
            delta,
            axis=1
        )

        mean_change = float(
            np.mean(distances)
        )

        max_change = float(
            np.max(distances)
        )

        p95_change = float(
            np.percentile(distances, 95)
        )

    else:

        mean_change = 0.0
        max_change = 0.0
        p95_change = 0.0

    # 保存平滑前的坐标
    cache["before_smoothing_landmarks"] = landmarks

    # 保存平滑后的坐标
    cache["core_landmarks"] = smoothed

    cache["smooth_mask"] = smooth_mask

    # 保存平滑参数
    cache["smooth_window_length"] = (
        config.window_length
    )

    cache["smooth_polyorder"] = (
        config.polyorder
    )

    TEMP_DIR.mkdir(
        parents=True,
        exist_ok=True
    )

    # 保存最终缓存
    np.savez_compressed(
        config.output_path,
        **cache
    )

    elapsed = time.perf_counter() - start_time

    valid_count = int(valid_mask.sum())

    smooth_count = int(smooth_mask.sum())

    smooth_rate = (
        smooth_count / valid_count * 100
        if valid_count > 0 else 0.0
    )

    print()
    print("=" * 70)
    print("关节坐标平滑结果")
    print("=" * 70)

    print(f"有效关节总数：{valid_count}")

    print(f"参与平滑关节数：{smooth_count}")

    print(f"参与平滑比例：{smooth_rate:.2f}%")

    print("-" * 70)

    print(
        f"连续有效区间数量："
        f"{statistics['total_segments']}"
    )

    print(
        f"成功平滑区间数量："
        f"{statistics['smoothed_segments']}"
    )

    print(
        f"过短区间数量："
        f"{statistics['short_segments']}"
    )

    print(
        f"拒绝异常坐标数量："
        f"{statistics['rejected_points']}"
    )

    print("-" * 70)

    print(
        f"平均坐标调整距离："
        f"{mean_change:.3f} px"
    )

    print(
        f"95百分位调整距离："
        f"{p95_change:.3f} px"
    )

    print(
        f"最大坐标调整距离："
        f"{max_change:.3f} px"
    )

    print("-" * 70)

    print(f"处理耗时：{elapsed:.3f} 秒")

    print(f"保存位置：{config.output_path}")

    print("=" * 70)
    print("关节坐标平滑完成")


if __name__ == "__main__":
    main()