"""
文件名称：main.py
所属项目：PoseBackend

功能：
1. 摄像头实时采集
2. MediaPipe人体姿态识别
3. 提取12个核心关节
4. JSON数据封装
5. UDP实时传输
6. 可选骨骼调试窗口
7. 实时性能统计
8. 程序退出资源释放
"""

import sys
import time
import argparse
import cv2
import numpy as np

from pathlib import Path


# ==========================================
# 1. 导入项目模块
# ==========================================

PROJECT_ROOT = Path(__file__).resolve().parents[2]

sys.path.insert(0, str(PROJECT_ROOT))

from src.live.camera import Camera, CameraConfig

from src.live.pose_detector import PoseDetector

from src.live.keypoints import (
    KeypointExtractor,
    SKELETON_CONNECTIONS
)

from src.live.udp_sender import UdpSender

from src.live.camera_preview import CameraPreviewSender


# ==========================================
# 2. 默认运行参数
# ==========================================

DEFAULT_HOST = "127.0.0.1"

DEFAULT_PORT = 5055

DEFAULT_CAMERA_ID = 0

DEFAULT_WIDTH = 1280

DEFAULT_HEIGHT = 720

DEFAULT_FPS = 30

CONFIDENCE_THRESHOLD = 0.5

WINDOW_NAME = "DanceVision - Live Pose Server"


# ==========================================
# 3. 命令行参数
# ==========================================

def parse_arguments():

    parser = argparse.ArgumentParser(
        description="DanceVision实时人体姿态识别后端"
    )

    # 接收端IP地址
    parser.add_argument(
        "--host",
        type=str,
        default=DEFAULT_HOST
    )

    # UDP端口
    parser.add_argument(
        "--port",
        type=int,
        default=DEFAULT_PORT
    )

    # 摄像头编号
    parser.add_argument(
        "--camera",
        type=int,
        default=DEFAULT_CAMERA_ID
    )

    # 摄像头宽度
    parser.add_argument(
        "--width",
        type=int,
        default=DEFAULT_WIDTH
    )

    # 摄像头高度
    parser.add_argument(
        "--height",
        type=int,
        default=DEFAULT_HEIGHT
    )

    # 目标采集帧率
    parser.add_argument(
        "--fps",
        type=int,
        default=DEFAULT_FPS
    )

    parser.add_argument(
        "--preview-port",
        type=int,
        default=5056
    )

    # 是否关闭调试窗口
    parser.add_argument(
        "--no-preview",
        action="store_true"
    )

    # 运行时间，0表示持续运行
    parser.add_argument(
        "--duration",
        type=float,
        default=0
    )

    args = parser.parse_args()

    if not 1 <= args.port <= 65535:
        parser.error("端口必须在1到65535之间")

    if not 1 <= args.preview_port <= 65535:
        parser.error("预览端口必须在1到65535之间")

    if args.preview_port == args.port:
        parser.error("预览端口不能与姿态端口相同")

    if args.duration < 0:
        parser.error("运行时间不能小于0")

    return args


# ==========================================
# 4. 绘制骨骼调试画面
# ==========================================

def draw_skeleton(
    image,
    keypoint_frame,
    mirror
):

    height, width = image.shape[:2]

    pixel_points = {}

    # 将归一化坐标转换为像素坐标
    for point in keypoint_frame.points:

        # 忽略无效关节
        if not point.valid:
            continue

        x = round(point.x * (width - 1))

        y = round(point.y * (height - 1))

        # 镜像仅用于调试画面
        if mirror:
            x = width - 1 - x

        pixel_points[point.index] = (x, y)

    # 绘制骨骼连线
    for start, end in SKELETON_CONNECTIONS:

        if start in pixel_points and end in pixel_points:

            cv2.line(
                image,
                pixel_points[start],
                pixel_points[end],
                (255, 255, 0),
                5,
                cv2.LINE_AA
            )

    # 绘制关节点
    for point in keypoint_frame.points:

        if point.index not in pixel_points:
            continue

        position = pixel_points[point.index]

        # 根据置信度决定颜色
        if point.confidence >= 0.8:
            color = (0, 255, 0)
        else:
            color = (0, 255, 255)

        cv2.circle(
            image,
            position,
            7,
            color,
            -1,
            cv2.LINE_AA
        )


# ==========================================
# 5. 绘制运行信息
# ==========================================

def draw_information(
    image,
    fps,
    inference_ms,
    keypoint_frame,
    packet_count,
    packet_size
):

    # 判断当前人体状态
    if not keypoint_frame.detected:

        status = "NO PLAYER"

        status_color = (0, 0, 255)

    elif keypoint_frame.full_body:

        status = "FULL BODY"

        status_color = (0, 255, 0)

    else:

        status = "PARTIAL BODY"

        status_color = (0, 255, 255)

    # 需要显示的信息
    information = [

        f"FPS: {fps:.1f}",

        f"Inference: {inference_ms:.2f} ms",

        f"Points: {keypoint_frame.valid_count}/12",

        f"Player: {status}",

        f"UDP Sent: {packet_count}",

        f"Packet Size: {packet_size} B"

    ]

    # 逐行绘制
    for index, text in enumerate(information):

        color = (
            status_color
            if index == 3
            else (0, 255, 0)
        )

        cv2.putText(
            image,
            text,
            (20, 35 + index * 35),
            cv2.FONT_HERSHEY_SIMPLEX,
            0.7,
            color,
            2,
            cv2.LINE_AA
        )

    # 绘制操作提示
    cv2.putText(
        image,
        "M: Mirror   B: Background   Q: Quit",
        (20, image.shape[0] - 20),
        cv2.FONT_HERSHEY_SIMPLEX,
        0.6,
        (0, 255, 255),
        2,
        cv2.LINE_AA
    )


# ==========================================
# 6. 正式主程序
# ==========================================

def main():

    # 获取运行参数
    args = parse_arguments()

    print("=" * 60)

    print("DanceVision 实时人体姿态识别后端")

    print("=" * 60)

    print(f"目标IP：{args.host}")

    print(f"目标端口：{args.port}")

    print(f"预览端口：{args.preview_port}")

    print(f"摄像头编号：{args.camera}")

    print(f"目标分辨率：{args.width} x {args.height}")

    print(f"目标采集帧率：{args.fps}")

    print(f"调试窗口：{not args.no_preview}")

    print("-" * 60)

    # 创建摄像头配置
    camera_config = CameraConfig(

        device=args.camera,

        width=args.width,

        height=args.height,

        fps=args.fps
    )

    # 创建核心关节提取器
    extractor = KeypointExtractor(
        confidence_threshold=CONFIDENCE_THRESHOLD
    )

    # 调试画面设置
    mirror = True

    show_background = True

    # 初始化性能统计
    total_frames = 0

    detected_frames = 0

    full_body_frames = 0

    total_inference_ms = 0.0

    interval_frames = 0

    fps = 0.0

    send_errors = 0

    try:

        # 同时管理模型、摄像头和UDP发送端
        with (
            PoseDetector() as detector,
            Camera(camera_config) as camera,
            UdpSender(args.host, args.port) as sender,
            CameraPreviewSender(args.host, args.preview_port) as preview_sender
        ):

            print("人体识别模型加载成功")

            print("摄像头打开成功")

            print(f"摄像头后端：{camera.backend_name}")

            print("UDP发送端初始化成功")

            print("开始实时人体识别及数据传输")

            print("-" * 60)

            start_time = time.perf_counter()

            report_time = start_time

            try:

                while True:

                    # ==========================
                    # 7. 检查运行时间
                    # ==========================

                    if args.duration > 0:

                        if (
                            time.perf_counter() - start_time
                            >= args.duration
                        ):
                            break

                    # ==========================
                    # 8. 摄像头采集
                    # ==========================

                    frame_data = camera.read()

                    frame = frame_data.image

                    # 采集时间戳，单位毫秒
                    timestamp_ms = int(
                        (
                            frame_data.received_s
                            - start_time
                        ) * 1000
                    )

                    # ==========================
                    # 9. 人体姿态识别
                    # ==========================

                    pose_result = detector.detect(
                        frame,
                        timestamp_ms
                    )

                    # ==========================
                    # 10. 提取12个核心关节
                    # ==========================

                    keypoint_frame = extractor.extract(
                        pose_result
                    )

                    # ==========================
                    # 11. UDP发送数据
                    # ==========================

                    packet_size = 0

                    try:

                        packet_size = sender.send(
                            keypoint_frame
                        )

                    except OSError as error:

                        send_errors += 1

                        # 避免连续报错刷屏
                        if (
                            send_errors <= 3
                            or send_errors % 100 == 0
                        ):

                            print(
                                f"UDP发送异常：{error}"
                            )

                    if total_frames % 3 == 0:

                        try:

                            preview_sender.send(frame)

                        except (OSError, ValueError):

                            pass

                    # ==========================
                    # 12. 更新统计数据
                    # ==========================

                    total_frames += 1

                    interval_frames += 1

                    total_inference_ms += (
                        pose_result.inference_ms
                    )

                    if keypoint_frame.detected:

                        detected_frames += 1

                    if keypoint_frame.full_body:

                        full_body_frames += 1

                    # ==========================
                    # 13. 每秒输出一次统计
                    # ==========================

                    now = time.perf_counter()

                    elapsed = now - report_time

                    if elapsed >= 1.0:

                        fps = interval_frames / elapsed

                        print(

                            f"FPS: {fps:.2f} | "

                            f"推理: "
                            f"{pose_result.inference_ms:.2f} ms | "

                            f"关节: "
                            f"{keypoint_frame.valid_count}/12 | "

                            f"累计发送: "
                            f"{sender.packet_count} | "

                            f"包大小: "
                            f"{packet_size} B"
                        )

                        interval_frames = 0

                        report_time = now

                    # ==========================
                    # 14. 调试画面显示
                    # ==========================

                    if not args.no_preview:

                        # 控制是否显示真人背景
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

                        # 绘制骨骼
                        draw_skeleton(

                            display_frame,

                            keypoint_frame,

                            mirror
                        )

                        # 绘制运行信息
                        draw_information(

                            display_frame,

                            fps,

                            pose_result.inference_ms,

                            keypoint_frame,

                            sender.packet_count,

                            packet_size
                        )

                        # 显示摄像头窗口
                        cv2.imshow(
                            WINDOW_NAME,
                            display_frame
                        )

                        # ======================
                        # 15. 键盘事件
                        # ======================

                        key = cv2.waitKey(1) & 0xFF

                        # 退出程序
                        if key in (
                            ord("q"),
                            ord("Q"),
                            27
                        ):

                            break

                        # 切换镜像
                        elif key in (
                            ord("m"),
                            ord("M")
                        ):

                            mirror = not mirror

                        # 切换背景
                        elif key in (
                            ord("b"),
                            ord("B")
                        ):

                            show_background = (
                                not show_background
                            )

                        # 点击窗口关闭按钮
                        if cv2.getWindowProperty(
                            WINDOW_NAME,
                            cv2.WND_PROP_VISIBLE
                        ) < 1:

                            break

            except KeyboardInterrupt:

                print("收到手动停止指令")

            # ==============================
            # 16. 输出最终统计结果
            # ==============================

            finally:

                duration = (
                    time.perf_counter() - start_time
                )

                print("=" * 60)

                print("实时人体识别及UDP传输测试结果")

                print("=" * 60)

                print(f"运行时间：{duration:.2f} 秒")

                print(f"总处理帧数：{total_frames}")

                print(f"人体检出帧数：{detected_frames}")

                print(f"发送数据包：{sender.packet_count}")

                print(f"发送错误次数：{send_errors}")

                if duration > 0:

                    print(
                        f"平均处理FPS："
                        f"{total_frames / duration:.2f}"
                    )

                    print(
                        f"平均发送频率："
                        f"{sender.packet_count / duration:.2f} Hz"
                    )

                    print(
                        f"平均有效载荷带宽："
                        f"{sender.total_bytes / duration / 1024:.2f}"
                        f" KiB/s"
                    )

                if total_frames > 0:

                    print(
                        f"平均推理耗时："
                        f"{total_inference_ms / total_frames:.2f}"
                        f" ms"
                    )

                    print(
                        f"人体检出帧占比："
                        f"{detected_frames / total_frames * 100:.2f}%"
                    )

                    print(
                        f"全身有效帧占比："
                        f"{full_body_frames / total_frames * 100:.2f}%"
                    )

                if sender.packet_count > 0:

                    print(
                        f"平均数据包大小："
                        f"{sender.total_bytes / sender.packet_count:.2f}"
                        f" B"
                    )

    finally:

        if not args.no_preview:

            cv2.destroyAllWindows()

        print("资源清理完成")

        print("视觉后端已停止")

        print("=" * 60)


# ==========================================
# 17. 程序入口
# ==========================================

if __name__ == "__main__":

    main()