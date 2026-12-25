"""
文件名称：check_video.py

主要功能：
1. 测试离线视频读取模块
2. 输出视频基本信息
3. 检查视频分辨率及方向
4. 检查时间戳连续性
5. 统计实际读取帧数
6. 检查视频读取完整性
7. 显示缩放后的视频预览

按键：
Q：提前退出
Esc：提前退出
空格：暂停或继续
"""

import cv2
import sys
import time

from pathlib import Path


# ==========================================
# 1. 导入项目模块
# ==========================================

PROJECT_ROOT = Path(__file__).resolve().parents[1]

sys.path.insert(0, str(PROJECT_ROOT))

from src.offline.video_reader import VideoReader


# ==========================================
# 2. 视频文件路径
# ==========================================

VIDEO_PATH = (

    PROJECT_ROOT

    / "data"

    / "videos"

    / "dance_01.mp4"
)


# ==========================================
# 3. 测试参数
# ==========================================

WINDOW_NAME = "DanceVision - Video Test"

# 是否显示视频预览
SHOW_PREVIEW = True

# 预览画面最大高度
MAX_PREVIEW_HEIGHT = 800

# 预览画面最大宽度
MAX_PREVIEW_WIDTH = 900

# 是否按照原视频速度预览
REALTIME_PREVIEW = False


# ==========================================
# 4. 缩放预览画面
# ==========================================

def resize_preview(image):

    height, width = image.shape[:2]

    # 计算缩放比例
    scale = min(

        MAX_PREVIEW_HEIGHT / height,

        MAX_PREVIEW_WIDTH / width,

        1.0
    )

    # 根据比例获取显示尺寸
    new_width = max(1, int(width * scale))

    new_height = max(1, int(height * scale))

    # 缩放图像
    preview = cv2.resize(

        image,

        (new_width, new_height),

        interpolation=cv2.INTER_AREA
    )

    return preview


# ==========================================
# 5. 主程序
# ==========================================

def main():

    print("=" * 60)

    print("DanceVision 离线舞蹈视频读取测试")

    print("=" * 60)

    print(f"视频路径：{VIDEO_PATH}")

    print("-" * 60)

    # 初始化统计参数
    actual_frame_count = 0

    last_timestamp = None

    abnormal_intervals = 0

    first_timestamp = None

    total_interval_ms = 0

    min_interval_ms = float("inf")

    max_interval_ms = 0

    finished = True

    try:

        # 打开舞蹈视频
        with VideoReader(VIDEO_PATH) as reader:

            info = reader.info

            # ==========================
            # 6. 输出视频元数据
            # ==========================

            print("视频打开成功")

            print("-" * 60)

            print(f"视频名称：{info.path.name}")

            print(
                f"视频分辨率："
                f"{info.width} x {info.height}"
            )

            print(f"视频帧率：{info.fps:.3f} FPS")

            print(f"元数据总帧数：{info.frame_count}")

            print(
                f"估算视频时长："
                f"{info.duration_seconds:.3f} 秒"
            )

            print(
                f"平均帧间隔："
                f"{info.frame_interval_ms:.3f} ms"
            )

            print(
                f"视频宽高比："
                f"{info.aspect_ratio:.4f}"
            )

            if info.is_vertical:

                print("视频方向：竖屏")

            else:

                print("视频方向：横屏或方形")

            # 判断是否接近9:16
            target_ratio = 9 / 16

            if abs(
                info.aspect_ratio - target_ratio
            ) < 0.01:

                print("画面比例：符合9:16")

            else:

                print("画面比例：非标准9:16")

            print("-" * 60)

            print("开始逐帧读取视频")

            print("-" * 60)

            # 记录处理开始时间
            start_time = time.perf_counter()

            # ==========================
            # 7. 逐帧处理
            # ==========================

            for video_frame in reader:

                image = video_frame.image

                index = video_frame.index

                timestamp = video_frame.timestamp_ms

                actual_frame_count += 1

                # 第一帧实际尺寸
                if index == 0:

                    height, width = image.shape[:2]

                    print(
                        f"实际解码分辨率："
                        f"{width} x {height}"
                    )

                    first_timestamp = timestamp

                # ======================
                # 8. 检查时间戳
                # ======================

                if last_timestamp is not None:

                    interval = (
                        timestamp - last_timestamp
                    )

                    total_interval_ms += interval

                    min_interval_ms = min(
                        min_interval_ms,
                        interval
                    )

                    max_interval_ms = max(
                        max_interval_ms,
                        interval
                    )

                    # 间隔偏离平均帧间隔过大时记录
                    if (

                        interval
                        > info.frame_interval_ms * 1.5

                        or interval
                        < info.frame_interval_ms * 0.5

                    ):

                        abnormal_intervals += 1

                last_timestamp = timestamp

                # ======================
                # 9. 输出读取进度
                # ======================

                if index % 100 == 0:

                    if info.frame_count > 0:

                        progress = (
                            actual_frame_count
                            / info.frame_count
                            * 100
                        )

                        print(

                            f"进度：{progress:.1f}% | "

                            f"当前帧："
                            f"{actual_frame_count}/"
                            f"{info.frame_count} | "

                            f"时间戳："
                            f"{timestamp} ms"
                        )

                    else:

                        print(
                            f"当前帧："
                            f"{actual_frame_count}"
                        )

                # ======================
                # 10. 视频预览
                # ======================

                if SHOW_PREVIEW:

                    display = resize_preview(image)

                    # 显示帧编号
                    cv2.putText(

                        display,

                        f"Frame: {index}",

                        (15, 30),

                        cv2.FONT_HERSHEY_SIMPLEX,

                        0.6,

                        (0, 255, 0),

                        2,

                        cv2.LINE_AA
                    )

                    # 显示视频时间
                    cv2.putText(

                        display,

                        f"Time: {timestamp / 1000:.3f}s",

                        (15, 60),

                        cv2.FONT_HERSHEY_SIMPLEX,

                        0.6,

                        (0, 255, 0),

                        2,

                        cv2.LINE_AA
                    )

                    # 显示窗口
                    cv2.imshow(
                        WINDOW_NAME,
                        display
                    )

                    # 设置预览等待时间
                    if REALTIME_PREVIEW:

                        delay = max(
                            1,
                            round(info.frame_interval_ms)
                        )

                    else:

                        delay = 1

                    key = cv2.waitKey(delay) & 0xFF

                    # 按空格暂停
                    if key == 32:

                        key = cv2.waitKey(0) & 0xFF

                    # 按Q或Esc退出
                    if key in (
                        ord("q"),
                        ord("Q"),
                        27
                    ):

                        finished = False

                        break

                    # 点击关闭窗口
                    if cv2.getWindowProperty(
                        WINDOW_NAME,
                        cv2.WND_PROP_VISIBLE
                    ) < 1:

                        finished = False

                        break

            # ==========================
            # 11. 输出测试结果
            # ==========================

            elapsed_time = (
                time.perf_counter() - start_time
            )

            print("=" * 60)

            print("舞蹈视频读取测试结果")

            print("=" * 60)

            print(
                f"视频分辨率："
                f"{info.width} x {info.height}"
            )

            print(
                f"原始视频帧率："
                f"{info.fps:.3f} FPS"
            )

            print(
                f"元数据总帧数："
                f"{info.frame_count}"
            )

            print(
                f"实际读取帧数："
                f"{actual_frame_count}"
            )

            if info.frame_count > 0:

                difference = (

                    info.frame_count

                    - actual_frame_count
                )

                print(f"帧数差值：{difference}")

            print(
                f"首帧时间戳："
                f"{first_timestamp} ms"
            )

            print(
                f"末帧时间戳："
                f"{last_timestamp} ms"
            )

            if actual_frame_count > 1:

                average_interval = (

                    total_interval_ms

                    / (actual_frame_count - 1)
                )

                print(
                    f"实际平均帧间隔："
                    f"{average_interval:.3f} ms"
                )

                print(
                    f"最小帧间隔："
                    f"{min_interval_ms} ms"
                )

                print(
                    f"最大帧间隔："
                    f"{max_interval_ms} ms"
                )

            print(
                f"异常帧间隔数量："
                f"{abnormal_intervals}"
            )

            print(
                f"估算时间戳帧数："
                f"{reader.estimated_count}"
            )

            print(
                f"程序处理耗时："
                f"{elapsed_time:.2f} 秒"
            )

            if elapsed_time > 0:

                print(
                    f"平均读取速度："
                    f"{actual_frame_count / elapsed_time:.2f}"
                    f" FPS"
                )

            # 检查读取结果
            if not finished:

                print("测试状态：用户提前停止")

            elif actual_frame_count == 0:

                print("测试状态：未能读取有效视频帧")

            elif (
                info.frame_count > 0
                and actual_frame_count == info.frame_count
            ):

                print("测试状态：实际帧数与元数据一致")

            else:

                print("测试状态：需要进一步检查帧数")

            print("=" * 60)

    finally:

        if SHOW_PREVIEW:

            cv2.destroyAllWindows()

        print("视频资源已释放")

        print("程序运行结束")


# ==========================================
# 12. 程序入口
# ==========================================

if __name__ == "__main__":

    main()