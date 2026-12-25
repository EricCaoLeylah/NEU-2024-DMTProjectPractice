"""
文件名称：extract_pose.py

所属模块：离线舞蹈谱面生成系统

主要功能：
1. 逐帧读取原始舞蹈视频
2. 等比例缩小4K图像用于模型推理
3. 提取33个人体姿态关键点
4. 提取12个核心游戏关节
5. 记录每帧时间戳
6. 统计关键点识别质量
7. 保存NPZ原始动作缓存
"""

import cv2
import sys
import time
import numpy as np

from pathlib import Path


# ==========================================
# 1. 获取项目根目录
# ==========================================

PROJECT_ROOT = Path(__file__).resolve().parents[2]

sys.path.insert(0, str(PROJECT_ROOT))


# ==========================================
# 2. 导入已有模块
# ==========================================

from src.offline.video_reader import VideoReader

from src.live.pose_detector import PoseDetector

from src.live.keypoints import KeypointExtractor


# ==========================================
# 3. 文件路径配置
# ==========================================

# 歌曲编号
SONG_ID = "dance_01"

# 输入视频路径
VIDEO_PATH = (

    PROJECT_ROOT

    / "data"

    / "videos"

    / f"{SONG_ID}.mp4"
)

# 缓存文件夹
OUTPUT_DIR = PROJECT_ROOT / "data" / "temp"

# 原始动作缓存文件
OUTPUT_PATH = OUTPUT_DIR / f"{SONG_ID}_raw.npz"


# ==========================================
# 4. 人体识别参数
# ==========================================

# 推理图像最大宽度
INFERENCE_WIDTH = 1280

# 关键点最低置信度
CONFIDENCE_THRESHOLD = 0.5

# 每处理多少帧输出一次进度
REPORT_INTERVAL = 100


# ==========================================
# 5. 等比例缩小图像
# ==========================================

def resize_for_inference(image):
    """
    将4K视频等比例缩小后进行人体识别。

    不改变原视频文件。
    不改变画面宽高比例。
    """

    height, width = image.shape[:2]

    # 原尺寸较小时直接返回
    if width <= INFERENCE_WIDTH:

        return image

    # 计算缩放比例
    scale = INFERENCE_WIDTH / width

    new_width = INFERENCE_WIDTH

    new_height = max(
        1,
        round(height * scale)
    )

    # 等比例缩小图像
    resized_image = cv2.resize(

        image,

        (new_width, new_height),

        interpolation=cv2.INTER_AREA
    )

    return resized_image


# ==========================================
# 6. 提取33个原始关键点
# ==========================================

def extract_raw_landmarks(pose_result):
    """
    返回形状为(33, 5)的数组。

    每个关键点依次保存：
    x、y、z、visibility、presence
    """

    # 坐标默认设为NaN，表示缺失
    landmarks = np.full(

        (33, 5),

        np.nan,

        dtype=np.float32
    )

    # 默认置信度为0
    landmarks[:, 3:] = 0.0

    # 未检测到人体时直接返回
    if not pose_result.detected:

        return landmarks

    # 遍历原始33个关键点
    for point in pose_result.landmarks:

        index = point.index

        if not 0 <= index < 33:

            continue

        landmarks[index] = [

            point.x,

            point.y,

            point.z,

            point.visibility,

            point.presence
        ]

    return landmarks


# ==========================================
# 7. 提取12个核心关节
# ==========================================

def extract_core_landmarks(keypoint_frame):
    """
    返回形状为(12, 3)的数组。

    每个关节保存：
    x、y、confidence

    同时返回12个关节的有效状态。
    """

    points = np.full(

        (12, 3),

        np.nan,

        dtype=np.float32
    )

    # 初始化关节有效性数组
    valid = np.zeros(

        12,

        dtype=bool
    )

    # 初始化置信度
    points[:, 2] = 0.0

    if not keypoint_frame.detected:

        return points, valid

    # 遍历核心关节
    for point in keypoint_frame.points:

        index = point.index

        points[index] = [

            point.x,

            point.y,

            point.confidence
        ]

        valid[index] = point.valid

    return points, valid


# ==========================================
# 8. 离线动作提取主程序
# ==========================================

def main():

    print("=" * 65)

    print("DanceVision 离线人体动作提取系统")

    print("=" * 65)

    print(f"输入视频：{VIDEO_PATH}")

    print(f"输出文件：{OUTPUT_PATH}")

    print("-" * 65)

    # 自动创建缓存文件夹
    OUTPUT_DIR.mkdir(

        parents=True,

        exist_ok=True
    )

    # 创建关键点提取器
    extractor = KeypointExtractor(

        confidence_threshold=CONFIDENCE_THRESHOLD
    )

    # ======================================
    # 9. 初始化数据容器
    # ======================================

    # 每帧时间戳
    timestamps = []

    # 每帧33个关键点
    raw_landmarks_list = []

    # 每帧12个核心关节
    core_landmarks_list = []

    # 每帧关节有效状态
    valid_list = []

    # 每帧人体检测状态
    detected_list = []

    # 每帧模型推理耗时
    inference_times = []

    # 统计变量
    total_frames = 0

    detected_frames = 0

    full_body_frames = 0

    # ======================================
    # 10. 打开视频及模型
    # ======================================

    with (
        VideoReader(VIDEO_PATH) as reader,
        PoseDetector() as detector
    ):

        info = reader.info

        print("视频打开成功")

        print("人体姿态识别模型加载成功")

        print("-" * 65)

        print(
            f"原始分辨率："
            f"{info.width} x {info.height}"
        )

        print(f"视频帧率：{info.fps:.3f} FPS")

        print(f"视频总帧数：{info.frame_count}")

        print(
            f"视频时长："
            f"{info.duration_seconds:.3f} 秒"
        )

        print("-" * 65)

        print("开始离线人体识别，请耐心等待...")

        start_time = time.perf_counter()

        # ==================================
        # 11. 逐帧读取视频
        # ==================================

        for video_frame in reader:

            # 获取原始图像
            image = video_frame.image

            # 获取视频时间戳
            timestamp_ms = video_frame.timestamp_ms

            # 等比例缩小图像
            inference_image = resize_for_inference(
                image
            )

            # 第一次读取时输出推理尺寸
            if total_frames == 0:

                h, w = inference_image.shape[:2]

                print(f"实际推理分辨率：{w} x {h}")

            # ==============================
            # 12. 执行人体姿态识别
            # ==============================

            pose_result = detector.detect(

                inference_image,

                timestamp_ms
            )

            # 提取33个原始关键点
            raw_points = extract_raw_landmarks(
                pose_result
            )

            # 提取12个核心关节
            keypoint_frame = extractor.extract(
                pose_result
            )

            core_points, valid_mask = (
                extract_core_landmarks(
                    keypoint_frame
                )
            )

            # ==============================
            # 13. 保存当前帧数据
            # ==============================

            timestamps.append(timestamp_ms)

            raw_landmarks_list.append(raw_points)

            core_landmarks_list.append(core_points)

            valid_list.append(valid_mask)

            detected_list.append(
                pose_result.detected
            )

            inference_times.append(
                pose_result.inference_ms
            )

            # ==============================
            # 14. 更新统计数据
            # ==============================

            total_frames += 1

            if pose_result.detected:

                detected_frames += 1

            if keypoint_frame.full_body:

                full_body_frames += 1

            # ==============================
            # 15. 输出处理进度
            # ==============================

            if (
                total_frames % REPORT_INTERVAL == 0
                or total_frames == 1
            ):

                elapsed = (
                    time.perf_counter() - start_time
                )

                processing_fps = (
                    total_frames / elapsed
                )

                if info.frame_count > 0:

                    progress = (
                        total_frames
                        / info.frame_count
                        * 100
                    )

                    remaining_frames = max(

                        0,

                        info.frame_count - total_frames
                    )

                    remaining_time = (
                        remaining_frames
                        / processing_fps
                    )

                    print(

                        f"进度：{progress:6.2f}% | "

                        f"帧数："
                        f"{total_frames}/{info.frame_count} | "

                        f"识别速度："
                        f"{processing_fps:.2f} FPS | "

                        f"有效关节："
                        f"{keypoint_frame.valid_count}/12 | "

                        f"预计剩余："
                        f"{remaining_time:.1f}s"
                    )

                else:

                    print(
                        f"已处理帧数：{total_frames}"
                    )

        # ==================================
        # 16. 检查视频读取完整性
        # ==================================

        if total_frames == 0:

            raise RuntimeError(
                "未读取到有效视频帧"
            )

        if (
            info.frame_count > 0
            and total_frames != info.frame_count
        ):

            raise RuntimeError(

                f"实际读取帧数{total_frames}与"

                f"视频总帧数{info.frame_count}不一致，"

                "已停止保存，请检查视频。"
            )

        # 记录原视频信息
        original_width = info.width

        original_height = info.height

        original_fps = info.fps

        duration_ms = info.duration_ms

        estimated_count = reader.estimated_count

    # ======================================
    # 17. 转换为NumPy数组
    # ======================================

    timestamps = np.asarray(

        timestamps,

        dtype=np.int64
    )

    raw_landmarks = np.asarray(

        raw_landmarks_list,

        dtype=np.float32
    )

    core_landmarks = np.asarray(

        core_landmarks_list,

        dtype=np.float32
    )

    valid_mask = np.asarray(

        valid_list,

        dtype=bool
    )

    detected = np.asarray(

        detected_list,

        dtype=bool
    )

    inference_times = np.asarray(

        inference_times,

        dtype=np.float32
    )

    # 检查时间戳是否严格递增
    if not np.all(np.diff(timestamps) > 0):

        raise RuntimeError(
            "视频时间戳存在重复或倒退"
        )

    # ======================================
    # 18. 保存NPZ缓存文件
    # ======================================

    print("-" * 65)

    print("正在保存原始动作数据...")

    # 先写入临时文件，完成后再替换
    temp_path = OUTPUT_PATH.with_suffix(
        ".tmp.npz"
    )

    np.savez_compressed(

        temp_path,

        song_id=SONG_ID,

        width=original_width,

        height=original_height,

        fps=original_fps,

        duration_ms=duration_ms,

        frame_count=total_frames,

        timestamps=timestamps,

        raw_landmarks=raw_landmarks,

        core_landmarks=core_landmarks,

        valid_mask=valid_mask,

        detected=detected,

        inference_times=inference_times,

        confidence_threshold=CONFIDENCE_THRESHOLD,

        estimated_count=estimated_count
    )

    # 替换正式缓存文件
    temp_path.replace(OUTPUT_PATH)

    # ======================================
    # 19. 输出性能统计
    # ======================================

    total_time = (
        time.perf_counter() - start_time
    )

    detection_rate = (
        detected_frames / total_frames * 100
    )

    full_body_rate = (
        full_body_frames / total_frames * 100
    )

    average_valid_count = np.mean(
        np.sum(valid_mask, axis=1)
    )

    file_size = (
        OUTPUT_PATH.stat().st_size
        / 1024
        / 1024
    )

    print("=" * 65)

    print("离线人体动作提取结果")

    print("=" * 65)

    print(f"总处理帧数：{total_frames}")

    print(f"人体检测成功帧数：{detected_frames}")

    print(f"全身有效帧数：{full_body_frames}")

    print(f"人体检出率：{detection_rate:.2f}%")

    print(f"全身有效率：{full_body_rate:.2f}%")

    print(
        f"平均有效关节数："
        f"{average_valid_count:.2f}/12"
    )

    print(
        f"平均模型推理耗时："
        f"{np.mean(inference_times):.2f} ms"
    )

    print(
        f"平均处理速度："
        f"{total_frames / total_time:.2f} FPS"
    )

    print(f"总处理耗时：{total_time:.2f} 秒")

    print(f"估算时间戳帧数：{estimated_count}")

    print(f"缓存文件大小：{file_size:.2f} MB")

    print(f"原始关键点数组：{raw_landmarks.shape}")

    print(f"核心关节数组：{core_landmarks.shape}")

    print(f"输出路径：{OUTPUT_PATH}")

    print("=" * 65)

    print("离线人体动作提取完成")


# ==========================================
# 20. 程序入口
# ==========================================

if __name__ == "__main__":

    main()