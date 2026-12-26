"""
DanceVision 关节坐标平滑质量分析

检查：
1. 平滑前后关节坐标变化
2. 各关节运动轨迹变化
3. 二阶差分变化
4. 评分覆盖率变化
5. 时间戳、置信度、有效性保护
6. 缺失区间保护
"""

from pathlib import Path
import sys

import numpy as np


# ============================================================
# 项目路径
# ============================================================

PROJECT_ROOT = Path(__file__).resolve().parents[1]

TEST_DIR = Path(__file__).resolve().parent

for path in (PROJECT_ROOT, TEST_DIR):

    if str(path) not in sys.path:
        sys.path.insert(0, str(path))


from src.offline.pose_smoother import (
    SmoothConfig,
    find_valid_segments
)

from src.offline.pose_repair import JOINT_NAMES

from check_pose_repair import calculate_coverage


# ============================================================
# 计算运动指标
# ============================================================

def calculate_motion(
    positions: np.ndarray,
    valid: np.ndarray
):
    """
    计算单个关节的运动指标。

    positions：
        (总帧数, 2)，单位为像素

    valid：
        当前关节的有效性数组
    """

    # 相邻两帧均有效时才计算移动距离
    pair_valid = (
        valid[1:]
        & valid[:-1]
    )

    movement = np.diff(
        positions,
        axis=0
    )

    movement_distance = np.linalg.norm(
        movement[pair_valid],
        axis=1
    )

    # 连续三帧均有效时计算二阶差分
    triple_valid = (
        valid[:-2]
        & valid[1:-1]
        & valid[2:]
    )

    second_difference = (
        positions[2:]
        - 2.0 * positions[1:-1]
        + positions[:-2]
    )

    second_distance = np.linalg.norm(
        second_difference[triple_valid],
        axis=1
    )

    total_movement = float(
        movement_distance.sum()
    )

    mean_second = (
        float(second_distance.mean())
        if len(second_distance) > 0
        else 0.0
    )

    return total_movement, mean_second


# ============================================================
# 主检测程序
# ============================================================

def main():

    config = SmoothConfig()

    if not config.input_path.is_file():

        raise FileNotFoundError(
            f"未找到修复缓存：{config.input_path}"
        )

    if not config.output_path.is_file():

        raise FileNotFoundError(
            f"未找到平滑缓存：{config.output_path}"
        )

    # 加载平滑前数据
    with np.load(
        config.input_path,
        allow_pickle=False
    ) as data:

        before = data["core_landmarks"].copy()

        before_valid = data["valid_mask"].astype(bool)

        before_time = data["timestamps"].copy()

        width = int(data["width"])

        height = int(data["height"])

    # 加载平滑后数据
    with np.load(
        config.output_path,
        allow_pickle=False
    ) as data:

        after = data["core_landmarks"].copy()

        after_valid = data["valid_mask"].astype(bool)

        after_time = data["timestamps"].copy()

        smooth_mask = data["smooth_mask"].astype(bool)

        window_length = int(
            data["smooth_window_length"]
        )

        polyorder = int(
            data["smooth_polyorder"]
        )

    if (
        before.shape != after.shape
        or before_valid.shape != after_valid.shape
        or smooth_mask.shape != before_valid.shape
    ):

        raise ValueError("平滑前后数组尺寸不一致")

    # 还原到原始4K视频像素坐标
    scale = np.array(
        [width, height],
        dtype=np.float64
    )

    before_px = (
        before[:, :, :2].astype(np.float64)
        * scale
    )

    after_px = (
        after[:, :, :2].astype(np.float64)
        * scale
    )

    print("=" * 85)
    print("DanceVision 关节坐标平滑质量分析")
    print("=" * 85)

    print(f"视频总帧数：{len(before)}")
    print(f"视频尺寸：{width} x {height}")
    print(f"滤波窗口长度：{window_length}")
    print(f"多项式阶数：{polyorder}")

    print("-" * 85)
    print("各关节坐标变化分析（单位：原始视频像素）")
    print("-" * 85)

    print(
        f"{'ID':<5}"
        f"{'Joint':<20}"
        f"{'Mean':>12}"
        f"{'P95':>12}"
        f"{'Max':>12}"
        f"{'MaxFrame':>12}"
    )

    for joint_id, name in enumerate(JOINT_NAMES):

        mask = smooth_mask[:, joint_id]

        indices = np.flatnonzero(mask)

        if len(indices) == 0:

            print(
                f"{joint_id:<5}{name:<20}"
                "没有参与平滑"
            )

            continue

        delta = (
            after_px[mask, joint_id]
            - before_px[mask, joint_id]
        )

        distances = np.linalg.norm(
            delta,
            axis=1
        )

        mean_change = float(
            distances.mean()
        )

        p95_change = float(
            np.percentile(distances, 95)
        )

        max_change = float(
            distances.max()
        )

        max_frame = int(
            indices[np.argmax(distances)]
        )

        print(
            f"{joint_id:<5}"
            f"{name:<20}"
            f"{mean_change:>12.3f}"
            f"{p95_change:>12.3f}"
            f"{max_change:>12.3f}"
            f"{max_frame:>12}"
        )

    # ========================================================
    # 运动轨迹分析
    # ========================================================

    print("-" * 85)
    print("运动轨迹及二阶差分分析")
    print("-" * 85)

    print(
        f"{'Joint':<20}"
        f"{'MotionKeep':>15}"
        f"{'Before':>15}"
        f"{'After':>15}"
        f"{'Reduction':>15}"
    )

    total_before = 0.0
    total_after = 0.0

    second_before_list = []
    second_after_list = []

    for joint_id, name in enumerate(JOINT_NAMES):

        valid = before_valid[:, joint_id]

        motion_before, second_before = (
            calculate_motion(
                before_px[:, joint_id],
                valid
            )
        )

        motion_after, second_after = (
            calculate_motion(
                after_px[:, joint_id],
                valid
            )
        )

        total_before += motion_before
        total_after += motion_after

        second_before_list.append(second_before)
        second_after_list.append(second_after)

        motion_keep = (
            motion_after / motion_before * 100
            if motion_before > 0
            else 100.0
        )

        reduction = (
            (1.0 - second_after / second_before)
            * 100
            if second_before > 0
            else 0.0
        )

        print(
            f"{name:<20}"
            f"{motion_keep:>14.2f}%"
            f"{second_before:>15.3f}"
            f"{second_after:>15.3f}"
            f"{reduction:>14.2f}%"
        )

    overall_keep = (
        total_after / total_before * 100
        if total_before > 0
        else 100.0
    )

    mean_before = float(
        np.mean(second_before_list)
    )

    mean_after = float(
        np.mean(second_after_list)
    )

    overall_reduction = (
        (1.0 - mean_after / mean_before) * 100
        if mean_before > 0
        else 0.0
    )

    print("-" * 85)
    print("整体运动数据分析")
    print("-" * 85)

    print(
        f"整体运动轨迹长度保留率："
        f"{overall_keep:.2f}%"
    )

    print(
        f"平滑前平均二阶差分："
        f"{mean_before:.3f} px"
    )

    print(
        f"平滑后平均二阶差分："
        f"{mean_after:.3f} px"
    )

    print(
        f"平均二阶差分降低比例："
        f"{overall_reduction:.2f}%"
    )

    # ========================================================
    # Unity评分覆盖率
    # ========================================================

    coverage_before = calculate_coverage(
        before,
        before_valid
    )

    coverage_after = calculate_coverage(
        after,
        after_valid
    )

    scoreable_before = (
        coverage_before >= 0.60 - 1e-9
    )

    scoreable_after = (
        coverage_after >= 0.60 - 1e-9
    )

    lost_frames = (
        scoreable_before
        & ~scoreable_after
    )

    print("-" * 85)
    print("Unity评分覆盖率分析")
    print("-" * 85)

    print(
        f"平滑前平均有效骨骼权重："
        f"{coverage_before.mean() * 100:.2f}%"
    )

    print(
        f"平滑后平均有效骨骼权重："
        f"{coverage_after.mean() * 100:.2f}%"
    )

    print(
        f"平滑前可评分帧数："
        f"{int(scoreable_before.sum())}"
    )

    print(
        f"平滑后可评分帧数："
        f"{int(scoreable_after.sum())}"
    )

    print(
        f"平滑后可评分帧占比："
        f"{scoreable_after.mean() * 100:.2f}%"
    )

    print(
        f"平滑导致的不可评分帧数："
        f"{int(lost_frames.sum())}"
    )

    # ========================================================
    # 数据完整性检查
    # ========================================================

    timestamps_ok = np.array_equal(
        before_time,
        after_time
    )

    valid_ok = np.array_equal(
        before_valid,
        after_valid
    )

    confidence_ok = np.array_equal(
        before[:, :, 2],
        after[:, :, 2],
        equal_nan=True
    )

    invalid_points_ok = np.array_equal(
        before[~before_valid],
        after[~before_valid],
        equal_nan=True
    )

    unprocessed_ok = np.array_equal(
        before[~smooth_mask],
        after[~smooth_mask],
        equal_nan=True
    )

    valid_positions = after[after_valid][:, :2]

    values_ok = bool(
        np.all(np.isfinite(valid_positions))
        and np.all(valid_positions >= 0.0)
        and np.all(valid_positions <= 1.0)
    )

    # 验证平滑位置未跨越无效关节区间
    half_window = window_length // 2

    allowed_mask = np.zeros_like(
        before_valid,
        dtype=bool
    )

    for joint_id in range(12):

        segments = find_valid_segments(
            before_valid[:, joint_id]
        )

        for start, end in segments:

            if end - start + 1 < window_length:
                continue

            allowed_mask[
                start + half_window:
                end - half_window + 1,
                joint_id
            ] = True

    boundary_ok = not np.any(
        smooth_mask & ~allowed_mask
    )

    scoreable_ok = not np.any(lost_frames)

    print("-" * 85)
    print("数据完整性检查")
    print("-" * 85)

    results = {
        "时间戳一致性": timestamps_ok,
        "关节有效性保持": valid_ok,
        "置信度保持": confidence_ok,
        "无效关节保护": invalid_points_ok,
        "未参与平滑关节保护": unprocessed_ok,
        "坐标合法性": values_ok,
        "缺失区间及边界保护": boundary_ok,
        "原有可评分帧保护": scoreable_ok
    }

    for name, passed in results.items():

        status = "通过" if passed else "未通过"

        print(f"{name}：{status}")

    print("=" * 85)

    if all(results.values()):

        print("全部数据完整性检查通过")

    else:

        print("存在数据异常，请检查平滑参数")
        raise SystemExit(1)

    print("=" * 85)


if __name__ == "__main__":
    main()