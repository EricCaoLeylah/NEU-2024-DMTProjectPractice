"""
摄像头性能测试程序

测试不同分辨率和采集后端下的实际帧率。
仅采集图像，不显示画面，不进行人体识别。
"""

import cv2
import time


# 摄像头编号
CAMERA_ID = 0

# 每组测试时间
TEST_TIME = 10

# 摄像头预热时间
WARMUP_TIME = 3


def benchmark_camera(width, height, backend, backend_name):
    """
    测试指定分辨率与采集后端的实际性能
    """

    print("=" * 50)

    print(f"采集方式：{backend_name}")
    print(f"目标分辨率：{width} x {height}")

    # 打开摄像头
    cap = cv2.VideoCapture(CAMERA_ID, backend)

    try:

        if not cap.isOpened():
            print("摄像头打开失败")
            return

        # 设置目标分辨率
        cap.set(cv2.CAP_PROP_FRAME_WIDTH, width)
        cap.set(cv2.CAP_PROP_FRAME_HEIGHT, height)

        # 设置目标帧率
        cap.set(cv2.CAP_PROP_FPS, 30)

        # 获取实际使用的后端
        print("实际后端：", cap.getBackendName())

        # 获取驱动报告的帧率
        print("驱动报告FPS：", cap.get(cv2.CAP_PROP_FPS))

        # 摄像头预热
        print("摄像头预热中...")

        warmup_start = time.perf_counter()

        while time.perf_counter() - warmup_start < WARMUP_TIME:

            success, frame = cap.read()

            if not success or frame is None:
                print("预热读取失败")
                return

        # 获取实际分辨率
        actual_height, actual_width = frame.shape[:2]

        print(
            f"实际分辨率："
            f"{actual_width} x {actual_height}"
        )

        # 开始性能测试
        print("正在测试，请等待...")

        frame_count = 0

        start_time = time.perf_counter()

        while time.perf_counter() - start_time < TEST_TIME:

            success, frame = cap.read()

            if not success or frame is None:

                print("图像读取失败")
                return

            frame_count += 1

        # 计算实际耗时
        elapsed_time = time.perf_counter() - start_time

        # 计算平均FPS
        fps = frame_count / elapsed_time

        # 计算平均每帧耗时
        frame_time = elapsed_time * 1000 / frame_count

        print(f"采集总帧数：{frame_count}")

        print(f"实际测试时间：{elapsed_time:.2f} 秒")

        print(f"平均采集FPS：{fps:.2f}")

        print(f"平均每帧耗时：{frame_time:.2f} ms")

    except cv2.error as error:

        print("OpenCV异常：", error)

    finally:

        # 释放摄像头
        cap.release()

    print()


def main():

    print("DanceVision 摄像头性能测试")

    # 测试不同采集后端和分辨率
    test_cases = [

        (1280, 720, cv2.CAP_ANY, "默认驱动"),

        (640, 480, cv2.CAP_ANY, "默认驱动"),

        (1280, 720, cv2.CAP_DSHOW, "DirectShow"),

        (640, 480, cv2.CAP_DSHOW, "DirectShow"),

        (1280, 720, cv2.CAP_MSMF, "MSMF"),

        (640, 480, cv2.CAP_MSMF, "MSMF"),

    ]

    # 依次执行测试
    for width, height, backend, name in test_cases:
        benchmark_camera(
            width,
            height,
            backend,
            name
        )

        # 等待摄像头资源释放
        time.sleep(1)

    print("=" * 50)

    print("全部性能测试结束")


if __name__ == "__main__":

    main()