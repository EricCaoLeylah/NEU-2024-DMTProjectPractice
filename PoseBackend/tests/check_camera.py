"""
文件名称：check_camera.py
模块功能：测试摄像头采集模块

操作说明：
M键：切换水平镜像
Q键：退出程序
Esc键：退出程序
"""

import sys
from pathlib import Path

import cv2


# ==========================================
# 1. 导入项目中的摄像头模块
# ==========================================

# 获取PoseBackend项目根目录
PROJECT_ROOT = Path(__file__).resolve().parents[1]

# 将项目根目录加入Python模块搜索路径
sys.path.insert(0, str(PROJECT_ROOT))

# 导入摄像头模块
from src.live.camera import Camera, CameraConfig, CameraError


# ==========================================
# 2. 摄像头测试参数
# ==========================================

# 摄像头编号
CAMERA_ID = 0

# 目标分辨率
WIDTH = 1280
HEIGHT = 720

# 目标帧率
TARGET_FPS = 30

# 默认开启镜像显示
MIRROR = True

# 显示窗口名称
WINDOW_NAME = "DanceVision - Camera Test"


# ==========================================
# 3. 主程序
# ==========================================

def main():

    print("=" * 50)
    print("DanceVision 摄像头测试程序")
    print("=" * 50)

    # 输出当前运行环境
    print("Python版本：", sys.version.split()[0])
    print("Python路径：", sys.executable)
    print("OpenCV版本：", cv2.__version__)

    print("-" * 50)

    print("摄像头编号：", CAMERA_ID)
    print("目标分辨率：", WIDTH, "x", HEIGHT)
    print("目标帧率：", TARGET_FPS)

    print("-" * 50)

    # 创建摄像头配置
    config = CameraConfig(
        device=CAMERA_ID,
        width=WIDTH,
        height=HEIGHT,
        fps=TARGET_FPS
    )

    # 初始化镜像状态
    mirror = MIRROR

    # 初始化FPS计算参数
    frame_count = 0
    fps = 0.0

    start_time = None
    first_time = None

    try:

        # 自动打开摄像头
        with Camera(config) as camera:

            print("摄像头打开成功！")
            print("M键：切换镜像")
            print("Q键：退出程序")
            print("Esc键：退出程序")

            print("-" * 50)

            # 持续读取摄像头画面
            while True:

                # 获取一帧数据
                frame_data = camera.read()

                # 获取原始图像
                frame = frame_data.image

                # 获取当前时间
                current_time = frame_data.received_s

                # 获取图像实际高度和宽度
                height, width = frame.shape[:2]

                # ==================================
                # 4. 第一次读取时输出实际分辨率
                # ==================================

                if start_time is None:

                    start_time = current_time
                    first_time = current_time

                    print(
                        f"实际分辨率：{width} x {height}"
                    )

                else:

                    frame_count += 1

                    # 计算经过的时间
                    elapsed_time = current_time - start_time

                    # 每秒更新一次FPS
                    if elapsed_time >= 1.0:

                        fps = frame_count / elapsed_time

                        print(f"实际预览FPS：{fps:.2f}")

                        # 重置统计数据
                        frame_count = 0
                        start_time = current_time

                # ==================================
                # 5. 水平镜像处理
                # ==================================

                if mirror:

                    display_frame = cv2.flip(frame, 1)

                else:

                    display_frame = frame.copy()

                # ==================================
                # 6. 在画面上显示调试信息
                # ==================================

                # 显示FPS
                cv2.putText(
                    display_frame,
                    f"FPS: {fps:.1f}",
                    (20, 40),
                    cv2.FONT_HERSHEY_SIMPLEX,
                    0.9,
                    (0, 255, 0),
                    2,
                    cv2.LINE_AA
                )

                # 显示实际分辨率
                cv2.putText(
                    display_frame,
                    f"Resolution: {width} x {height}",
                    (20, 80),
                    cv2.FONT_HERSHEY_SIMPLEX,
                    0.8,
                    (0, 255, 0),
                    2,
                    cv2.LINE_AA
                )

                # 显示镜像状态
                mirror_status = "ON" if mirror else "OFF"

                cv2.putText(
                    display_frame,
                    f"Mirror: {mirror_status}",
                    (20, 120),
                    cv2.FONT_HERSHEY_SIMPLEX,
                    0.8,
                    (0, 255, 0),
                    2,
                    cv2.LINE_AA
                )

                # 显示当前帧编号
                cv2.putText(
                    display_frame,
                    f"Frame: {frame_data.number}",
                    (20, 160),
                    cv2.FONT_HERSHEY_SIMPLEX,
                    0.8,
                    (0, 255, 0),
                    2,
                    cv2.LINE_AA
                )

                # 显示操作提示
                cv2.putText(
                    display_frame,
                    "M: Mirror    Q: Quit",
                    (20, height - 25),
                    cv2.FONT_HERSHEY_SIMPLEX,
                    0.7,
                    (0, 255, 255),
                    2,
                    cv2.LINE_AA
                )

                # ==================================
                # 7. 显示摄像头实时画面
                # ==================================

                cv2.imshow(
                    WINDOW_NAME,
                    display_frame
                )

                # ==================================
                # 8. 键盘操作检测
                # ==================================

                key = cv2.waitKey(1) & 0xFF

                # 按Q或者Esc退出
                if key in (ord("q"), ord("Q"), 27):
                    break

                # 按M切换镜像
                if key in (ord("m"), ord("M")):

                    mirror = not mirror

                    print(
                        "镜像状态：",
                        "开启" if mirror else "关闭"
                    )

                # 点击窗口关闭按钮时退出
                if cv2.getWindowProperty(
                    WINDOW_NAME,
                    cv2.WND_PROP_VISIBLE
                ) < 1:
                    break

            # ==================================
            # 9. 输出本次运行统计
            # ==================================

            total_time = current_time - first_time

            print("-" * 50)

            print("总采集帧数：", frame_data.number)

            print(f"总运行时间：{total_time:.2f} 秒")

            if total_time > 0:

                average_fps = (
                    frame_data.number - 1
                ) / total_time

                print(f"平均预览FPS：{average_fps:.2f}")

    # 摄像头异常处理
    except CameraError as error:

        print("摄像头异常：", error)

        return 1

    # OpenCV异常处理
    except cv2.error as error:

        print("OpenCV异常：", error)

        return 1

    # 手动中断程序
    except KeyboardInterrupt:

        print("程序已手动停止")

    # 无论程序是否发生异常，都关闭显示窗口
    finally:

        cv2.destroyAllWindows()

        print("摄像头资源已清理")
        print("程序运行结束")
        print("=" * 50)

    return 0


# ==========================================
# 10. 程序入口
# ==========================================

if __name__ == "__main__":

    sys.exit(main())