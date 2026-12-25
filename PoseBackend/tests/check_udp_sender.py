"""
文件名称：check_udp_sender.py

功能：
1. 构造模拟人体关节
2. 生成与Unity演示程序一致的站立动作
3. 通过UDP发送模拟人体数据
4. 测试正常人体、关节缺失和玩家离场
"""

import sys
import time

from pathlib import Path


# ==========================================
# 1. 导入项目模块
# ==========================================

PROJECT_ROOT = Path(__file__).resolve().parents[1]

sys.path.insert(0, str(PROJECT_ROOT))

from src.live.keypoints import (

    Keypoint,

    KeypointFrame,

    KEYPOINT_NAMES
)

from src.live.udp_sender import UdpSender


# ==========================================
# 2. 测试参数
# ==========================================

HOST = "127.0.0.1"

PORT = 5055

TARGET_FPS = 30

TEST_DURATION = 30


# ==========================================
# 3. 模拟站立人体坐标
# ==========================================

# 与队友B的CreateStandingPose一致

STANDING_POSE = [

    (0.40, 0.20),    # 左肩
    (0.60, 0.20),    # 右肩

    (0.30, 0.40),    # 左肘
    (0.70, 0.40),    # 右肘

    (0.20, 0.60),    # 左腕
    (0.80, 0.60),    # 右腕

    (0.45, 0.50),    # 左髋
    (0.55, 0.50),    # 右髋

    (0.45, 0.70),    # 左膝
    (0.55, 0.70),    # 右膝

    (0.45, 0.90),    # 左踝
    (0.55, 0.90)     # 右踝
]


# ==========================================
# 4. 创建模拟人体数据
# ==========================================

def create_fake_frame(elapsed):

    points = []

    # 前10秒：完整人体
    # 中间10秒：左腕缺失
    # 最后10秒：玩家离场

    detected = elapsed < 20

    for index, position in enumerate(STANDING_POSE):

        x, y = position

        confidence = 1.0

        valid = True

        # 模拟左腕缺失
        if 10 <= elapsed < 20 and index == 4:

            confidence = 0.1

            valid = False

        # 模拟玩家离场
        if not detected:

            x = 0.0

            y = 0.0

            confidence = 0.0

            valid = False

        # 创建关节对象
        point = Keypoint(

            index=index,

            name=KEYPOINT_NAMES[index],

            x=x,

            y=y,

            confidence=confidence,

            valid=valid
        )

        points.append(point)

    # 创建整帧人体数据
    return KeypointFrame(

        detected=detected,

        points=points,

        timestamp_ms=int(elapsed * 1000)
    )


# ==========================================
# 5. 主程序
# ==========================================

def main():

    print("=" * 55)

    print("DanceVision UDP模拟发送端")

    print("=" * 55)

    print(f"目标IP：{HOST}")

    print(f"目标端口：{PORT}")

    print(f"发送频率：{TARGET_FPS} Hz")

    print(f"测试时间：{TEST_DURATION} 秒")

    print("-" * 55)

    print("第0~10秒：完整人体")

    print("第10~20秒：左腕缺失")

    print("第20~30秒：玩家离场")

    print("-" * 55)

    # 计算每帧发送间隔
    interval = 1.0 / TARGET_FPS

    # 创建UDP发送端
    with UdpSender(HOST, PORT) as sender:

        start_time = time.perf_counter()

        next_send_time = start_time

        report_time = start_time

        try:

            while True:

                now = time.perf_counter()

                elapsed = now - start_time

                # 达到测试时间后退出
                if elapsed >= TEST_DURATION:

                    break

                # 控制发送频率
                if now < next_send_time:

                    time.sleep(
                        next_send_time - now
                    )

                    continue

                # 创建模拟人体数据
                frame = create_fake_frame(elapsed)

                # 发送数据
                packet_size = sender.send(frame)

                # 更新下一次发送时间
                next_send_time += interval

                # 避免长时间卡顿后集中补发数据
                if next_send_time < now:

                    next_send_time = now + interval

                # 每秒输出一次数据
                if now - report_time >= 1.0:

                    print(

                        f"运行时间：{elapsed:.1f}s | "

                        f"有效关节："
                        f"{frame.valid_count}/12 | "

                        f"累计发送："
                        f"{sender.packet_count} | "

                        f"包大小：{packet_size} B"
                    )

                    report_time = now

        except KeyboardInterrupt:

            print("手动停止发送")

        finally:

            duration = (
                time.perf_counter() - start_time
            )

            print("=" * 55)

            print("UDP发送测试结果")

            print("=" * 55)

            print(
                f"运行时间：{duration:.2f} 秒"
            )

            print(
                f"发送数据包：{sender.packet_count}"
            )

            if duration > 0:

                print(
                    f"平均发送频率："
                    f"{sender.packet_count / duration:.2f} Hz"
                )

            if sender.packet_count > 0:

                print(
                    f"平均包大小："
                    f"{sender.total_bytes / sender.packet_count:.2f} B"
                )

            print("发送端关闭")


if __name__ == "__main__":

    main()