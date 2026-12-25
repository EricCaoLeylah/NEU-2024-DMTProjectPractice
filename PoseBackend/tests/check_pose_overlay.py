"""
DanceVision 原始动作与平滑动作可视化对比

功能：
1. 播放3:4裁剪后的舞蹈视频
2. 显示原始人体骨骼
3. 显示平滑后人体骨骼
4. 显示二者之间的坐标差异
5. 支持暂停、逐帧查看和异常帧跳转
6. 支持保存调试截图

注意：
本程序只读取视频和动作缓存，不修改原始数据。
"""

from pathlib import Path
import sys
import time

import cv2
import numpy as np


# ============================================================
# 项目路径
# ============================================================

PROJECT_ROOT = Path(__file__).resolve().parents[1]

if str(PROJECT_ROOT) not in sys.path:

    sys.path.insert(
        0,
        str(PROJECT_ROOT)
    )


from src.offline.video_exporter import VideoExportConfig


# ============================================================
# 文件路径
# ============================================================

CONFIG = VideoExportConfig()

VIDEO_PATH = CONFIG.output_path

TEMP_DIR = PROJECT_ROOT / "data" / "temp"

RAW_PATH = (
    TEMP_DIR / f"{CONFIG.song_id}_raw.npz"
)

SMOOTH_PATH = (
    TEMP_DIR / f"{CONFIG.song_id}_smoothed.npz"
)

SCREENSHOT_DIR = TEMP_DIR / "screenshots"


# ============================================================
# 显示参数
# ============================================================

WINDOW_NAME = "DanceVision - Pose Comparison"

# 预览窗口大小
DISPLAY_WIDTH = 600

DISPLAY_HEIGHT = 800

# 较大坐标调整的提示阈值
# 单位为原始4K视频像素
WARNING_DISTANCE = 100.0


# ============================================================
# 骨骼连接关系
# ============================================================

BONES = (
    # 左右肩膀
    (0, 1),

    # 左臂
    (0, 2),
    (2, 4),

    # 右臂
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
)


# ============================================================
# 重点检查帧
# ============================================================

IMPORTANT_FRAMES = (
    1481,
    1551,
    1608,
    2951,
    2957,
    3551,
    3761,
    4450,
    5434
)


# ============================================================
# 颜色配置
# OpenCV使用BGR颜色顺序
# ============================================================

RAW_COLOR = (0, 150, 255)

SMOOTH_COLOR = (0, 255, 80)

WARNING_COLOR = (0, 0, 255)

WHITE = (255, 255, 255)

BLACK = (0, 0, 0)


# ============================================================
# 坐标转换
# ============================================================

def convert_position(
    point: np.ndarray
) -> tuple[int, int]:
    """
    将原始视频归一化坐标转换为预览窗口坐标。
    """

    # 还原原始4K像素坐标
    original_x = (
        float(point[0]) * CONFIG.source_width
    )

    original_y = (
        float(point[1]) * CONFIG.source_height
    )

    # 减去裁剪起点
    cropped_x = original_x - CONFIG.crop_x

    cropped_y = original_y - CONFIG.crop_y

    # 缩放至预览窗口
    display_x = (
        cropped_x
        / CONFIG.crop_width
        * DISPLAY_WIDTH
    )

    display_y = (
        cropped_y
        / CONFIG.crop_height
        * DISPLAY_HEIGHT
    )

    return (
        int(round(display_x)),
        int(round(display_y))
    )


# ============================================================
# 绘制人体骨骼
# ============================================================

def draw_skeleton(
    image: np.ndarray,
    landmarks: np.ndarray,
    valid_mask: np.ndarray,
    color: tuple,
    thickness: int = 2
):
    """在图像上绘制人体关节与骨骼。"""

    positions = {}

    for joint_id in range(12):

        if not valid_mask[joint_id]:
            continue

        point = landmarks[joint_id]

        if not np.all(np.isfinite(point[:2])):
            continue

        positions[joint_id] = convert_position(
            point
        )

    # 绘制骨骼连接线
    for start, end in BONES:

        if start not in positions:
            continue

        if end not in positions:
            continue

        cv2.line(
            image,
            positions[start],
            positions[end],
            color,
            thickness,
            cv2.LINE_AA
        )

    # 绘制关节圆点
    for position in positions.values():

        cv2.circle(
            image,
            position,
            5,
            BLACK,
            -1,
            cv2.LINE_AA
        )

        cv2.circle(
            image,
            position,
            4,
            color,
            -1,
            cv2.LINE_AA
        )


# ============================================================
# 显示坐标差异
# ============================================================

def draw_differences(
    image: np.ndarray,
    raw: np.ndarray,
    smooth: np.ndarray,
    raw_valid: np.ndarray,
    smooth_valid: np.ndarray
):
    """
    标记原始坐标与平滑坐标差异较大的关节。
    """

    max_distance = 0.0

    warning_count = 0

    scale = np.array(
        [
            CONFIG.source_width,
            CONFIG.source_height
        ],
        dtype=np.float64
    )

    for joint_id in range(12):

        if not (
            raw_valid[joint_id]
            and smooth_valid[joint_id]
        ):
            continue

        delta = (
            raw[joint_id, :2]
            - smooth[joint_id, :2]
        ) * scale

        if not np.all(np.isfinite(delta)):
            continue

        distance = float(
            np.linalg.norm(delta)
        )

        max_distance = max(
            max_distance,
            distance
        )

        if distance < WARNING_DISTANCE:
            continue

        warning_count += 1

        raw_position = convert_position(
            raw[joint_id]
        )

        smooth_position = convert_position(
            smooth[joint_id]
        )

        # 绘制红色差异连接线
        cv2.line(
            image,
            raw_position,
            smooth_position,
            WARNING_COLOR,
            2,
            cv2.LINE_AA
        )

        # 标记平滑后的关节位置
        cv2.circle(
            image,
            smooth_position,
            9,
            WARNING_COLOR,
            2,
            cv2.LINE_AA
        )

    return max_distance, warning_count


# ============================================================
# 绘制调试信息
# ============================================================

def draw_text(
    image: np.ndarray,
    text: str,
    x: int,
    y: int,
    color=WHITE
):
    """绘制带黑色描边的文字。"""

    cv2.putText(
        image,
        text,
        (x, y),
        cv2.FONT_HERSHEY_SIMPLEX,
        0.54,
        BLACK,
        4,
        cv2.LINE_AA
    )

    cv2.putText(
        image,
        text,
        (x, y),
        cv2.FONT_HERSHEY_SIMPLEX,
        0.54,
        color,
        1,
        cv2.LINE_AA
    )


# ============================================================
# 时间格式转换
# ============================================================

def format_time(timestamp_ms: int) -> str:

    minutes = timestamp_ms // 60000

    seconds = (timestamp_ms % 60000) // 1000

    milliseconds = timestamp_ms % 1000

    return (
        f"{minutes:02d}:"
        f"{seconds:02d}."
        f"{milliseconds:03d}"
    )


# ============================================================
# 主程序
# ============================================================

def main():

    print("=" * 70)
    print("DanceVision 人体骨骼可视化对比")
    print("=" * 70)

    # 检查需要的文件
    for path in (
        VIDEO_PATH,
        RAW_PATH,
        SMOOTH_PATH
    ):

        if not path.is_file():

            raise FileNotFoundError(
                f"未找到文件：{path}"
            )

    # 加载原始动作数据
    with np.load(
        RAW_PATH,
        allow_pickle=False
    ) as data:

        raw_landmarks = (
            data["core_landmarks"].copy()
        )

        raw_valid = (
            data["valid_mask"].astype(bool)
        )

        timestamps = (
            data["timestamps"].copy()
        )

        source_fps = float(data["fps"])

        source_width = int(data["width"])

        source_height = int(data["height"])

    # 加载平滑动作数据
    with np.load(
        SMOOTH_PATH,
        allow_pickle=False
    ) as data:

        smooth_landmarks = (
            data["core_landmarks"].copy()
        )

        smooth_valid = (
            data["valid_mask"].astype(bool)
        )

        smooth_timestamps = (
            data["timestamps"].copy()
        )

    if not np.array_equal(
        timestamps,
        smooth_timestamps
    ):

        raise ValueError(
            "原始数据与平滑数据时间戳不一致"
        )

    if raw_landmarks.shape != smooth_landmarks.shape:

        raise ValueError(
            "原始数据与平滑数据尺寸不一致"
        )

    if (
        source_width != CONFIG.source_width
        or source_height != CONFIG.source_height
    ):

        raise ValueError(
            "原始动作数据尺寸与视频裁剪配置不一致"
        )

    # 打开裁剪后的舞蹈视频
    cap = cv2.VideoCapture(
        str(VIDEO_PATH)
    )

    if not cap.isOpened():

        cap.release()

        raise RuntimeError(
            "无法打开舞蹈视频"
        )

    try:

        video_fps = cap.get(
            cv2.CAP_PROP_FPS
        )

        video_frames = int(
            cap.get(cv2.CAP_PROP_FRAME_COUNT)
        )

        video_width = int(
            cap.get(cv2.CAP_PROP_FRAME_WIDTH)
        )

        video_height = int(
            cap.get(cv2.CAP_PROP_FRAME_HEIGHT)
        )

        total_frames = len(timestamps)

        if video_frames != total_frames:

            raise ValueError(
                "视频帧数与动作数据帧数不一致"
            )

        if (
            video_fps <= 0
            or abs(video_fps - source_fps) > 0.01
        ):

            raise ValueError(
                "视频帧率与动作数据帧率不一致"
            )

        if (
            video_width != CONFIG.output_width
            or video_height != CONFIG.output_height
        ):

            raise ValueError(
                "播放视频尺寸与导出配置不一致"
            )

        print(f"视频尺寸：{video_width} x {video_height}")

        print(f"视频帧率：{video_fps:.3f} FPS")

        print(f"视频总帧数：{total_frames}")

        print("-" * 70)
        print("快捷键说明")
        print("-" * 70)

        print("1：仅显示原始骨骼")
        print("2：仅显示平滑骨骼")
        print("3：同时显示两组骨骼")
        print("4：仅显示原始视频")
        print("空格：暂停或继续")
        print("A：上一帧")
        print("D：下一帧")
        print("J：后退30帧")
        print("L：前进30帧")
        print("N：下一个重点检查帧")
        print("B：上一个重点检查帧")
        print("V：切换播放速度")
        print("R：返回视频开头")
        print("P：保存当前截图")
        print("Q / ESC：退出程序")

        print("-" * 70)

        # 创建显示窗口
        cv2.namedWindow(
            WINDOW_NAME,
            cv2.WINDOW_AUTOSIZE
        )

        # 当前视频帧编号
        frame_index = 0

        # 已读取的帧编号
        loaded_index = -1

        # 当前视频画面缓存
        current_frame = None

        # 默认同时显示两组骨骼
        mode = 3

        # 默认正常播放
        paused = False

        # 支持的播放速度
        speeds = [1.0, 0.5, 0.25]

        speed_index = 0

        # 过滤超出视频范围的检查帧
        important_frames = [
            index
            for index in IMPORTANT_FRAMES
            if index < total_frames
        ]

        mode_names = {
            1: "RAW",
            2: "SMOOTHED",
            3: "COMPARE",
            4: "VIDEO ONLY"
        }

        while True:

            loop_start = time.perf_counter()

            # 防止帧编号越界
            frame_index = max(
                0,
                min(frame_index, total_frames - 1)
            )

            # 只有切换至其他帧时才重新读取
            if loaded_index != frame_index:

                # 非连续播放时执行视频定位
                if frame_index != loaded_index + 1:

                    success = cap.set(
                        cv2.CAP_PROP_POS_FRAMES,
                        frame_index
                    )

                    if not success:

                        raise RuntimeError(
                            f"无法跳转至第{frame_index}帧"
                        )

                success, frame = cap.read()

                if not success:

                    raise RuntimeError(
                        f"第{frame_index}帧读取失败"
                    )

                # 检查解码时间戳与动作缓存是否匹配
                actual_ms = cap.get(
                    cv2.CAP_PROP_POS_MSEC
                )

                expected_ms = float(
                    timestamps[frame_index]
                )

                if (
                    not np.isfinite(actual_ms)
                    or abs(actual_ms - expected_ms) > 2.0
                ):

                    raise RuntimeError(
                        f"视频定位时间戳不匹配，"
                        f"目标帧：{frame_index}，"
                        f"预期时间：{expected_ms:.3f} ms，"
                        f"实际时间：{actual_ms:.3f} ms"
                    )

                current_frame = cv2.resize(
                    frame,
                    (DISPLAY_WIDTH, DISPLAY_HEIGHT),
                    interpolation=cv2.INTER_AREA
                )

                loaded_index = frame_index

            # 每次绘制前复制画面
            image = current_frame.copy()

            raw = raw_landmarks[frame_index]

            smooth = smooth_landmarks[frame_index]

            raw_mask = raw_valid[frame_index]

            smooth_mask = smooth_valid[frame_index]

            # 绘制原始骨骼
            if mode in (1, 3):

                draw_skeleton(
                    image,
                    raw,
                    raw_mask,
                    RAW_COLOR,
                    thickness=3
                )

            # 绘制平滑骨骼
            if mode in (2, 3):

                draw_skeleton(
                    image,
                    smooth,
                    smooth_mask,
                    SMOOTH_COLOR,
                    thickness=2
                )

            # 对比模式下显示较大偏差
            if mode == 3:

                max_distance, warning_count = (
                    draw_differences(
                        image,
                        raw,
                        smooth,
                        raw_mask,
                        smooth_mask
                    )
                )

            # 当前视频时间戳
            timestamp_ms = int(
                timestamps[frame_index]
            )

            # 当前播放速度
            speed = speeds[speed_index]

            # 绘制调试信息
            draw_text(
                image,
                f"Frame: {frame_index} / {total_frames - 1}",
                12,
                25
            )

            draw_text(
                image,
                f"Time: {format_time(timestamp_ms)}",
                12,
                49
            )

            draw_text(
                image,
                f"Mode: {mode_names[mode]}",
                12,
                73
            )

            draw_text(
                image,
                f"Speed: {speed:.2f}x",
                12,
                97
            )

            state = "PAUSED" if paused else "PLAYING"

            draw_text(
                image,
                state,
                470,
                25
            )

            if mode in (1, 3):

                draw_text(
                    image,
                    f"RAW: {int(raw_mask.sum())}/12",
                    12,
                    126,
                    RAW_COLOR
                )

            if mode in (2, 3):

                draw_text(
                    image,
                    f"SMOOTH: {int(smooth_mask.sum())}/12",
                    12,
                    150,
                    SMOOTH_COLOR
                )

            if mode == 3:

                draw_text(
                    image,
                    f"Max delta: {max_distance:.1f} px",
                    12,
                    174
                )

                if warning_count > 0:

                    draw_text(
                        image,
                        f"Large delta: {warning_count}",
                        12,
                        198,
                        WARNING_COLOR
                    )

            if frame_index in important_frames:

                draw_text(
                    image,
                    "IMPORTANT FRAME",
                    12,
                    DISPLAY_HEIGHT - 45,
                    WARNING_COLOR
                )

            draw_text(
                image,
                "SPACE: Pause | A/D: Step | N/B: Jump | Q: Quit",
                12,
                DISPLAY_HEIGHT - 15
            )

            # 显示当前画面
            cv2.imshow(
                WINDOW_NAME,
                image
            )

            # 根据播放速度计算等待时间
            if paused:

                delay_ms = 30

            else:

                expected_time = (
                    1.0 / video_fps / speed
                )

                elapsed = (
                    time.perf_counter() - loop_start
                )

                delay_ms = max(
                    1,
                    round(
                        (expected_time - elapsed) * 1000
                    )
                )

            key = cv2.waitKey(delay_ms) & 0xFF

            # 检查窗口是否被关闭
            if cv2.getWindowProperty(
                WINDOW_NAME,
                cv2.WND_PROP_VISIBLE
            ) < 1:

                break

            # 退出
            if key in (27, ord("q"), ord("Q")):

                break

            # 暂停或继续
            elif key == 32:

                paused = not paused

            # 显示模式
            elif key in (
                ord("1"),
                ord("2"),
                ord("3"),
                ord("4")
            ):

                mode = key - ord("0")

            # 上一帧
            elif key in (ord("a"), ord("A")):

                paused = True

                frame_index -= 1

            # 下一帧
            elif key in (ord("d"), ord("D")):

                paused = True

                frame_index += 1

            # 后退30帧
            elif key in (ord("j"), ord("J")):

                paused = True

                frame_index -= 30

            # 前进30帧
            elif key in (ord("l"), ord("L")):

                paused = True

                frame_index += 30

            # 下一个重点检查帧
            elif key in (ord("n"), ord("N")):

                if important_frames:

                    paused = True

                    frame_index = next(
                        (
                            index
                            for index in important_frames
                            if index > frame_index
                        ),
                        important_frames[0]
                    )

                    print(
                        f"跳转至重点检查帧：{frame_index}"
                    )

            # 上一个重点检查帧
            elif key in (ord("b"), ord("B")):

                if important_frames:

                    paused = True

                    frame_index = next(
                        (
                            index
                            for index in reversed(
                                important_frames
                            )
                            if index < frame_index
                        ),
                        important_frames[-1]
                    )

                    print(
                        f"跳转至重点检查帧：{frame_index}"
                    )

            # 切换播放速度
            elif key in (ord("v"), ord("V")):

                speed_index = (
                    speed_index + 1
                ) % len(speeds)

            # 返回开头
            elif key in (ord("r"), ord("R")):

                frame_index = 0

                paused = True

            # 保存截图
            elif key in (ord("p"), ord("P")):

                SCREENSHOT_DIR.mkdir(
                    parents=True,
                    exist_ok=True
                )

                screenshot_path = (
                    SCREENSHOT_DIR
                    / f"frame_{frame_index:05d}_mode_{mode}.png"
                )

                # 支持包含中文的Windows路径
                success, encoded = cv2.imencode(
                    ".png",
                    image
                )

                if not success:

                    raise RuntimeError("截图编码失败")

                encoded.tofile(
                    str(screenshot_path)
                )

                print(
                    f"截图已保存：{screenshot_path}"
                )

            # 正常连续播放
            elif not paused:

                if frame_index < total_frames - 1:

                    frame_index += 1

                else:

                    paused = True

    finally:

        cap.release()

        cv2.destroyAllWindows()

        print("=" * 70)
        print("视频资源已释放")
        print("可视化测试结束")


if __name__ == "__main__":
    main()