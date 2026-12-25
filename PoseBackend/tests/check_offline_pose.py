"""
文件名称：check_offline_pose.py

主要功能：
1. 加载NPZ人体动作缓存
2. 检查关键点数组
3. 统计12个关节的有效率
4. 统计各关节最长连续缺失帧数
5. 统计满足Unity评分条件的帧数
"""

import sys
import numpy as np

from pathlib import Path


# ==========================================
# 1. 项目路径
# ==========================================

PROJECT_ROOT = Path(__file__).resolve().parents[1]

sys.path.insert(0, str(PROJECT_ROOT))

from src.live.keypoints import KEYPOINT_NAMES


# ==========================================
# 2. 缓存文件路径
# ==========================================

DATA_PATH = (

    PROJECT_ROOT

    / "data"

    / "temp"

    / "dance_01_raw.npz"
)


# ==========================================
# 3. Unity评分骨骼及权重
# ==========================================

# 与队友B的BoneCosinePoseComparer保持一致

SCORING_BONES = [

    (0, 2, 0.20),

    (1, 3, 0.20),

    (2, 4, 0.125),

    (3, 5, 0.125),

    (6, 8, 0.10),

    (7, 9, 0.10),

    (8, 10, 0.075),

    (9, 11, 0.075)
]


# Unity最低评分覆盖率
MIN_COVERAGE = 0.60


# ==========================================
# 4. 计算最长连续缺失帧数
# ==========================================

def longest_missing_frames(valid_array):

    longest = 0

    current = 0

    for valid in valid_array:

        if not valid:

            current += 1

            longest = max(longest, current)

        else:

            current = 0

    return longest


# ==========================================
# 5. 计算有效骨骼权重
# ==========================================

def calculate_coverage(
    core_landmarks,
    valid_mask
):

    frame_count = len(valid_mask)

    coverage = np.zeros(
        frame_count,
        dtype=np.float64
    )

    # 遍历8条评分骨骼
    for start, end, weight in SCORING_BONES:

        # 两个关节均有效
        valid_bone = (

            valid_mask[:, start]

            & valid_mask[:, end]
        )

        # 计算骨骼方向向量
        direction = (

            core_landmarks[:, end, :2]

            - core_landmarks[:, start, :2]
        )

        # 计算骨骼长度平方
        length_squared = np.sum(

            direction ** 2,

            axis=1
        )

        # 排除长度接近0的骨骼
        valid_bone = (

            valid_bone

            & np.isfinite(length_squared)

            & (length_squared >= 0.000001)
        )

        # 累加有效权重
        coverage[valid_bone] += weight

    return coverage


# ==========================================
# 6. 主程序
# ==========================================

def main():

    print("=" * 75)

    print("DanceVision 离线人体动作质量分析")

    print("=" * 75)

    if not DATA_PATH.is_file():

        raise FileNotFoundError(

            f"未找到缓存文件：{DATA_PATH}"

            "，请先运行extract_pose.py"
        )

    # ======================================
    # 7. 加载缓存
    # ======================================

    with np.load(
        DATA_PATH,
        allow_pickle=False
    ) as data:

        width = int(data["width"])

        height = int(data["height"])

        fps = float(data["fps"])

        frame_count = int(data["frame_count"])

        timestamps = data["timestamps"]

        core_landmarks = data["core_landmarks"]

        raw_landmarks = data["raw_landmarks"]

        valid_mask = data["valid_mask"]

        detected = data["detected"]

    # ======================================
    # 8. 检查数组完整性
    # ======================================

    if core_landmarks.shape != (
        frame_count, 12, 3
    ):

        raise ValueError(
            "核心关节数组形状错误"
        )

    if raw_landmarks.shape != (
        frame_count, 33, 5
    ):

        raise ValueError(
            "原始关键点数组形状错误"
        )

    if valid_mask.shape != (
        frame_count, 12
    ):

        raise ValueError(
            "关节有效性数组形状错误"
        )

    if (
        timestamps.shape != (frame_count,)
        or detected.shape != (frame_count,)
    ):

        raise ValueError(
            "时间戳或人体检测状态数组错误"
        )

    print(f"视频尺寸：{width} x {height}")

    print(f"视频帧率：{fps:.3f} FPS")

    print(f"总帧数：{frame_count}")

    print(f"首帧时间戳：{timestamps[0]} ms")

    print(f"末帧时间戳：{timestamps[-1]} ms")

    print(
        f"人体检出率："
        f"{np.mean(detected) * 100:.2f}%"
    )

    print("-" * 75)

    # ======================================
    # 9. 检查每个关节的识别质量
    # ======================================

    print("各关节识别质量")

    print("-" * 75)

    print(
        f"{'ID':<5}"
        f"{'Joint':<20}"
        f"{'Valid%':<12}"
        f"{'MeanConf':<12}"
        f"{'MaxMissing':<12}"
        f"{'Time(s)':<10}"
    )

    for index, name in enumerate(
        KEYPOINT_NAMES
    ):

        # 当前关节全部帧的有效性
        joint_valid = valid_mask[:, index]

        # 当前关节置信度
        confidence = core_landmarks[:, index, 2]

        # 有效帧占比
        valid_rate = np.mean(
            joint_valid
        ) * 100

        # 平均置信度，包含未检测帧
        mean_confidence = np.nanmean(
            confidence
        )

        # 最长连续缺失帧数
        max_missing = longest_missing_frames(
            joint_valid
        )

        # 最长连续缺失时间
        missing_seconds = max_missing / fps

        print(

            f"{index:<5}"

            f"{name:<20}"

            f"{valid_rate:<12.2f}"

            f"{mean_confidence:<12.3f}"

            f"{max_missing:<12}"

            f"{missing_seconds:<10.3f}"
        )

    # ======================================
    # 10. 统计人体完整性
    # ======================================

    valid_counts = np.sum(

        valid_mask,

        axis=1
    )

    full_body_frames = np.sum(
        valid_counts == 12
    )

    full_body_rate = (
        full_body_frames / frame_count * 100
    )

    print("-" * 75)

    print("人体关节完整性分析")

    print("-" * 75)

    print(
        f"平均有效关节数："
        f"{np.mean(valid_counts):.2f}/12"
    )

    print(
        f"全身有效帧数："
        f"{full_body_frames}"
    )

    print(
        f"全身有效率："
        f"{full_body_rate:.2f}%"
    )

    print(
        f"零有效关节帧数："
        f"{np.sum(valid_counts == 0)}"
    )

    # ======================================
    # 11. 统计标准动作评分覆盖率
    # ======================================

    coverage = calculate_coverage(

        core_landmarks,

        valid_mask
    )

    scoreable = coverage >= MIN_COVERAGE - 1e-8

    scoreable_count = int(
        np.sum(scoreable)
    )

    scoreable_rate = (
        scoreable_count / frame_count * 100
    )

    print("-" * 75)

    print("Unity标准动作评分覆盖率分析")

    print("-" * 75)

    print(
        f"平均有效骨骼权重："
        f"{np.mean(coverage) * 100:.2f}%"
    )

    print(
        f"最低有效骨骼权重："
        f"{np.min(coverage) * 100:.2f}%"
    )

    print(
        f"满足评分覆盖要求的帧数："
        f"{scoreable_count}"
    )

    print(
        f"未满足评分覆盖要求的帧数："
        f"{frame_count - scoreable_count}"
    )

    print(
        f"标准动作可评分帧占比："
        f"{scoreable_rate:.2f}%"
    )

    # 统计最长连续不可评分时间
    longest_unscoreable = longest_missing_frames(
        scoreable
    )

    print(
        f"最长连续不可评分帧数："
        f"{longest_unscoreable}"
    )

    print(
        f"最长连续不可评分时间："
        f"{longest_unscoreable / fps:.3f} 秒"
    )

    print("=" * 75)

    print("离线动作数据分析完成")


# ==========================================
# 12. 程序入口
# ==========================================

if __name__ == "__main__":

    main()