"""
DanceVision 导出视频完整性测试

检查内容：
1. 视频是否能够正常打开
2. 视频分辨率是否正确
3. 视频帧率是否正确
4. 实际总帧数是否一致
5. 视频时间戳是否与原始动作数据一致
6. 音频流是否可以正常解码
"""

from pathlib import Path
import subprocess
import sys
import time

import cv2
import numpy as np
import imageio_ffmpeg


# ============================================================
# 项目路径
# ============================================================

PROJECT_ROOT = Path(__file__).resolve().parents[1]

if str(PROJECT_ROOT) not in sys.path:
    sys.path.insert(0, str(PROJECT_ROOT))


from src.offline.video_exporter import VideoExportConfig


# ============================================================
# 音频检测
# ============================================================

def check_audio(video_path: Path) -> bool:
    """检查音频流是否存在且可以解码。"""

    ffmpeg_path = imageio_ffmpeg.get_ffmpeg_exe()

    command = [
        ffmpeg_path,

        "-hide_banner",
        "-loglevel", "error",
        "-xerror",

        "-i", str(video_path),

        "-map", "0:a:0",

        "-vn",

        "-f", "null",
        "-"
    ]

    result = subprocess.run(
        command,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE
    )

    if result.returncode != 0:

        print(
            result.stderr.decode(
                "utf-8",
                errors="replace"
            )
        )

        return False

    return True


# ============================================================
# 主测试程序
# ============================================================

def main():

    config = VideoExportConfig()

    video_path = config.output_path

    cache_path = (
        PROJECT_ROOT
        / "data"
        / "temp"
        / f"{config.song_id}_raw.npz"
    )

    print("=" * 65)
    print("DanceVision 导出视频完整性测试")
    print("=" * 65)

    if not video_path.is_file():
        raise FileNotFoundError(
            f"未找到导出视频：{video_path}"
        )

    if not cache_path.is_file():
        raise FileNotFoundError(
            f"未找到动作缓存：{cache_path}"
        )

    # 加载之前提取的原始动作时间戳
    with np.load(cache_path, allow_pickle=False) as data:

        source_timestamps = data["timestamps"].copy()

        source_fps = float(data["fps"])

    expected_frames = len(source_timestamps)

    # 打开导出视频
    cap = cv2.VideoCapture(str(video_path))

    if not cap.isOpened():
        cap.release()
        raise RuntimeError("无法打开导出视频")

    try:

        width = int(
            cap.get(cv2.CAP_PROP_FRAME_WIDTH)
        )

        height = int(
            cap.get(cv2.CAP_PROP_FRAME_HEIGHT)
        )

        fps = cap.get(cv2.CAP_PROP_FPS)

        metadata_frames = int(
            cap.get(cv2.CAP_PROP_FRAME_COUNT)
        )

        print(f"视频文件：{video_path.name}")
        print(f"输出分辨率：{width} x {height}")
        print(f"输出帧率：{fps:.3f} FPS")
        print(f"元数据总帧数：{metadata_frames}")
        print(f"标准动作总帧数：{expected_frames}")

        print("-" * 65)
        print("正在逐帧检查视频完整性...")

        timestamps = []

        frame_count = 0

        start_time = time.perf_counter()

        while True:

            success, frame = cap.read()

            if not success:
                break

            timestamp_ms = cap.get(
                cv2.CAP_PROP_POS_MSEC
            )

            timestamps.append(timestamp_ms)

            frame_count += 1

            # 每500帧显示一次检查进度
            if frame_count % 500 == 0:

                progress = (
                    frame_count / expected_frames * 100
                )

                print(
                    f"检测进度："
                    f"{frame_count}/{expected_frames} "
                    f"({progress:.1f}%)"
                )

        elapsed = time.perf_counter() - start_time

    finally:
        cap.release()

    if frame_count == 0:
        raise RuntimeError("未能读取任何视频帧")

    timestamps = np.asarray(
        timestamps,
        dtype=np.float64
    )

    # 比较相同帧编号对应的时间戳
    compare_count = min(
        len(timestamps),
        len(source_timestamps)
    )

    timestamp_errors = np.abs(
        timestamps[:compare_count]
        - source_timestamps[:compare_count]
    )

    max_error = float(np.max(timestamp_errors))

    mean_error = float(np.mean(timestamp_errors))

    # 检查重复或倒退的时间戳
    intervals = np.diff(timestamps)

    invalid_intervals = int(
        np.sum(intervals <= 0)
    )

    # 音频检测
    print("正在检查音频流...")

    audio_ok = check_audio(video_path)

    # 各项检测结果
    resolution_ok = (
        width == config.output_width
        and height == config.output_height
    )

    fps_ok = abs(fps - source_fps) < 0.01

    frame_count_ok = (
        frame_count == expected_frames
    )

    timestamps_ok = (
        frame_count_ok
        and np.all(np.isfinite(timestamps))
        and max_error <= 2.0
        and invalid_intervals == 0
    )

    file_size = (
        video_path.stat().st_size / 1024 / 1024
    )

    print()
    print("=" * 65)
    print("视频完整性测试结果")
    print("=" * 65)

    print(f"视频分辨率：{width} x {height}")
    print(f"视频帧率：{fps:.3f} FPS")
    print(f"原始动作帧数：{expected_frames}")
    print(f"实际读取帧数：{frame_count}")
    print(f"帧数差值：{frame_count - expected_frames}")

    print("-" * 65)

    print(f"首帧时间戳：{timestamps[0]:.3f} ms")
    print(f"末帧时间戳：{timestamps[-1]:.3f} ms")

    print(f"最大时间戳误差：{max_error:.3f} ms")
    print(f"平均时间戳误差：{mean_error:.3f} ms")

    print(f"异常时间间隔数量：{invalid_intervals}")

    print("-" * 65)

    print(f"视频文件大小：{file_size:.2f} MiB")
    print(f"逐帧检测耗时：{elapsed:.2f} 秒")

    print(
        f"平均读取速度："
        f"{frame_count / elapsed:.2f} FPS"
    )

    print("-" * 65)

    results = {
        "分辨率检查": resolution_ok,
        "帧率检查": fps_ok,
        "帧数完整性检查": frame_count_ok,
        "动作时间戳同步检查": timestamps_ok,
        "音频解码检查": audio_ok
    }

    for name, passed in results.items():

        status = "通过" if passed else "未通过"

        print(f"{name}：{status}")

    print("=" * 65)

    if all(results.values()):

        print("全部测试通过，可以进入下一阶段")

    else:

        print("存在异常，请检查导出参数")
        raise SystemExit(1)

    print("=" * 65)


if __name__ == "__main__":
    main()