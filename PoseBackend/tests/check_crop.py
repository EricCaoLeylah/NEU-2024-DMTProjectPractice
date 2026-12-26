"""
文件名称：check_crop.py

主要功能：
1. 分析不可评分时间区间
2. 统计人体横向活动范围
3. 自动计算不同裁剪比例
4. 可视化裁剪区域
5. 标记出画关键点

按键：
1：9:16
2：2:3
3：3:4
4：4:5
5：1:1
B：裁剪后画面预览
N：跳转至下一个不完整帧区间
空格：暂停或继续
Q：退出
"""

import cv2
import sys
import numpy as np

from pathlib import Path


# ==========================================
# 1. 导入项目模块
# ==========================================

PROJECT_ROOT = Path(__file__).resolve().parents[1]

sys.path.insert(0, str(PROJECT_ROOT))

from src.offline.crop_analyzer import (

    analyze_crops,

    calculate_coverage,

    find_invalid_segments
)


# ==========================================
# 2. 文件路径配置
# ==========================================

SONG_ID = "dance_01"

DATA_PATH = (

    PROJECT_ROOT

    / "data"

    / "temp"

    / f"{SONG_ID}_raw.npz"
)

VIDEO_PATH = (

    PROJECT_ROOT

    / "data"

    / "videos"

    / f"{SONG_ID}.mp4"
)


# ==========================================
# 3. 基础参数
# ==========================================

# 原始视频左右安全边距
MARGIN = 60

# 最低评分覆盖率
MIN_COVERAGE = 0.60

# 是否开启画面预览
SHOW_PREVIEW = True

WINDOW_NAME = "DanceVision - Crop Analyzer"


# ==========================================
# 4. 时间格式转换
# ==========================================

def format_time(seconds):

    total_ms = round(seconds * 1000)

    minutes, remainder = divmod(total_ms, 60000)

    seconds, milliseconds = divmod(remainder, 1000)

    return (
        f"{minutes:02d}:"
        f"{seconds:02d}."
        f"{milliseconds:03d}"
    )


# ==========================================
# 5. 输出连续异常区间
# ==========================================

def print_invalid_segments(
    valid,
    timestamps,
    fps,
    title
):

    segments = find_invalid_segments(valid)

    print("=" * 75)

    print(title)

    print("=" * 75)

    if not segments:

        print("没有发现异常区间")

        return

    print(f"异常区间数量：{len(segments)}")

    print("-" * 75)

    for start, end in segments:

        frame_count = end - start + 1

        start_seconds = timestamps[start] / 1000

        end_seconds = (
            timestamps[end] / 1000 + 1 / fps
        )

        duration = end_seconds - start_seconds

        print(

            f"帧编号：{start}~{end} | "

            f"时间：{format_time(start_seconds)}"
            f"~{format_time(end_seconds)} | "

            f"缺失：{frame_count}帧 | "

            f"持续：{duration:.3f}秒"
        )


# ==========================================
# 6. 缩放预览画面
# ==========================================

def resize_preview(image):

    h, w = image.shape[:2]

    scale = min(
        1280 / w,
        800 / h,
        1.0
    )

    return cv2.resize(

        image,

        (
            max(1, round(w * scale)),
            max(1, round(h * scale))
        ),

        interpolation=cv2.INTER_AREA
    )


# ==========================================
# 7. 裁剪区域可视化
# ==========================================

def preview_crops(
    results,
    raw_landmarks,
    left_bounds,
    right_bounds,
    eligible,
    fps
):

    cap = cv2.VideoCapture(str(VIDEO_PATH))

    try:

        if not cap.isOpened():

            raise RuntimeError("无法打开原始视频")

        # 默认选择3:4裁剪
        selected = 2

        # 是否仅显示裁剪后的画面
        crop_only = False

        paused = False

        frame_index = 0

        current_frame = None

        # 是否需要读取新画面
        need_read = True

        print("=" * 75)

        print("裁剪画面预览")

        print("1：9:16")

        print("2：2:3")

        print("3：3:4")

        print("4：4:5")

        print("5：1:1")

        print("B：切换裁剪后画面")

        print("N：跳转至下一处边界风险")

        print("空格：暂停或继续")

        print("Q：退出")

        print("=" * 75)

        while frame_index < len(raw_landmarks):

            if need_read:

                success, current_frame = cap.read()

                if not success:

                    break

                need_read = False

            image = current_frame.copy()

            height, width = image.shape[:2]

            result = results[selected]

            left = result.left

            right = result.right

            # 判断当前帧人体是否满足安全边距
            if not eligible[frame_index]:

                status = "UNVERIFIED"

                color = (0, 255, 255)

            elif (

                left_bounds[frame_index] - MARGIN >= left

                and right_bounds[frame_index] + MARGIN < right
            ):

                status = "SAFE"

                color = (0, 255, 0)

            else:

                status = "CROP RISK"

                color = (0, 0, 255)

            # 非纯裁剪预览模式
            if not crop_only:

                # 裁剪范围外的区域暗化
                image[:, :left] = (

                    image[:, :left] * 0.35

                ).astype(np.uint8)

                image[:, right:] = (

                    image[:, right:] * 0.35

                ).astype(np.uint8)

                # 绘制裁剪边界
                cv2.rectangle(

                    image,

                    (left, 0),

                    (right - 1, height - 1),

                    color,

                    8
                )

                # 绘制预留安全边距
                cv2.rectangle(

                    image,

                    (left + MARGIN, 0),

                    (right - 1 - MARGIN, height - 1),

                    (0, 255, 255),

                    3
                )

                # 绘制人体关键点
                points = raw_landmarks[frame_index]

                for point in points:

                    x, y, z, visibility, presence = point

                    if (

                        not np.isfinite(x)

                        or not np.isfinite(y)

                        or not np.isfinite(visibility)

                        or visibility < 0.5
                    ):

                        continue

                    px = round(float(x) * (width - 1))

                    py = round(float(y) * (height - 1))

                    if not (
                        0 <= px < width
                        and 0 <= py < height
                    ):

                        continue

                    # 范围内绿色，范围外红色
                    if left <= px < right:

                        point_color = (0, 255, 0)

                    else:

                        point_color = (0, 0, 255)

                    cv2.circle(

                        image,

                        (px, py),

                        12,

                        point_color,

                        -1
                    )

            else:

                # 仅显示裁剪后的画面
                image = image[:, left:right]

            display = resize_preview(image)

            information = [

                f"Ratio: {result.ratio_name}",

                f"Frame: {frame_index}",

                f"Time: {frame_index / fps:.2f}s",

                f"Status: {status}",

                f"Safe rate: {result.complete_rate:.2f}%"
            ]

            # 显示调试信息
            for i, text in enumerate(information):

                position = (15, 30 + i * 30)

                # 黑色描边
                cv2.putText(

                    display,

                    text,

                    position,

                    cv2.FONT_HERSHEY_SIMPLEX,

                    0.65,

                    (0, 0, 0),

                    4,

                    cv2.LINE_AA
                )

                # 状态文字
                cv2.putText(

                    display,

                    text,

                    position,

                    cv2.FONT_HERSHEY_SIMPLEX,

                    0.65,

                    color,

                    2,

                    cv2.LINE_AA
                )

            cv2.imshow(
                WINDOW_NAME,
                display
            )

            # 暂停状态下保持响应键盘
            delay = 30 if paused else 1

            key = cv2.waitKey(delay) & 0xFF

            # 退出
            if key in (ord("q"), ord("Q"), 27):

                break

            # 切换比例
            if ord("1") <= key <= ord("5"):

                selected = key - ord("1")

                continue

            # 切换裁剪模式
            if key in (ord("b"), ord("B")):

                crop_only = not crop_only

                continue

            # 暂停
            if key == 32:

                paused = not paused

                continue

            # 跳转至下一处裁剪风险区间
            if key in (ord("n"), ord("N")):

                risk_mask = (

                    eligible

                    & (

                        (left_bounds - MARGIN < left)

                        | (right_bounds + MARGIN >= right)
                    )
                )

                # 获取风险区间的起始位置
                starts = np.flatnonzero(

                    risk_mask

                    & ~np.r_[False, risk_mask[:-1]]
                )

                next_starts = starts[
                    starts > frame_index
                ]

                if len(next_starts) > 0:

                    frame_index = int(next_starts[0])

                    cap.set(

                        cv2.CAP_PROP_POS_FRAMES,

                        frame_index
                    )

                    need_read = True

                    paused = True

                else:

                    print("没有更多裁剪风险区间")

                continue

            # 检查窗口是否被关闭
            if cv2.getWindowProperty(
                WINDOW_NAME,
                cv2.WND_PROP_VISIBLE
            ) < 1:

                break

            if not paused:

                frame_index += 1

                need_read = True

    finally:

        cap.release()

        cv2.destroyAllWindows()


# ==========================================
# 8. 主程序
# ==========================================

def main():

    print("=" * 75)

    print("DanceVision 视频裁剪及异常区间分析")

    print("=" * 75)

    if not DATA_PATH.is_file():

        raise FileNotFoundError(
            f"未找到动作缓存：{DATA_PATH}"
        )

    # 加载动作缓存
    with np.load(
        DATA_PATH,
        allow_pickle=False
    ) as data:

        width = int(data["width"])

        height = int(data["height"])

        fps = float(data["fps"])

        timestamps = data["timestamps"]

        raw_landmarks = data["raw_landmarks"]

        core_landmarks = data["core_landmarks"]

        valid_mask = data["valid_mask"]

        detected = data["detected"]

    # ======================================
    # 9. 检查人体未检测区间
    # ======================================

    print_invalid_segments(

        detected,

        timestamps,

        fps,

        "人体完全丢失区间"
    )

    # ======================================
    # 10. 检查不可评分区间
    # ======================================

    coverage = calculate_coverage(

        core_landmarks,

        valid_mask
    )

    scoreable = coverage >= MIN_COVERAGE - 1e-8

    print_invalid_segments(

        scoreable,

        timestamps,

        fps,

        "标准动作不可评分区间"
    )

    # ======================================
    # 11. 执行裁剪分析
    # ======================================

    results, left_bounds, right_bounds, eligible = (
        analyze_crops(

            raw_landmarks,

            core_landmarks,

            valid_mask,

            width,

            height,

            margin=MARGIN
        )
    )

    body_widths = (

        right_bounds[eligible]

        - left_bounds[eligible]
    )

    body_centers = (

        right_bounds[eligible]

        + left_bounds[eligible]

    ) / 2

    # ======================================
    # 12. 输出人体活动范围
    # ======================================

    print("=" * 75)

    print("人体活动范围分析")

    print("=" * 75)

    print(f"视频尺寸：{width} x {height}")

    print(f"视频总帧数：{len(timestamps)}")

    print(f"可评估帧数：{np.sum(eligible)}")

    print(
        f"未参与裁剪评估帧数："
        f"{np.sum(~eligible)}"
    )

    print(
        f"人体最左位置："
        f"{np.min(left_bounds[eligible]):.1f} px"
    )

    print(
        f"人体最右位置："
        f"{np.max(right_bounds[eligible]):.1f} px"
    )

    print(
        f"人体平均宽度："
        f"{np.mean(body_widths):.1f} px"
    )

    print(
        f"人体最大宽度："
        f"{np.max(body_widths):.1f} px"
    )

    print(
        f"人体宽度95百分位："
        f"{np.percentile(body_widths, 95):.1f} px"
    )

    print(
        f"人体中心中位数："
        f"{np.median(body_centers):.1f} px"
    )

    print(
        f"人体中心横向移动范围："
        f"{np.ptp(body_centers):.1f} px"
    )

    print(f"左右安全边距：{MARGIN} px")

    # ======================================
    # 13. 输出不同裁剪方案
    # ======================================

    print("=" * 75)

    print("不同裁剪比例适配结果")

    print("=" * 75)

    for result in results:

        print(f"裁剪比例：{result.ratio_name}")

        print(
            f"裁剪分辨率："
            f"{result.crop_width} x "
            f"{result.crop_height}"
        )

        print(
            f"最佳左边界：{result.left} px"
        )

        print(
            f"最佳右边界：{result.right} px"
        )

        print(
            f"最佳中心位置：{result.center:.1f} px"
        )

        print(
            f"满足安全边距的帧数："
            f"{result.complete_frames}/"
            f"{result.eligible_frames}"
        )

        print(
            f"安全边距满足率："
            f"{result.complete_rate:.2f}%"
        )

        print(
            f"手腕被裁剪率："
            f"{result.wrist_cut_rate:.2f}%"
        )

        print(
            f"脚踝被裁剪率："
            f"{result.ankle_cut_rate:.2f}%"
        )

        print("-" * 75)

    # ======================================
    # 14. 初步推荐裁剪比例
    # ======================================

    recommended = None

    for result in results:

        if (

            result.complete_rate >= 99

            and result.wrist_cut_rate <= 0.5

            and result.ankle_cut_rate <= 0.5
        ):

            recommended = result

            break

    print("=" * 75)

    print("初步裁剪建议")

    print("=" * 75)

    if recommended is not None:

        print(
            f"建议固定裁剪比例："
            f"{recommended.ratio_name}"
        )

        print(
            f"建议裁剪起点X："
            f"{recommended.left}"
        )

        print(
            f"建议裁剪宽度："
            f"{recommended.crop_width}"
        )

        print(
            f"建议裁剪高度："
            f"{recommended.crop_height}"
        )

    else:

        print("没有固定裁剪比例达到设定要求")

        print("建议考虑动态裁剪或扩大画面保留范围")

    print("以上结果仍需要结合视频预览进行确认")

    print("=" * 75)

    # ======================================
    # 15. 可视化裁剪预览
    # ======================================

    if SHOW_PREVIEW:

        preview_crops(

            results,

            raw_landmarks,

            left_bounds,

            right_bounds,

            eligible,

            fps
        )


if __name__ == "__main__":

    main()