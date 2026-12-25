"""
文件名称：check_pose.py

功能：
1. 调用摄像头
2. 实时识别人体姿态
3. 绘制人体骨骼
4. 显示关键点编号
5. 显示识别帧率
6. 显示模型推理耗时

操作说明：
Q：退出
Esc：退出
M：切换镜像
N：显示或隐藏关键点编号
B：显示或隐藏摄像头背景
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


# ==========================================
# 2. 基础配置
# ==========================================

WINDOW_NAME = "DanceVision - Pose Detection"

# 摄像头参数
CAMERA_ID = 0

WIDTH = 1280
HEIGHT = 720

TARGET_FPS = 30

# 关键点最低可见性
VISIBILITY_THRESHOLD = 0.5

# 骨骼颜色（BGR）
BONE_COLOR = (255, 255, 0)

# 关节颜色
POINT_COLOR = (0, 255, 255)

# 关键点编号颜色
TEXT_COLOR = (255, 255, 255)


# ==========================================
# 3. 人体骨骼连接关系
# ==========================================

POSE_CONNECTIONS = [

    # 面部
    (0, 1),
    (1, 2),
    (2, 3),
    (3, 7),

    (0, 4),
    (4, 5),
    (5, 6),
    (6, 8),

    (9, 10),

    # 肩膀
    (11, 12),

    # 左臂
    (11, 13),
    (13, 15),

    # 右臂
    (12, 14),
    (14, 16),

    # 左手
    (15, 17),
    (15, 19),
    (15, 21),
    (17, 19),

    # 右手
    (16, 18),
    (16, 20),
    (16, 22),
    (18, 20),

    # 躯干
    (11, 23),
    (12, 24),
    (23, 24),

    # 左腿
    (23, 25),
    (25, 27),

    # 右腿
    (24, 26),
    (26, 28),

    # 左脚
    (27, 29),
    (29, 31),
    (27, 31),

    # 右脚
    (28, 30),
    (30, 32),
    (28, 32)
]


# ==========================================
# 4. 绘制人体骨骼
# ==========================================

def draw_pose(
    image,
    landmarks,
    mirror=True,
    show_numbers=False
):

    # 获取图像尺寸
    height, width = image.shape[:2]

    # 保存有效关节的像素坐标
    pixel_points = {}

    # 遍历所有人体关节
    for point in landmarks:

        # 跳过低置信度关节
        if point.visibility < VISIBILITY_THRESHOLD:
            continue

        # 将归一化坐标转换为像素坐标
        x = round(point.x * (width - 1))
        y = round(point.y * (height - 1))

        # 镜像时同步翻转骨骼坐标
        if mirror:
            x = width - 1 - x

        # 跳过画面外的关节
        if not (0 <= x < width and 0 <= y < height):
            continue

        # 保存像素坐标
        pixel_points[point.index] = (x, y)

    # ==================================
    # 5. 绘制骨骼连线
    # ==================================

    for start, end in POSE_CONNECTIONS:

        if start in pixel_points and end in pixel_points:

            cv2.line(

                image,

                pixel_points[start],

                pixel_points[end],

                BONE_COLOR,

                3,

                cv2.LINE_AA
            )

    # ==================================
    # 6. 绘制关节点
    # ==================================

    for index, position in pixel_points.items():

        # 绘制关节圆点
        cv2.circle(

            image,

            position,

            5,

            POINT_COLOR,

            -1,

            cv2.LINE_AA
        )

        # 判断是否显示编号
        if show_numbers:

            x, y = position

            cv2.putText(

                image,

                str(index),

                (x + 6, y - 6),

                cv2.FONT_HERSHEY_SIMPLEX,

                0.45,

                TEXT_COLOR,

                1,

                cv2.LINE_AA
            )

    # 返回实际绘制的关节数量
    return len(pixel_points)


# ==========================================
# 7. 显示调试信息
# ==========================================

def draw_information(
    image,
    fps,
    inference_ms,
    detected,
    visible_count,
    mirror
):

    # 根据人体检测状态设置颜色
    if detected:

        status = "Detected"

        status_color = (0, 255, 0)

    else:

        status = "Not Detected"

        status_color = (0, 0, 255)

    # 需要显示的信息
    information = [

        f"FPS: {fps:.1f}",

        f"Inference: {inference_ms:.1f} ms",

        f"Player: {status}",

        f"Visible Points: {visible_count}/33",

        f"Mirror: {'ON' if mirror else 'OFF'}"

    ]

    # 逐行绘制信息
    for index, text in enumerate(information):

        color = (
            status_color
            if index == 2
            else (0, 255, 0)
        )

        cv2.putText(

            image,

            text,

            (20, 35 + index * 35),

            cv2.FONT_HERSHEY_SIMPLEX,

            0.75,

            color,

            2,

            cv2.LINE_AA
        )

    # 绘制底部按键提示
    height = image.shape[0]

    cv2.putText(

        image,

        "M: Mirror   N: Numbers   B: Background   Q: Quit",

        (20, height - 20),

        cv2.FONT_HERSHEY_SIMPLEX,

        0.6,

        (0, 255, 255),

        2,

        cv2.LINE_AA
    )


# ==========================================
# 8. 主程序
# ==========================================

def main():

    print("=" * 50)

    print("DanceVision 人体姿态识别测试")

    print("=" * 50)

    # 创建摄像头配置
    camera_config = CameraConfig(

        device=CAMERA_ID,

        width=WIDTH,

        height=HEIGHT,

        fps=TARGET_FPS
    )

    # 初始化显示状态
    mirror = True

    show_numbers = False

    show_background = True

    # FPS统计
    fps = 0.0

    frame_count = 0

    # 总帧数
    total_frames = 0

    # 成功检测人体的帧数
    detected_frames = 0

    # 累计模型推理耗时
    total_inference_ms = 0.0

    try:

        # 加载人体识别模型
        with PoseDetector() as detector:

            print("人体姿态识别模型加载成功")

            # 打开摄像头
            with Camera(camera_config) as camera:

                print("摄像头打开成功")

                print("开始人体姿态识别")

                print("-" * 50)

                print("M：切换镜像")

                print("N：显示关键点编号")

                print("B：切换摄像头背景")

                print("Q：退出程序")

                print("-" * 50)

                # 记录开始时间
                start_time = time.perf_counter()

                fps_start_time = start_time

                while True:

                    # ==========================
                    # 9. 读取摄像头画面
                    # ==========================

                    frame_data = camera.read()

                    frame = frame_data.image

                    # 将秒转换为毫秒
                    timestamp_ms = int(
                        (frame_data.received_s - start_time)
                        * 1000
                    )

                    # ==========================
                    # 10. 执行人体识别
                    # ==========================

                    result = detector.detect(

                        frame,

                        timestamp_ms
                    )

                    # 更新统计数据
                    total_frames += 1

                    frame_count += 1

                    total_inference_ms += (
                        result.inference_ms
                    )

                    if result.detected:

                        detected_frames += 1

                    # ==========================
                    # 11. 准备显示画面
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

                        # 创建纯黑色背景
                        display_frame = np.zeros_like(
                            frame
                        )

                    # 初始化可见关节数量
                    visible_count = 0

                    # ==========================
                    # 12. 绘制人体骨骼
                    # ==========================

                    if result.detected:

                        visible_count = draw_pose(

                            display_frame,

                            result.landmarks,

                            mirror,

                            show_numbers
                        )

                    # ==========================
                    # 13. 计算实际FPS
                    # ==========================

                    current_time = time.perf_counter()

                    elapsed_time = (
                        current_time - fps_start_time
                    )

                    if elapsed_time >= 1.0:

                        fps = (
                            frame_count / elapsed_time
                        )

                        print(
                            f"FPS: {fps:.2f} | "
                            f"推理耗时: "
                            f"{result.inference_ms:.2f} ms | "
                            f"人体检测: {result.detected} | "
                            f"可见关节: {visible_count}/33"
                        )

                        # 重置统计
                        frame_count = 0

                        fps_start_time = current_time

                    # ==========================
                    # 14. 绘制调试信息
                    # ==========================

                    draw_information(

                        display_frame,

                        fps,

                        result.inference_ms,

                        result.detected,

                        visible_count,

                        mirror
                    )

                    # 显示窗口
                    cv2.imshow(
                        WINDOW_NAME,
                        display_frame
                    )

                    # ==========================
                    # 15. 处理键盘事件
                    # ==========================

                    key = cv2.waitKey(1) & 0xFF

                    # 退出程序
                    if key in (ord("q"), ord("Q"), 27):

                        break

                    # 切换镜像
                    if key in (ord("m"), ord("M")):

                        mirror = not mirror

                    # 显示或隐藏编号
                    if key in (ord("n"), ord("N")):

                        show_numbers = not show_numbers

                    # 显示或隐藏背景
                    if key in (ord("b"), ord("B")):

                        show_background = not show_background

                    # 点击窗口关闭按钮
                    if cv2.getWindowProperty(
                        WINDOW_NAME,
                        cv2.WND_PROP_VISIBLE
                    ) < 1:

                        break

                # ==========================
                # 16. 最终性能统计
                # ==========================

                total_time = (
                    time.perf_counter() - start_time
                )

                print("=" * 50)

                print("人体姿态识别测试结果")

                print("=" * 50)

                print(f"总运行时间：{total_time:.2f} 秒")

                print(f"总处理帧数：{total_frames}")

                print(f"人体检出帧数：{detected_frames}")

                if total_frames > 0 and total_time > 0:

                    average_fps = (
                        total_frames / total_time
                    )

                    average_inference_ms = (
                        total_inference_ms / total_frames
                    )

                    detection_rate = (
                        detected_frames
                        / total_frames
                        * 100
                    )

                    print(
                        f"平均处理FPS："
                        f"{average_fps:.2f}"
                    )

                    print(
                        f"平均模型推理耗时："
                        f"{average_inference_ms:.2f} ms"
                    )

                    print(
                        f"人体检出帧占比："
                        f"{detection_rate:.2f}%"
                    )

    finally:

        # 关闭OpenCV显示窗口
        cv2.destroyAllWindows()

        print("资源清理完成")

        print("程序运行结束")


# ==========================================
# 17. 程序入口
# ==========================================

if __name__ == "__main__":

    main()