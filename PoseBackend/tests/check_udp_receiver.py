"""
文件名称：check_udp_receiver.py

功能：
1. 模拟Unity接收Python发送的人体数据
2. 解析JSON数据包
3. 检查关节数量
4. 统计每秒接收频率
5. 检查有效关节数量

退出方式：
接收数据后连续5秒无数据自动退出
或者使用Ctrl+C
"""

import socket
import json
import time


# ==========================================
# 1. 接收端配置
# ==========================================

HOST = "127.0.0.1"

PORT = 5055

BUFFER_SIZE = 4096


# ==========================================
# 2. 主程序
# ==========================================

def main():

    print("=" * 55)

    print("DanceVision UDP模拟接收端")

    print("=" * 55)

    # 创建UDP接收套接字
    with socket.socket(
        socket.AF_INET,
        socket.SOCK_DGRAM
    ) as receiver:

        # 绑定本地地址
        receiver.bind((HOST, PORT))

        # 设置接收超时时间
        receiver.settimeout(1.0)

        print(f"监听IP：{HOST}")

        print(f"监听端口：{PORT}")

        print("等待人体姿态数据...")

        print("-" * 55)

        # 初始化统计变量
        total_packets = 0

        total_bytes = 0

        interval_packets = 0

        error_count = 0

        start_time = None

        report_time = None

        last_received_time = None

        try:

            while True:

                try:

                    # 接收UDP数据
                    data, address = receiver.recvfrom(
                        BUFFER_SIZE
                    )

                except socket.timeout:

                    # 收到过数据后，
                    # 连续5秒没有新数据则结束
                    if last_received_time is not None:

                        if (
                            time.perf_counter()
                            - last_received_time
                            >= 5.0
                        ):

                            print("发送端已停止")

                            break

                    continue

                # 获取当前时间
                now = time.perf_counter()

                last_received_time = now

                try:

                    # 将字节数据转换为JSON对象
                    packet = json.loads(
                        data.decode("utf-8")
                    )

                    # 获取时间戳
                    timestamp = packet["CaptureTimeMs"]

                    # 获取关节数组
                    joints = packet["Joints"]

                    # 校验关节数量
                    if len(joints) != 12:

                        raise ValueError(
                            "接收到的关节数量不正确"
                        )

                    # 统计有效关节
                    valid_count = 0

                    for joint in joints:

                        x = joint["Position"]["x"]

                        y = joint["Position"]["y"]

                        confidence = joint["Confidence"]

                        # 检查字段范围
                        if not (
                            0 <= x <= 1
                            and 0 <= y <= 1
                            and 0 <= confidence <= 1
                        ):

                            raise ValueError(
                                "关节坐标或置信度超出范围"
                            )

                        if confidence >= 0.5:

                            valid_count += 1

                except (
                    ValueError,
                    KeyError,
                    TypeError
                ) as error:

                    error_count += 1

                    print("数据解析失败：", error)

                    continue

                # 首次收到有效数据
                if start_time is None:

                    start_time = now

                    report_time = now

                    print("首次接收成功！")

                    print("数据来源：", address)

                    print("首个数据包内容：")

                    print(
                        json.dumps(
                            packet,
                            indent=2,
                            ensure_ascii=False
                        )
                    )

                    print("-" * 55)

                # 更新统计数据
                total_packets += 1

                total_bytes += len(data)

                interval_packets += 1

                elapsed = now - report_time

                # 每秒输出一次统计结果
                if elapsed >= 1.0:

                    receive_fps = (
                        interval_packets / elapsed
                    )

                    print(

                        f"接收频率：{receive_fps:.2f} Hz | "

                        f"时间戳：{timestamp} ms | "

                        f"有效关节：{valid_count}/12 | "

                        f"包大小：{len(data)} B"
                    )

                    interval_packets = 0

                    report_time = now

        except KeyboardInterrupt:

            print("手动停止接收")

        finally:

            print("=" * 55)

            print("UDP接收测试结果")

            print("=" * 55)

            print(f"有效数据包：{total_packets}")

            print(f"错误数据包：{error_count}")

            if total_packets > 0:

                print(
                    f"平均数据包大小："
                    f"{total_bytes / total_packets:.2f} B"
                )

            if (
                start_time is not None
                and last_received_time > start_time
            ):

                duration = (
                    last_received_time - start_time
                )

                print(
                    f"平均接收频率："
                    f"{(total_packets - 1) / duration:.2f} Hz"
                )

            print("接收端关闭")


if __name__ == "__main__":

    main()