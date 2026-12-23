"""
文件名称：check_keypoints.py

功能：
1. 实时提取12个核心关节
2. 显示简化版游戏骨骼
3. 显示关节编号和置信度
4. 输出关键点数据
5. 统计运行性能

操作：
M：切换镜像
B：切换背景
N：显示关键点编号
C：显示关节置信度
P：打印当前关节数据
Q：退出
"""

import cv2
import sys
import time
import numpy as np

from pathlib import Path


# ==========================================
# 1. 导入项目模块
# ==========================================

PROJECT_ROOT = Path(__file__).resolve().parents[1]

sys.path.insert(0, str(PROJECT_ROOT))

from src.live.camera import Camera, CameraConfig

from src.live.pose_detector import PoseDetector

from src.live.keypoints import (
    KeypointExtractor,
    SKELETON_CONNECTIONS
)


# ==========================================
# 2. 基础参数
# ==========================================

WINDOW_NAME = "DanceVision - 12 Keypoints"

CAMERA_ID = 0

WIDTH = 1280
HEIGHT = 720

TARGET_FPS = 30

CONFIDENCE_THRESHOLD = 0.5


# ==========================================
# 3. 绘制12个核心关节
# ==========================================

def draw_skeleton(
    image,
    keypoint_frame,
    mirror,
    show_numbers,
    show_confidence
):

    height, width = image.shape[:2]

    # 存储有效关节点
    pixel_points = {}

    # 遍历12个关节
    for point in keypoint_frame.points:

        # 无效关节不绘制
        if not point.valid:
            continue

        # 归一化坐标转换为像素坐标
        x = round(point.x * (width - 1))
        y = round(point.y * (height - 1))

        # 镜像坐标转换
        if mirror:

            x = width - 1 - x

        # 保存关节坐标
        pixel_points[point.index] = (x, y)

    # ==================================
    # 4. 绘制骨骼连接线
    # ==================================

    for start, end in SKELETON_CONNECTIONS:

        # 两个端点都有效时才绘制
        if start in pixel_points and end in pixel_points:

            cv2.line(

                image,

                pixel_points[start],

                pixel_points[end],

                (255, 255, 0),

                5,

                cv2.LINE_AA
            )

    # ==================================
    # 5. 绘制关节点
    # ==================================

    for point in keypoint_frame.points:

        if point.index not in pixel_points:
            continue

        x, y = pixel_points[point.index]

        # 根据关节置信度设置颜色
        if point.confidence >= 0.8:

            # 高置信度：绿色
            color = (0, 255, 0)

        else:

            # 中等置信度：黄色
            color = (0, 255, 255)

        # 绘制关节
        cv2.circle(

            image,

            (x, y),

            8,

            color,

            -1,

            cv2.LINE_AA
        )

        # 显示关节编号
        if show_numbers:

            cv2.putText(

                image,

                str(point.index),

                (x + 10, y - 8),

                cv2.FONT_HERSHEY_SIMPLEX,

                0.6,

                (255, 255, 255),

                2,

                cv2.LINE_AA
            )

        # 显示关节置信度
        if show_confidence:

            cv2.putText(

                image,

                f"{point.confidence:.2f}",

                (x + 10, y + 18),

                cv2.FONT_HERSHEY_SIMPLEX,

                0.5,

                (0, 200, 255),

                1,

                cv2.LINE_AA
            )


# ==========================================
# 6. 打印当前关键点数据
# ==========================================

def print_keypoints(keypoint_frame):

    print("=" * 75)

    print("当前核心关节数据")

    print("=" * 75)

    print(
        f"{'ID':<5}"
        f"{'Name':<20}"
        f"{'X':<10}"
        f"{'Y':<10}"
        f"{'Conf':<10}"
        f"{'Valid':<10}"
    )

    for point in keypoint_frame.points:

        print(
            f"{point.index:<5}"
            f"{point.name:<20}"
            f"{point.x:<10.3f}"
            f"{point.y:<10.3f}"
            f"{point.confidence:<10.3f}"
            f"{str(point.valid):<10}"
        )

    print("-" * 75)

    print(
        f"有效关节数量："
        f"{keypoint_frame.valid_count}/12"
    )

    print(
        f"全身关节有效："
        f"{keypoint_frame.full_body}"
    )

    print("预备通信数据：")

    print(keypoint_frame.to_list())

    print("=" * 75)


# ==========================================
# 7. 主程序
# ==========================================

def main():

    print("=" * 50)

    print("DanceVision 核心关节提取测试")

    print("=" * 50)

    # 摄像头配置
    camera_config = CameraConfig(

        device=CAMERA_ID,

        width=WIDTH,

        height=HEIGHT,

        fps=TARGET_FPS
    )

    # 创建关键点提取器
    extractor = KeypointExtractor(
        confidence_threshold=CONFIDENCE_THRESHOLD
    )

    # 初始化显示参数
    mirror = True

    show_background = True

    show_numbers = True

    show_confidence = False

    # 初始化统计参数
    frame_count = 0

    total_frames = 0

    detected_frames = 0

    full_body_frames = 0

    total_inference_ms = 0.0

    fps = 0.0

    try:

        # 打开人体识别模型
        with PoseDetector() as detector:

            print("人体识别模型加载成功")

            # 打开摄像头
            with Camera(camera_config) as camera:

                print("摄像头打开成功")

                print("M：切换镜像")
                print("B：切换背景")
                print("N：显示关节编号")
                print("C：显示置信度")
                print("P：输出关节数据")
                print("Q：退出测试")

                start_time = time.perf_counter()

                fps_start_time = start_time

                while True:

                    # ==========================
                    # 8. 摄像头采集
                    # ==========================

                    frame_data = camera.read()

                    frame = frame_data.image

                    timestamp_ms = int(
                        (frame_data.received_s - start_time)
                        * 1000
                    )

                    # ==========================
                    # 9. 人体识别
                    # ==========================

                    pose_result = detector.detect(

                        frame,

                        timestamp_ms
                    )

                    # ==========================
                    # 10. 提取核心关节
                    # ==========================

                    keypoint_frame = extractor.extract(
                        pose_result
                    )

                    # 更新统计数据
                    frame_count += 1

                    total_frames += 1

                    total_inference_ms += (
                        pose_result.inference_ms
                    )

                    if keypoint_frame.detected:

                        detected_frames += 1

                    if keypoint_frame.full_body:

                        full_body_frames += 1

                    # ==========================
                    # 11. 准备显示图像
                    # ==========================

                    if show_background:

                        if mirror:

                            display_frame = cv2.flip(
                                frame,
                                1
                            )

                        else:

                            display_frame = frame.copy()

                    else:

                        display_frame = np.zeros_like(
                            frame
                        )

                    # ==========================
                    # 12. 绘制骨骼
                    # ==========================

                    draw_skeleton(

                        display_frame,

                        keypoint_frame,

                        mirror,

                        show_numbers,

                        show_confidence
                    )

                    # ==========================
                    # 13. 计算FPS
                    # ==========================

                    current_time = time.perf_counter()

                    elapsed = (
                        current_time - fps_start_time
                    )

                    if elapsed >= 1.0:

                        fps = frame_count / elapsed

                        print(
                            f"FPS: {fps:.2f} | "
                            f"有效关节: "
                            f"{keypoint_frame.valid_count}/12 | "
                            f"推理耗时: "
                            f"{pose_result.inference_ms:.2f} ms"
                        )

                        frame_count = 0

                        fps_start_time = current_time

                    # ==========================
                    # 14. 判断人体状态
                    # ==========================

                    if not keypoint_frame.detected:

                        status = "NO PLAYER"

                        status_color = (0, 0, 255)

                    elif keypoint_frame.full_body:

                        status = "FULL BODY"

                        status_color = (0, 255, 0)

                    else:

                        status = "PARTIAL BODY"

                        status_color = (0, 255, 255)

                    # ==========================
                    # 15. 显示状态信息
                    # ==========================

                    information = [

                        f"FPS: {fps:.1f}",

                        f"Points: "
                        f"{keypoint_frame.valid_count}/12",

                        f"Status: {status}",

                        f"Inference: "
                        f"{pose_result.inference_ms:.1f} ms",

                        f"Mirror: "
                        f"{'ON' if mirror else 'OFF'}"
                    ]

                    for index, text in enumerate(
                        information
                    ):

                        color = (
                            status_color
                            if index == 2
                            else (0, 255, 0)
                        )

                        cv2.putText(

                            display_frame,

                            text,

                            (20, 35 + index * 35),

                            cv2.FONT_HERSHEY_SIMPLEX,

                            0.75,

                            color,

                            2,

                            cv2.LINE_AA
                        )

                    # 显示操作提示
                    cv2.putText(

                        display_frame,

                        "M: Mirror  B: Background  "
                        "N: ID  C: Conf  P: Print  Q: Quit",

                        (20, display_frame.shape[0] - 20),

                        cv2.FONT_HERSHEY_SIMPLEX,

                        0.55,

                        (0, 255, 255),

                        2,

                        cv2.LINE_AA
                    )

                    # 显示图像窗口
                    cv2.imshow(

                        WINDOW_NAME,

                        display_frame
                    )

                    # ==========================
                    # 16. 按键处理
                    # ==========================

                    key = cv2.waitKey(1) & 0xFF

                    if key in (ord("q"), ord("Q"), 27):

                        break

                    elif key in (ord("m"), ord("M")):

                        mirror = not mirror

                    elif key in (ord("b"), ord("B")):

                        show_background = not show_background

                    elif key in (ord("n"), ord("N")):

                        show_numbers = not show_numbers

                    elif key in (ord("c"), ord("C")):

                        show_confidence = not show_confidence

                    elif key in (ord("p"), ord("P")):

                        print_keypoints(keypoint_frame)

                    # 点击窗口关闭按钮退出
                    if cv2.getWindowProperty(
                        WINDOW_NAME,
                        cv2.WND_PROP_VISIBLE
                    ) < 1:

                        break

                # ==========================
                # 17. 输出最终统计结果
                # ==========================

                total_time = (
                    time.perf_counter() - start_time
                )

                print("=" * 50)

                print("核心关节提取测试结果")

                print("=" * 50)

                if total_frames > 0 and total_time > 0:

                    print(
                        f"总运行时间："
                        f"{total_time:.2f} 秒"
                    )

                    print(
                        f"总处理帧数："
                        f"{total_frames}"
                    )

                    print(
                        f"平均处理FPS："
                        f"{total_frames / total_time:.2f}"
                    )

                    print(
                        f"平均推理耗时："
                        f"{total_inference_ms / total_frames:.2f} ms"
                    )

                    print(
                        f"人体检出帧占比："
                        f"{detected_frames / total_frames * 100:.2f}%"
                    )

                    print(
                        f"全身有效帧占比："
                        f"{full_body_frames / total_frames * 100:.2f}%"
                    )

    finally:

        cv2.destroyAllWindows()

        print("资源已释放")

        print("测试结束")


# ==========================================
# 18. 程序入口
# ==========================================

if __name__ == "__main__":

    main()