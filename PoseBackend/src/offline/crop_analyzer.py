"""
文件名称：crop_analyzer.py

主要功能：
1. 加载离线人体动作缓存
2. 计算人体横向活动范围
3. 计算不同裁剪比例的最佳固定裁剪位置
4. 统计人体关键点保留率
5. 统计左右手腕和脚踝裁剪情况
6. 为后续视频裁剪提供参数
"""

import numpy as np

from dataclasses import dataclass


# ==========================================
# 1. 备选裁剪比例
# ==========================================

CROP_RATIOS = [

    ("9:16", 9, 16),

    ("2:3", 2, 3),

    ("3:4", 3, 4),

    ("4:5", 4, 5),

    ("1:1", 1, 1)
]


# ==========================================
# 2. 评分骨骼权重
# ==========================================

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


# ==========================================
# 3. 裁剪分析结果
# ==========================================

@dataclass(frozen=True)
class CropResult:

    # 裁剪比例名称
    ratio_name: str

    # 裁剪窗口宽度
    crop_width: int

    # 裁剪窗口高度
    crop_height: int

    # 裁剪左边界
    left: int

    # 裁剪右边界
    right: int

    # 裁剪中心
    center: float

    # 可用于评估的总帧数
    eligible_frames: int

    # 满足安全边距的帧数
    complete_frames: int

    # 满足安全边距的比例
    complete_rate: float

    # 手腕被裁剪比例
    wrist_cut_rate: float

    # 脚踝被裁剪比例
    ankle_cut_rate: float


# ==========================================
# 4. 计算每帧有效骨骼权重
# ==========================================

def calculate_coverage(core_landmarks, valid_mask):

    frame_count = len(valid_mask)

    coverage = np.zeros(
        frame_count,
        dtype=np.float64
    )

    for start, end, weight in SCORING_BONES:

        # 检查骨骼两端关节是否有效
        valid_bone = (

            valid_mask[:, start]

            & valid_mask[:, end]
        )

        # 计算方向向量
        direction = (

            core_landmarks[:, end, :2]

            - core_landmarks[:, start, :2]
        )

        # 计算长度平方
        length_squared = np.sum(

            direction ** 2,

            axis=1
        )

        valid_bone = (

            valid_bone

            & np.isfinite(length_squared)

            & (length_squared >= 0.000001)
        )

        coverage[valid_bone] += weight

    return coverage


# ==========================================
# 5. 查找连续异常区间
# ==========================================

def find_invalid_segments(valid_mask):

    segments = []

    start = None

    for index, valid in enumerate(valid_mask):

        # 进入异常区间
        if not valid and start is None:

            start = index

        # 离开异常区间
        elif valid and start is not None:

            segments.append(
                (start, index - 1)
            )

            start = None

    # 处理视频结尾的异常区间
    if start is not None:

        segments.append(
            (start, len(valid_mask) - 1)
        )

    return segments


# ==========================================
# 6. 计算人体横向边界
# ==========================================

def calculate_body_bounds(
    raw_landmarks,
    valid_mask,
    width,
    height,
    confidence_threshold=0.5
):
    """
    根据33个关键点估算人体左右边界。

    仅统计具有足够可见性的关节。

    返回：
        左边界数组
        右边界数组
        可评估帧标记
    """

    # 获取归一化坐标
    x = raw_landmarks[:, :, 0]

    y = raw_landmarks[:, :, 1]

    visibility = raw_landmarks[:, :, 3]

    # 判断关键点是否有效
    visible = (

        np.isfinite(x)

        & np.isfinite(y)

        & (visibility >= confidence_threshold)

        & (x >= 0)

        & (x <= 1)

        & (y >= 0)

        & (y <= 1)
    )

    # 转换为原视频像素坐标
    x_pixels = x * (width - 1)

    # 无效关节不参与边界计算
    left_values = np.where(
        visible,
        x_pixels,
        np.inf
    )

    right_values = np.where(
        visible,
        x_pixels,
        -np.inf
    )

    # 获取每一帧人体左右边界
    left_bounds = np.min(
        left_values,
        axis=1
    )

    right_bounds = np.max(
        right_values,
        axis=1
    )

    # 为避免关节缺失造成裁剪完整率虚高
    # 仅使用12个核心关节全部有效的帧
    eligible = (

        np.all(valid_mask, axis=1)

        & np.isfinite(left_bounds)

        & np.isfinite(right_bounds)
    )

    return left_bounds, right_bounds, eligible


# ==========================================
# 7. 统计特定关节被裁剪的比例
# ==========================================

def calculate_joint_cut_rate(
    core_landmarks,
    valid_mask,
    joint_ids,
    width,
    left,
    right
):

    # 获取指定关节的横向像素坐标
    x = (

        core_landmarks[:, joint_ids, 0]

        * (width - 1)
    )

    # 检查指定关节是否全部有效
    valid = np.all(

        valid_mask[:, joint_ids],

        axis=1
    )

    # 任意一个指定关节出画
    outside = np.any(

        (x < left) | (x >= right),

        axis=1
    )

    valid_count = np.sum(valid)

    if valid_count == 0:

        return float("nan")

    cut_count = np.sum(
        outside & valid
    )

    return cut_count / valid_count * 100


# ==========================================
# 8. 寻找最佳固定裁剪窗口
# ==========================================

def find_best_crop(
    ratio_name,
    ratio_width,
    ratio_height,
    width,
    height,
    left_bounds,
    right_bounds,
    eligible,
    core_landmarks,
    valid_mask,
    margin=60
):
    """
    自动搜索最佳固定裁剪位置。

    margin表示人体左右预留的安全边距。
    单位为原始4K视频像素。
    """

    # 根据比例计算裁剪宽度
    crop_width = round(

        height * ratio_width / ratio_height
    )

    # 调整为偶数宽度
    if crop_width % 2 != 0:

        crop_width += 1

    if crop_width > width:

        raise ValueError(
            f"{ratio_name}裁剪宽度超过视频宽度"
        )

    # 获取有效人体边界
    body_left = left_bounds[eligible]

    body_right = right_bounds[eligible]

    if len(body_left) == 0:

        raise ValueError(
            "没有足够的有效人体帧用于裁剪分析"
        )

    # 增加左右安全边距
    body_left = body_left - margin

    body_right = body_right + margin

    best_left = 0

    best_count = -1

    best_center_distance = float("inf")

    # 根据人体中心位置中位数确定优先裁剪中心
    body_center = np.median(

        (body_left + body_right) / 2
    )

    # 每次移动2个像素
    # 保持裁剪起点为偶数
    for left in range(

        0,

        width - crop_width + 1,

        2
    ):

        right = left + crop_width

        # 判断人体是否完整位于裁剪区域
        inside = (

            (body_left >= left)

            & (body_right < right)
        )

        count = np.sum(inside)

        # 当前裁剪窗口中心
        center = left + crop_width / 2

        center_distance = abs(
            center - body_center
        )

        # 优先选择完整帧数最多的位置
        # 数量相同时选择更靠近人体中心的位置
        if (

            count > best_count

            or (

                count == best_count

                and center_distance < best_center_distance
            )
        ):

            best_left = left

            best_count = int(count)

            best_center_distance = center_distance

    best_right = best_left + crop_width

    best_center = best_left + crop_width / 2

    # 计算完整率
    complete_rate = (

        best_count / len(body_left) * 100
    )

    # 计算左右手腕被裁剪的比例
    wrist_cut_rate = calculate_joint_cut_rate(

        core_landmarks,

        valid_mask,

        [4, 5],

        width,

        best_left,

        best_right
    )

    # 计算左右脚踝被裁剪的比例
    ankle_cut_rate = calculate_joint_cut_rate(

        core_landmarks,

        valid_mask,

        [10, 11],

        width,

        best_left,

        best_right
    )

    return CropResult(

        ratio_name=ratio_name,

        crop_width=crop_width,

        crop_height=height,

        left=best_left,

        right=best_right,

        center=best_center,

        eligible_frames=len(body_left),

        complete_frames=best_count,

        complete_rate=complete_rate,

        wrist_cut_rate=wrist_cut_rate,

        ankle_cut_rate=ankle_cut_rate
    )


# ==========================================
# 9. 综合裁剪分析
# ==========================================

def analyze_crops(
    raw_landmarks,
    core_landmarks,
    valid_mask,
    width,
    height,
    margin=60
):

    # 计算人体活动边界
    left_bounds, right_bounds, eligible = (
        calculate_body_bounds(

            raw_landmarks,

            valid_mask,

            width,

            height
        )
    )

    if not np.any(eligible):

        raise ValueError(
            "不存在可评估的人体帧"
        )

    # 保存所有比例的分析结果
    results = []

    for name, ratio_w, ratio_h in CROP_RATIOS:

        result = find_best_crop(

            ratio_name=name,

            ratio_width=ratio_w,

            ratio_height=ratio_h,

            width=width,

            height=height,

            left_bounds=left_bounds,

            right_bounds=right_bounds,

            eligible=eligible,

            core_landmarks=core_landmarks,

            valid_mask=valid_mask,

            margin=margin
        )

        results.append(result)

    return results, left_bounds, right_bounds, eligible