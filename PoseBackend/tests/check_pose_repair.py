"""
DanceVision 关节修复质量测试

比较原始动作数据与修复后的动作数据。
"""

from pathlib import Path
import sys

import numpy as np


# ============================================================
# 项目路径
# ============================================================

PROJECT_ROOT = Path(__file__).resolve().parents[1]

if str(PROJECT_ROOT) not in sys.path:
    sys.path.insert(0, str(PROJECT_ROOT))


from src.offline.pose_repair import (
    RepairConfig,
    JOINT_NAMES,
    find_missing_segments
)


# ============================================================
# Unity评分骨骼及其权重
# ============================================================

BONES = (
    (0, 2, 0.200),
    (1, 3, 0.200),

    (2, 4, 0.125),
    (3, 5, 0.125),

    (6, 8, 0.100),
    (7, 9, 0.100),

    (8, 10, 0.075),
    (9, 11, 0.075)
)


# ============================================================
# 计算有效骨骼权重
# ============================================================

def calculate_coverage(
    landmarks: np.ndarray,
    valid_mask: np.ndarray
) -> np.ndarray:
    """计算每一帧可参与评分的骨骼权重。"""

    frame_count = len(landmarks)

    coverage = np.zeros(
        frame_count,
        dtype=np.float64
    )

    for start, end, weight in BONES:

        start_valid = valid_mask[:, start]

        end_valid = valid_mask[:, end]

        # 骨骼方向向量
        direction = (
            landmarks[:, end, :2]
            - landmarks[:, start, :2]
        )

        # 向量长度平方
        length_squared = np.sum(
            direction ** 2,
            axis=1
        )

        confidence_valid = (
            (landmarks[:, start, 2] >= 0.50)
            & (landmarks[:, end, 2] >= 0.50)
        )

        # 两个端点都必须有效
        bone_valid = (
            start_valid
            & end_valid
            & confidence_valid
            & np.isfinite(length_squared)
            & (length_squared >= 1e-6)
        )

        coverage[bone_valid] += weight

    return coverage


# ============================================================
# 输出不可评分区间
# ============================================================

def print_invalid_segments(
    scoreable: np.ndarray,
    timestamps: np.ndarray,
    fps: float
):
    """打印修复后仍然不可评分的区间。"""

    segments = find_missing_segments(scoreable)

    print(f"剩余不可评分区间数量：{len(segments)}")

    for start, end in segments:

        count = end - start + 1

        start_s = timestamps[start] / 1000.0

        end_s = (
            timestamps[end] / 1000.0
            + 1.0 / fps
        )

        print(
            f"帧编号：{start}~{end} | "
            f"时间：{start_s:.3f}~{end_s:.3f}秒 | "
            f"缺失：{count}帧"
        )


# ============================================================
# 主测试程序
# ============================================================

def main():

    cfg = RepairConfig()

    if not cfg.input_path.is_file():

        raise FileNotFoundError(
            f"未找到原始缓存：{cfg.input_path}"
        )

    if not cfg.output_path.is_file():

        raise FileNotFoundError(
            f"未找到修复缓存：{cfg.output_path}"
        )

    # 读取原始数据
    with np.load(
        cfg.input_path,
        allow_pickle=False
    ) as raw:

        original = raw["core_landmarks"].copy()

        original_valid = raw["valid_mask"].astype(bool)

        detected = raw["detected"].astype(bool)

        original_time = raw["timestamps"].copy()

        fps = float(raw["fps"])

    # 读取修复数据
    with np.load(
        cfg.output_path,
        allow_pickle=False
    ) as fixed:

        repaired = fixed["core_landmarks"].copy()

        repaired_valid = fixed["valid_mask"].astype(bool)

        repair_mask = fixed["repair_mask"].astype(bool)

        repaired_time = fixed["timestamps"].copy()

    frame_count = len(original)

    if (
        original.shape != repaired.shape
        or original_valid.shape != repaired_valid.shape
        or repair_mask.shape != original_valid.shape
    ):
        raise ValueError("修复前后数据尺寸不一致")

    print("=" * 78)
    print("DanceVision 关节数据修复质量分析")
    print("=" * 78)

    print(f"视频总帧数：{frame_count}")

    print(
        f"原始有效关节数："
        f"{int(original_valid.sum())}"
    )

    print(
        f"修复后有效关节数："
        f"{int(repaired_valid.sum())}"
    )

    print(
        f"新增有效关节数："
        f"{int(repair_mask.sum())}"
    )

    print("-" * 78)
    print("各关节修复结果")
    print("-" * 78)

    print(
        f"{'ID':<5}"
        f"{'Joint':<20}"
        f"{'Before':>12}"
        f"{'After':>12}"
        f"{'Fixed':>12}"
        f"{'Gain':>12}"
    )

    for joint_id, name in enumerate(JOINT_NAMES):

        before = (
            original_valid[:, joint_id].mean()
            * 100
        )

        after = (
            repaired_valid[:, joint_id].mean()
            * 100
        )

        count = int(
            repair_mask[:, joint_id].sum()
        )

        gain = after - before

        print(
            f"{joint_id:<5}"
            f"{name:<20}"
            f"{before:>11.2f}%"
            f"{after:>11.2f}%"
            f"{count:>12}"
            f"{gain:>11.2f}%"
        )

    # ========================================================
    # 全身完整性分析
    # ========================================================

    original_full = original_valid.all(axis=1)

    repaired_full = repaired_valid.all(axis=1)

    original_average = (
        original_valid.sum(axis=1).mean()
    )

    repaired_average = (
        repaired_valid.sum(axis=1).mean()
    )

    print("-" * 78)
    print("全身完整性分析")
    print("-" * 78)

    print(
        f"修复前平均有效关节数："
        f"{original_average:.3f}/12"
    )

    print(
        f"修复后平均有效关节数："
        f"{repaired_average:.3f}/12"
    )

    print(
        f"修复前全身有效帧数："
        f"{int(original_full.sum())}"
    )

    print(
        f"修复后全身有效帧数："
        f"{int(repaired_full.sum())}"
    )

    print(
        f"修复前全身有效率："
        f"{original_full.mean() * 100:.2f}%"
    )

    print(
        f"修复后全身有效率："
        f"{repaired_full.mean() * 100:.2f}%"
    )

    # ========================================================
    # Unity评分覆盖率分析
    # ========================================================

    original_coverage = calculate_coverage(
        original,
        original_valid
    )

    repaired_coverage = calculate_coverage(
        repaired,
        repaired_valid
    )

    # 避免浮点数误差影响0.60边界判断
    original_scoreable = (
        original_coverage >= 0.60 - 1e-9
    )

    repaired_scoreable = (
        repaired_coverage >= 0.60 - 1e-9
    )

    print("-" * 78)
    print("Unity标准动作评分覆盖率分析")
    print("-" * 78)

    print(
        f"修复前平均有效骨骼权重："
        f"{original_coverage.mean() * 100:.2f}%"
    )

    print(
        f"修复后平均有效骨骼权重："
        f"{repaired_coverage.mean() * 100:.2f}%"
    )

    print(
        f"修复前可评分帧数："
        f"{int(original_scoreable.sum())}"
    )

    print(
        f"修复后可评分帧数："
        f"{int(repaired_scoreable.sum())}"
    )

    print(
        f"修复前可评分帧占比："
        f"{original_scoreable.mean() * 100:.2f}%"
    )

    print(
        f"修复后可评分帧占比："
        f"{repaired_scoreable.mean() * 100:.2f}%"
    )

    print(
        f"新增可评分帧数："
        f"{int(repaired_scoreable.sum()) - int(original_scoreable.sum())}"
    )

    # ========================================================
    # 剩余不可评分区间
    # ========================================================

    print("-" * 78)
    print("修复后剩余不可评分区间")
    print("-" * 78)

    print_invalid_segments(
        repaired_scoreable,
        repaired_time,
        fps
    )

    # ========================================================
    # 数据安全性检查
    # ========================================================

    print("-" * 78)
    print("数据完整性检查")
    print("-" * 78)

    # 检查时间戳保持一致
    timestamps_ok = np.array_equal(
        original_time,
        repaired_time
    )

    # 检查原始有效关节没有被修改
    original_points_ok = np.array_equal(
        original[original_valid],
        repaired[original_valid],
        equal_nan=True
    )

    # 检查没有删除原始有效关节
    original_valid_ok = bool(
        np.all(repaired_valid[original_valid])
    )

    # 检查人体完全丢失区间
    person_missing = (
        ~detected
        | ~original_valid.any(axis=1)
    )

    missing_person_ok = not np.any(
        repair_mask[person_missing]
    )

    # 检查修复标记是否正确
    mask_ok = np.array_equal(
        repair_mask,
        repaired_valid & ~original_valid
    )

    # 检查修复后数值是否合法
    fixed_points = repaired[repair_mask]

    values_ok = bool(
        np.all(np.isfinite(fixed_points))
        and np.all(fixed_points[:, :2] >= 0.0)
        and np.all(fixed_points[:, :2] <= 1.0)
        and np.all(
            fixed_points[:, 2] >= cfg.min_confidence
        )
        and np.all(fixed_points[:, 2] <= 1.0)
    )

    # 检查是否错误修复长时间缺失区间
    long_gap_ok = True

    for joint_id in range(12):

        segments = find_missing_segments(
            original_valid[:, joint_id]
        )

        for start, end in segments:

            count = end - start + 1

            if (
                count > cfg.max_missing_frames
                or start == 0
                or end == frame_count - 1
            ):

                if np.any(
                    repair_mask[start:end + 1, joint_id]
                ):
                    long_gap_ok = False

    # 检查是否存在评分覆盖率下降
    coverage_ok = bool(
        np.all(
            repaired_coverage
            >= original_coverage - 1e-9
        )
    )

    results = {
        "时间戳一致性": timestamps_ok,
        "原始有效关节坐标保护": original_points_ok,
        "原始有效关节保留": original_valid_ok,
        "人体完全丢失区间保护": missing_person_ok,
        "修复标记一致性": mask_ok,
        "修复数据合法性": values_ok,
        "长时间缺失及边界保护": long_gap_ok,
        "评分覆盖率未下降": coverage_ok
    }

    for name, passed in results.items():

        status = "通过" if passed else "未通过"

        print(f"{name}：{status}")

    print("=" * 78)

    if all(results.values()):

        print("全部数据完整性检查通过")

    else:

        print("存在数据修复异常，请检查")
        raise SystemExit(1)

    print("=" * 78)


if __name__ == "__main__":
    main()