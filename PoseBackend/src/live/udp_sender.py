"""
文件名称：udp_sender.py

模块功能：
1. 将12个核心人体关节转换为Unity数据格式
2. 将人体姿态数据序列化为JSON
3. 通过UDP协议发送数据
4. 管理UDP通信资源

通信对象：
Unity PoseFrame / PoseJoint
"""

import json
import socket

from math import isfinite


# ==========================================
# 1. UDP默认通信参数
# ==========================================

DEFAULT_HOST = "127.0.0.1"

DEFAULT_PORT = 5055


# ==========================================
# 2. 人体数据编码
# ==========================================

def encode_pose(frame):
    """
    将KeypointFrame转换为Unity所需的JSON字节数据

    参数：
        frame：人体关键点数据对象

    返回：
        UTF-8编码的JSON字节数据
    """

    # 检查关节数量
    if len(frame.points) != 12:

        raise ValueError(
            "人体数据必须包含12个关节"
        )

    # 创建Unity关节数组
    joints = []

    # 遍历12个核心关节
    for i, point in enumerate(frame.points):

        # 检查关节编号顺序
        if point.index != i:

            raise ValueError(
                f"关节顺序错误，期望编号为{i}"
            )

        # 获取归一化坐标及置信度
        x = point.x

        y = point.y

        confidence = point.confidence

        # 判断当前关节是否可以使用
        valid = (

            frame.detected

            and point.valid

            and 0 <= x <= 1

            and 0 <= y <= 1

            and 0.5 <= confidence <= 1
        )

        # 无效关节统一清零
        if not valid:

            x = 0.0

            y = 0.0

            confidence = 0.0

        # 按Unity PoseJoint结构封装
        joint = {

            "Position": {

                "x": round(x, 5),

                "y": round(y, 5)
            },

            "Confidence": round(
                confidence,
                4
            )
        }

        # 添加到关节数组
        joints.append(joint)

    # 获取时间戳
    timestamp = frame.timestamp_ms

    # 检查时间戳是否合法
    if not isfinite(timestamp) or timestamp < 0:

        raise ValueError("人体数据时间戳无效")

    # 按照Unity PoseFrame结构封装
    packet = {

        "CaptureTimeMs": timestamp,

        "Joints": joints
    }

    # JSON序列化
    json_text = json.dumps(

        packet,

        # 删除不必要的空格
        separators=(",", ":"),

        # 禁止输出NaN等非法JSON数值
        allow_nan=False
    )

    # 转换为UTF-8字节数据
    return json_text.encode("utf-8")


# ==========================================
# 3. UDP发送类
# ==========================================

class UdpSender:

    def __init__(
        self,
        host=DEFAULT_HOST,
        port=DEFAULT_PORT
    ):
        """
        初始化UDP发送端
        """

        # 保存目标地址
        self.address = (host, port)

        # 创建IPv4 UDP套接字
        self.sock = socket.socket(

            socket.AF_INET,

            socket.SOCK_DGRAM
        )

        # 累计发送数据包数量
        self.packet_count = 0

        # 累计发送字节数
        self.total_bytes = 0

    def send(self, frame):
        """
        发送一帧人体姿态数据

        返回：
            本次发送的字节数
        """

        # 转换为JSON字节数据
        data = encode_pose(frame)

        # 发送至指定地址
        sent_bytes = self.sock.sendto(

            data,

            self.address
        )

        # 更新统计信息
        self.packet_count += 1

        self.total_bytes += sent_bytes

        return sent_bytes

    def close(self):
        """
        关闭UDP套接字
        """

        self.sock.close()

    def __enter__(self):

        return self

    def __exit__(
        self,
        exc_type,
        exc_value,
        traceback
    ):

        self.close()