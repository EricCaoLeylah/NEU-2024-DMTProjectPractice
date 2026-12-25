"""
DanceVision 离线舞蹈视频导出模块

功能：
1. 读取原始舞蹈视频
2. 按指定区域进行固定裁剪
3. 等比例缩放到目标分辨率
4. 使用 H.264 编码视频
5. 保留音频内容并编码为 AAC
6. 保持原始视频时间轴
7. 输出供 Unity 使用的 MP4 文件
"""

from dataclasses import dataclass
from pathlib import Path
import subprocess
import time

import cv2
import imageio_ffmpeg


# ============================================================
# 项目路径
# ============================================================

PROJECT_ROOT = Path(__file__).resolve().parents[2]

VIDEO_DIR = PROJECT_ROOT / "data" / "videos"


# ============================================================
# 视频导出配置
# ============================================================

@dataclass(frozen=True)
class VideoExportConfig:
    """舞蹈视频导出参数。"""

    # 歌曲编号
    song_id: str = "dance_01"

    # 原始视频尺寸
    source_width: int = 3840
    source_height: int = 2160

    # 裁剪区域
    crop_x: int = 1182
    crop_y: int = 0

    crop_width: int = 1620
    crop_height: int = 2160

    # 最终输出分辨率
    output_width: int = 1080
    output_height: int = 1440

    # 视频质量参数
    # CRF 越小，画质越高，文件也越大
    crf: int = 18

    # 编码速度
    preset: str = "medium"

    # 音频码率
    audio_bitrate: str = "192k"

    @property
    def input_path(self) -> Path:
        """原始视频路径。"""

        return VIDEO_DIR / f"{self.song_id}.mp4"

    @property
    def output_path(self) -> Path:
        """最终输出视频路径。"""

        return VIDEO_DIR / f"{self.song_id}_portrait.mp4"

    @property
    def temp_path(self) -> Path:
        """编码过程中的临时文件路径。"""

        return VIDEO_DIR / f"{self.song_id}_portrait.tmp.mp4"


# ============================================================
# 视频导出器
# ============================================================

class VideoExporter:
    """使用 FFmpeg 完成视频裁剪和导出。"""

    def __init__(self, config: VideoExportConfig):

        self.config = config

        # 获取当前虚拟环境中的 FFmpeg 程序
        self.ffmpeg_path = imageio_ffmpeg.get_ffmpeg_exe()

    def validate(self):
        """检查视频文件及裁剪参数。"""

        cfg = self.config

        if not cfg.input_path.is_file():
            raise FileNotFoundError(
                f"未找到原始视频：{cfg.input_path}"
            )

        if cfg.output_path.exists():
            raise FileExistsError(
                f"输出文件已经存在：{cfg.output_path}\n"
                "如需重新导出，请先备份或删除旧输出文件。"
            )

        if cfg.temp_path.exists():
            raise FileExistsError(
                f"发现上次未完成的临时文件：{cfg.temp_path}\n"
                "请确认没有其他导出任务运行后，再删除该临时文件。"
            )

        if cfg.crop_x < 0 or cfg.crop_y < 0:
            raise ValueError("裁剪起点不能为负数")

        if min(
            cfg.crop_width,
            cfg.crop_height,
            cfg.output_width,
            cfg.output_height
        ) <= 0:
            raise ValueError("视频尺寸必须大于零")

        if cfg.crop_x + cfg.crop_width > cfg.source_width:
            raise ValueError("裁剪区域超出视频右边界")

        if cfg.crop_y + cfg.crop_height > cfg.source_height:
            raise ValueError("裁剪区域超出视频下边界")

        # 确保裁剪前后的宽高比例一致
        if (
            cfg.crop_width * cfg.output_height
            != cfg.crop_height * cfg.output_width
        ):
            raise ValueError("裁剪比例与输出比例不一致")

        # 保证像素格式兼容
        values = (
            cfg.crop_x,
            cfg.crop_y,
            cfg.crop_width,
            cfg.crop_height,
            cfg.output_width,
            cfg.output_height
        )

        if any(value % 2 != 0 for value in values):
            raise ValueError("裁剪坐标和视频尺寸应为偶数")

        # 检查实际视频尺寸
        cap = cv2.VideoCapture(str(cfg.input_path))

        try:
            if not cap.isOpened():
                raise RuntimeError("无法打开原始视频")

            width = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH))
            height = int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT))

            if (width, height) != (
                cfg.source_width,
                cfg.source_height
            ):
                raise ValueError(
                    f"原始视频尺寸不匹配，实际为 {width} x {height}"
                )

        finally:
            cap.release()

    def build_command(self) -> list[str]:
        """构建 FFmpeg 视频处理命令。"""

        cfg = self.config

        # 先裁剪，再等比例缩放
        video_filter = (
            f"crop={cfg.crop_width}:{cfg.crop_height}:"
            f"{cfg.crop_x}:{cfg.crop_y},"
            f"scale={cfg.output_width}:{cfg.output_height}"
            f":flags=lanczos,"
            f"setsar=1"
        )

        command = [
            self.ffmpeg_path,

            # 隐藏多余的启动信息
            "-hide_banner",

            # 防止意外覆盖文件
            "-n",

            # 输入视频
            "-i", str(cfg.input_path),

            # 选择第一条视频流和音频流
            "-map", "0:v:0",
            "-map", "0:a:0",

            # 应用裁剪和缩放
            "-vf", video_filter,

            # 视频编码
            "-c:v", "libx264",

            # 编码速度与画质
            "-preset", cfg.preset,
            "-crf", str(cfg.crf),

            # 提高播放器兼容性
            "-pix_fmt", "yuv420p",

            # 按原始时间戳输出视频帧
            "-fps_mode", "passthrough",

            # 音频编码
            "-c:a", "aac",
            "-b:a", cfg.audio_bitrate,

            # 将 MP4 索引信息放在文件前部
            "-movflags", "+faststart",

            # 显示编码进度
            "-stats",

            # 临时输出文件
            str(cfg.temp_path)
        ]

        return command

    def export(self) -> Path:
        """执行视频导出。"""

        cfg = self.config

        print("=" * 65)
        print("DanceVision 舞蹈视频导出")
        print("=" * 65)

        self.validate()

        print(f"FFmpeg路径：{self.ffmpeg_path}")
        print(f"原始视频：{cfg.input_path}")
        print(f"输出视频：{cfg.output_path}")

        print("-" * 65)

        print(
            f"原始尺寸："
            f"{cfg.source_width} x {cfg.source_height}"
        )

        print(f"裁剪起点：({cfg.crop_x}, {cfg.crop_y})")

        print(
            f"裁剪尺寸："
            f"{cfg.crop_width} x {cfg.crop_height}"
        )

        print(
            f"输出尺寸："
            f"{cfg.output_width} x {cfg.output_height}"
        )

        print(f"视频质量CRF：{cfg.crf}")
        print(f"编码预设：{cfg.preset}")
        print(f"音频码率：{cfg.audio_bitrate}")

        print("-" * 65)
        print("开始导出视频，请耐心等待...", flush=True)

        command = self.build_command()

        start_time = time.perf_counter()

        try:
            # 启动 FFmpeg，实时显示编码信息
            subprocess.run(
                command,
                check=True
            )

            if not cfg.temp_path.is_file():
                raise RuntimeError("未生成视频文件")

            if cfg.temp_path.stat().st_size == 0:
                raise RuntimeError("导出的视频文件为空")

            # 编码成功后再改成正式文件名
            cfg.temp_path.rename(cfg.output_path)

        except subprocess.CalledProcessError as error:

            raise RuntimeError(
                f"FFmpeg视频导出失败，退出代码："
                f"{error.returncode}"
            ) from error

        elapsed = time.perf_counter() - start_time

        source_size = (
            cfg.input_path.stat().st_size / 1024 / 1024
        )

        output_size = (
            cfg.output_path.stat().st_size / 1024 / 1024
        )

        print()
        print("=" * 65)
        print("视频导出完成")
        print("=" * 65)

        print(f"原始文件大小：{source_size:.2f} MiB")
        print(f"输出文件大小：{output_size:.2f} MiB")

        print(
            f"输出大小占比："
            f"{output_size / source_size * 100:.2f}%"
        )

        print(f"导出耗时：{elapsed:.2f} 秒")
        print(f"保存位置：{cfg.output_path}")

        print("=" * 65)

        return cfg.output_path


# ============================================================
# 程序入口
# ============================================================

def main():

    config = VideoExportConfig()

    exporter = VideoExporter(config)

    exporter.export()


if __name__ == "__main__":
    main()