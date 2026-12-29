"""
DanceVision 标准动作JSON完整性测试

主要功能：
1. 检查JSON文件及字段完整性
2. 检查歌曲信息与视频参数
3. 检查每一帧动作数据
4. 检查关节坐标及置信度
5. 对比平滑后的原始动作缓存
6. 检查评分覆盖率
7. 检查人工排除区间
8. 检查不可评分帧保护
9. 统计JSON读取性能

注意：
本程序仅用于读取和检查数据，不修改任何原始文件。
"""

from pathlib import Path
import json
import math
import sys
import time

import cv2
import numpy as np


# ============================================================
# 项目路径
# ============================================================

PROJECT_ROOT = Path(__file__).resolve().parents[1]

if str(PROJECT_ROOT) not in sys.path:

    sys.path.insert(
        0,
        str(PROJECT_ROOT)
    )


from src.offline.chart_exporter import ChartConfig

from src.offline.video_exporter import VideoExportConfig


# ============================================================
# 测试配置
# ============================================================

EXPECTED_SONG_ID = "dance_01"

EXPECTED_FRAME_COUNT = 5506

EXPECTED_JOINT_COUNT = 12

EXPECTED_FPS = 30.0

EXPECTED_DURATION_MS = 183533

EXPECTED_SCOREABLE_COUNT = 5398

EXPECTED_INVALID_COUNT = 108

EXPECTED_SOURCE_SIZE = (3840, 2160)

EXPECTED_VIDEO_SIZE = (1080, 1440)

# JSON输出保留6位小数
VALUE_TOLERANCE = 0.000001

# 最低有效关节置信度
CONFIDENCE_THRESHOLD = 0.50

# 最低有效骨骼权重
MINIMUM_COVERAGE = 0.60

# 人工排除区间
EXPECTED_EXCLUDED_RANGES = (
    (1547, 1559),
)


# ============================================================
# Unity评分骨骼权重
# 独立定义，避免直接复用导出逻辑导致错误无法发现
# ============================================================

BONES = (
    (0, 2, 0.200),
    (1, 3, 0.200),

    (2, 4, 0.125),
    (3, 5, 0.125),

    (6, 8, 0.100),
    (7, 9, 0.100),

    (8, 10, 0.075),
    (9, 11, 0.075)
)


# ============================================================
# 调试辅助函数
# ============================================================

def format_time(timestamp_ms: int) -> str:
    """将毫秒转换为分钟、秒、毫秒。"""

    timestamp_ms = int(timestamp_ms)

    minutes = timestamp_ms // 60000

    seconds = (
        timestamp_ms % 60000
    ) // 1000

    milliseconds = timestamp_ms % 1000

    return (
        f"{minutes:02d}:"
        f"{seconds:02d}."
        f"{milliseconds:03d}"
    )


def is_number(value) -> bool:
    """判断是否为合法有限数字。"""

    return (
        type(value) in (int, float)
        and math.isfinite(value)
    )


def reject_invalid_constant(value):
    """禁止JSON中出现NaN或Infinity。"""

    raise ValueError(
        f"JSON中存在非法数值：{value}"
    )


def find_invalid_segments(
    scoreable: np.ndarray
) -> list[tuple[int, int]]:
    """
    查找连续不可评分区间。

    返回：
        [(开始帧, 结束帧), ...]
    """

    segments = []

    start = None

    for index, valid in enumerate(scoreable):

        if not valid:

            if start is None:
                start = index

        elif start is not None:

            segments.append(
                (start, index - 1)
            )

            start = None

    if start is not None:

        segments.append(
            (start, len(scoreable) - 1)
        )

    return segments


# ============================================================
# 骨骼评分覆盖率计算
# ============================================================

def calculate_coverage(
    landmarks: np.ndarray,
    valid_mask: np.ndarray
) -> np.ndarray:
    """
    独立计算每一帧的有效骨骼权重。

    landmarks：
        (总帧数, 12, 3)

    valid_mask：
        (总帧数, 12)
    """

    frame_count = len(landmarks)

    coverage = np.zeros(
        frame_count,
        dtype=np.float64
    )

    for start, end, weight in BONES:

        start_valid = valid_mask[:, start]

        end_valid = valid_mask[:, end]

        # 骨骼方向向量
        direction = (
            landmarks[:, end, :2]
            - landmarks[:, start, :2]
        )

        # 骨骼长度平方
        length_squared = np.sum(
            direction ** 2,
            axis=1
        )

        confidence_ok = (
            (landmarks[:, start, 2]
             >= CONFIDENCE_THRESHOLD)
            &
            (landmarks[:, end, 2]
             >= CONFIDENCE_THRESHOLD)
        )

        bone_valid = (
            start_valid
            & end_valid
            & confidence_ok
            & np.isfinite(length_squared)
            & (length_squared >= 1e-6)
        )

        coverage[bone_valid] += weight

    return coverage


# ============================================================
# 单个关节检查
# ============================================================

def read_joint(
    joint: dict,
    frame_index: int,
    joint_index: int
):
    """
    解析并检查单个关节。

    按照Unity PoseJoint的字段结构读取。
    """

    location = (
        f"第{frame_index}帧，"
        f"第{joint_index}号关节"
    )

    if not isinstance(joint, dict):

        raise ValueError(
            f"{location}：关节结构错误"
        )

    if "Position" not in joint:

        raise ValueError(
            f"{location}：缺少Position"
        )

    if "Confidence" not in joint:

        raise ValueError(
            f"{location}：缺少Confidence"
        )

    position = joint["Position"]

    if not isinstance(position, dict):

        raise ValueError(
            f"{location}：Position结构错误"
        )

    if "x" not in position or "y" not in position:

        raise ValueError(
            f"{location}：缺少坐标字段"
        )

    x = position["x"]

    y = position["y"]

    confidence = joint["Confidence"]

    if not all(
        is_number(value)
        for value in (x, y, confidence)
    ):

        raise ValueError(
            f"{location}：存在非法数值"
        )

    if not 0.0 <= x <= 1.0:

        raise ValueError(
            f"{location}：X坐标越界，x={x}"
        )

    if not 0.0 <= y <= 1.0:

        raise ValueError(
            f"{location}：Y坐标越界，y={y}"
        )

    if not 0.0 <= confidence <= 1.0:

        raise ValueError(
            f"{location}：置信度越界"
        )

    # 当前导出规则下，
    # 无效关节的坐标和置信度均应为0
    if confidence == 0.0:

        if x != 0.0 or y != 0.0:

            raise ValueError(
                f"{location}：无效关节未清零"
            )

    elif confidence < CONFIDENCE_THRESHOLD:

        raise ValueError(
            f"{location}：存在未清零的低置信度关节"
        )

    return (
        float(x),
        float(y),
        float(confidence)
    )


# ============================================================
# 主测试程序
# ============================================================

def main():

    config = ChartConfig()

    video_config = VideoExportConfig()

    json_path = config.output_path

    cache_path = config.input_path

    video_path = video_config.output_path

    print("=" * 75)
    print("DanceVision 标准动作JSON完整性测试")
    print("=" * 75)

    # ========================================================
    # 第一部分：文件存在性检查
    # ========================================================

    for path in (
        json_path,
        cache_path,
        video_path
    ):

        if not path.is_file():

            raise FileNotFoundError(
                f"未找到文件：{path}"
            )

    print("JSON文件：", json_path.name)

    print("动作缓存：", cache_path.name)

    print("视频文件：", video_path.name)

    file_size = (
        json_path.stat().st_size
        / 1024
        / 1024
    )

    print(f"JSON文件大小：{file_size:.3f} MiB")

    # ========================================================
    # 第二部分：JSON读取
    # ========================================================

    print("-" * 75)
    print("正在读取标准动作JSON文件...")

    load_start = time.perf_counter()

    with json_path.open(
        "r",
        encoding="utf-8"
    ) as file:

        chart = json.load(
            file,
            parse_constant=reject_invalid_constant
        )

    load_elapsed = (
        time.perf_counter() - load_start
    )

    print(
        f"JSON读取耗时："
        f"{load_elapsed * 1000:.3f} ms"
    )

    if not isinstance(chart, dict):

        raise ValueError(
            "JSON根节点必须为对象"
        )

    # ========================================================
    # 第三部分：歌曲字段完整性
    # ========================================================

    required_fields = (
        "Version",
        "SongId",
        "VideoFile",
        "Fps",
        "DurationMs",
        "FrameCount",
        "JointCount",
        "SourceWidth",
        "SourceHeight",
        "VideoWidth",
        "VideoHeight",
        "Mirror",
        "Frames"
    )

    missing_fields = [
        key
        for key in required_fields
        if key not in chart
    ]

    if missing_fields:

        raise ValueError(
            f"JSON缺少字段：{missing_fields}"
        )

    integer_fields = (
        "Version",
        "FrameCount",
        "JointCount",
        "SourceWidth",
        "SourceHeight",
        "VideoWidth",
        "VideoHeight"
    )

    for key in integer_fields:

        if type(chart[key]) is not int:

            raise ValueError(
                f"{key}字段必须为整数"
            )

    if not is_number(chart["Fps"]):

        raise ValueError("Fps字段无效")

    if not is_number(chart["DurationMs"]):

        raise ValueError("DurationMs字段无效")

    if type(chart["Mirror"]) is not bool:

        raise ValueError(
            "Mirror字段必须为布尔值"
        )

    frames = chart["Frames"]

    if not isinstance(frames, list):

        raise ValueError(
            "Frames字段必须为数组"
        )

    frame_count = len(frames)

    if frame_count == 0:

        raise ValueError("JSON中没有动作帧")

    if frame_count != EXPECTED_FRAME_COUNT:

        raise ValueError(
            f"动作总帧数错误：{frame_count}"
        )

    print("JSON必要字段检查通过")

    # ========================================================
    # 第四部分：读取原始动作缓存
    # ========================================================

    with np.load(
        cache_path,
        allow_pickle=False
    ) as cache:

        cache_landmarks = (
            cache["core_landmarks"].copy()
        )

        cache_valid = (
            cache["valid_mask"].astype(bool)
        )

        cache_timestamps = (
            cache["timestamps"].copy()
        )

        cache_fps = float(cache["fps"])

        cache_width = int(cache["width"])

        cache_height = int(cache["height"])

    if cache_landmarks.shape != (
        frame_count,
        EXPECTED_JOINT_COUNT,
        3
    ):

        raise ValueError(
            "动作缓存与JSON关节尺寸不匹配"
        )

    if cache_valid.shape != (
        frame_count,
        EXPECTED_JOINT_COUNT
    ):

        raise ValueError(
            "原始缓存有效性数据尺寸错误"
        )

    if cache_timestamps.shape != (frame_count,):

        raise ValueError(
            "原始动作时间戳数量错误"
        )

    # ========================================================
    # 第五部分：读取视频元数据
    # ========================================================

    cap = cv2.VideoCapture(
        str(video_path)
    )

    try:

        if not cap.isOpened():

            raise RuntimeError(
                "无法打开导出视频"
            )

        video_width = int(
            cap.get(cv2.CAP_PROP_FRAME_WIDTH)
        )

        video_height = int(
            cap.get(cv2.CAP_PROP_FRAME_HEIGHT)
        )

        video_fps = cap.get(
            cv2.CAP_PROP_FPS
        )

        video_frames = int(
            cap.get(cv2.CAP_PROP_FRAME_COUNT)
        )

    finally:

        cap.release()

    # ========================================================
    # 第六部分：歌曲基础信息
    # ========================================================

    print("=" * 75)
    print("歌曲基础信息")
    print("=" * 75)

    print(f"数据版本：{chart['Version']}")

    print(f"歌曲编号：{chart['SongId']}")

    print(f"对应视频：{chart['VideoFile']}")

    print(f"视频帧率：{chart['Fps']:.3f} FPS")

    print(f"视频时长：{chart['DurationMs']} ms")

    print(f"JSON声明帧数：{chart['FrameCount']}")

    print(f"JSON实际帧数：{frame_count}")

    print(f"视频元数据帧数：{video_frames}")

    print(f"每帧关节数：{chart['JointCount']}")

    print(
        f"原始视频尺寸："
        f"{chart['SourceWidth']} x "
        f"{chart['SourceHeight']}"
    )

    print(
        f"播放视频尺寸："
        f"{chart['VideoWidth']} x "
        f"{chart['VideoHeight']}"
    )

    print(f"镜像状态：{chart['Mirror']}")

    # ========================================================
    # 第七部分：逐帧解析
    # ========================================================

    print("-" * 75)
    print("正在逐帧检查动作数据...")

    check_start = time.perf_counter()

    json_landmarks = np.zeros(
        (
            frame_count,
            EXPECTED_JOINT_COUNT,
            3
        ),
        dtype=np.float64
    )

    json_timestamps = np.zeros(
        frame_count,
        dtype=np.int64
    )

    json_scoreable = np.zeros(
        frame_count,
        dtype=bool
    )

    for frame_index, frame in enumerate(frames):

        if not isinstance(frame, dict):

            raise ValueError(
                f"第{frame_index}帧结构错误"
            )

        for field in (
            "CaptureTimeMs",
            "Scoreable",
            "Joints"
        ):

            if field not in frame:

                raise ValueError(
                    f"第{frame_index}帧缺少{field}"
                )

        timestamp = frame["CaptureTimeMs"]

        scoreable = frame["Scoreable"]

        joints = frame["Joints"]

        if type(timestamp) is not int:

            raise ValueError(
                f"第{frame_index}帧时间戳类型错误"
            )

        if timestamp < 0:

            raise ValueError(
                f"第{frame_index}帧时间戳为负数"
            )

        if type(scoreable) is not bool:

            raise ValueError(
                f"第{frame_index}帧Scoreable类型错误"
            )

        if not isinstance(joints, list):

            raise ValueError(
                f"第{frame_index}帧Joints类型错误"
            )

        if len(joints) != EXPECTED_JOINT_COUNT:

            raise ValueError(
                f"第{frame_index}帧关节数量错误"
            )

        json_timestamps[frame_index] = timestamp

        json_scoreable[frame_index] = scoreable

        # 逐个解析关节
        for joint_index, joint in enumerate(joints):

            json_landmarks[
                frame_index,
                joint_index
            ] = read_joint(
                joint,
                frame_index,
                joint_index
            )

        # 每500帧显示一次进度
        if (frame_index + 1) % 500 == 0:

            progress = (
                (frame_index + 1)
                / frame_count
                * 100
            )

            print(
                f"检查进度："
                f"{frame_index + 1}/{frame_count}"
                f" ({progress:.1f}%)"
            )

    print(
        f"检查进度："
        f"{frame_count}/{frame_count} (100.0%)"
    )

    check_elapsed = (
        time.perf_counter() - check_start
    )

    # ========================================================
    # 第八部分：时间戳检查
    # ========================================================

    intervals = np.diff(json_timestamps)

    time_errors = np.abs(
        json_timestamps.astype(np.float64)
        - cache_timestamps.astype(np.float64)
    )

    max_time_error = float(
        time_errors.max()
    )

    # 当前视频为固定30 FPS
    expected_interval = 1000.0 / EXPECTED_FPS

    invalid_intervals = int(
        np.sum(
            np.abs(
                intervals - expected_interval
            ) > 2.0
        )
    )

    print("=" * 75)
    print("时间戳检查结果")
    print("=" * 75)

    print(
        f"首帧时间戳："
        f"{json_timestamps[0]} ms"
    )

    print(
        f"末帧时间戳："
        f"{json_timestamps[-1]} ms"
    )

    print(
        f"平均帧间隔："
        f"{intervals.mean():.3f} ms"
    )

    print(
        f"最小帧间隔："
        f"{intervals.min()} ms"
    )

    print(
        f"最大帧间隔："
        f"{intervals.max()} ms"
    )

    print(
        f"异常时间间隔数量："
        f"{invalid_intervals}"
    )

    print(
        f"与动作缓存最大时间误差："
        f"{max_time_error:.3f} ms"
    )

    # ========================================================
    # 第九部分：人工排除区间
    # ========================================================

    excluded_mask = np.zeros(
        frame_count,
        dtype=bool
    )

    for start, end in EXPECTED_EXCLUDED_RANGES:

        excluded_mask[start:end + 1] = True

    excluded_count = int(
        excluded_mask.sum()
    )

    # ========================================================
    # 第十部分：评分有效性独立计算
    # ========================================================

    # 验证源缓存中的有效关节是否合法
    cache_values_ok = (
        np.all(np.isfinite(cache_landmarks), axis=2)
        & np.all(
            cache_landmarks[:, :, :2] >= 0.0,
            axis=2
        )
        & np.all(
            cache_landmarks[:, :, :2] <= 1.0,
            axis=2
        )
        & (
            cache_landmarks[:, :, 2]
            >= CONFIDENCE_THRESHOLD
        )
        & (
            cache_landmarks[:, :, 2]
            <= 1.0
        )
    )

    source_valid = (
        cache_valid
        & cache_values_ok
    )

    # 按导出精度保留6位小数
    expected_points = np.zeros_like(
        cache_landmarks,
        dtype=np.float64
    )

    expected_points[source_valid] = np.round(
        cache_landmarks[
            source_valid
        ].astype(np.float64),
        6
    )

    cache_coverage = calculate_coverage(
        expected_points.astype(np.float32),
        source_valid
    )

    expected_scoreable = (
        (
            cache_coverage
            >= MINIMUM_COVERAGE - 1e-9
        )
        & ~excluded_mask
    )

    scoreable_mismatch = np.flatnonzero(
        expected_scoreable != json_scoreable
    )

    # 不可评分帧应完整清零
    expected_points[
        ~expected_scoreable
    ] = 0.0

    # 计算导出后的有效关节
    json_valid = (
        json_landmarks[:, :, 2]
        >= CONFIDENCE_THRESHOLD
    )

    json_coverage = calculate_coverage(
        json_landmarks.astype(np.float32),
        json_valid
    )

    actual_scoreable_count = int(
        json_scoreable.sum()
    )

    actual_invalid_count = (
        frame_count - actual_scoreable_count
    )

    print("=" * 75)
    print("标准动作评分检查结果")
    print("=" * 75)

    print(f"全部动作帧数：{frame_count}")

    print(
        f"可评分动作帧数："
        f"{actual_scoreable_count}"
    )

    print(
        f"不可评分动作帧数："
        f"{actual_invalid_count}"
    )

    print(
        f"人工排除帧数："
        f"{excluded_count}"
    )

    print(
        f"标准动作可评分率："
        f"{json_scoreable.mean() * 100:.2f}%"
    )

    print(
        f"独立计算可评分帧数："
        f"{int(expected_scoreable.sum())}"
    )

    print(
        f"评分标记不一致帧数："
        f"{len(scoreable_mismatch)}"
    )

    if len(scoreable_mismatch) > 0:

        print(
            "异常帧编号：",
            scoreable_mismatch[:20].tolist()
        )

    # ========================================================
    # 第十一部分：关节数据一致性
    # ========================================================

    coordinate_error = np.abs(
        json_landmarks[:, :, :2]
        - expected_points[:, :, :2]
    )

    confidence_error = np.abs(
        json_landmarks[:, :, 2]
        - expected_points[:, :, 2]
    )

    max_coordinate_error = float(
        coordinate_error.max()
    )

    max_confidence_error = float(
        confidence_error.max()
    )

    joint_errors = (
        np.any(
            coordinate_error > VALUE_TOLERANCE,
            axis=2
        )
        |
        (confidence_error > VALUE_TOLERANCE)
    )

    joint_error_count = int(
        joint_errors.sum()
    )

    total_joints = (
        frame_count * EXPECTED_JOINT_COUNT
    )

    valid_joint_count = int(
        json_valid.sum()
    )

    print("=" * 75)
    print("关节数据一致性检查")
    print("=" * 75)

    print(f"关节总数：{total_joints}")

    print(
        f"JSON有效关节数："
        f"{valid_joint_count}"
    )

    print(
        f"JSON无效关节数："
        f"{total_joints - valid_joint_count}"
    )

    print(
        f"最大坐标误差："
        f"{max_coordinate_error:.9f}"
    )

    print(
        f"最大置信度误差："
        f"{max_confidence_error:.9f}"
    )

    print(
        f"数据不一致关节数："
        f"{joint_error_count}"
    )

    if joint_error_count > 0:

        error_indices = np.argwhere(
            joint_errors
        )

        print("前10个异常关节：")

        for frame_id, joint_id in error_indices[:10]:

            print(
                f"帧编号：{frame_id}，"
                f"关节编号：{joint_id}"
            )

    # ========================================================
    # 第十二部分：不可评分区间统计
    # ========================================================

    segments = find_invalid_segments(
        json_scoreable
    )

    print("=" * 75)
    print("不可评分区间统计")
    print("=" * 75)

    print(
        f"不可评分区间总数：{len(segments)}"
    )

    for start, end in segments:

        count = end - start + 1

        start_ms = int(
            json_timestamps[start]
        )

        if end + 1 < frame_count:

            end_ms = int(
                json_timestamps[end + 1]
            )

        else:

            end_ms = int(
                chart["DurationMs"]
            )

        duration = (
            end_ms - start_ms
        ) / 1000.0

        print(
            f"帧编号：{start}~{end} | "
            f"时间：{format_time(start_ms)}"
            f"~{format_time(end_ms)} | "
            f"帧数：{count} | "
            f"持续：{duration:.3f}秒"
        )

    # ========================================================
    # 第十三部分：全部验收项目
    # ========================================================

    results = {

        "JSON必要字段完整性":
            not missing_fields,

        "歌曲编号":
            chart["SongId"] == EXPECTED_SONG_ID,

        "数据版本":
            chart["Version"] == 1,

        "对应视频文件名":
            chart["VideoFile"] == "dance_01.mp4",

        "动作帧数一致性": (
            chart["FrameCount"]
            == frame_count
            == video_frames
            == EXPECTED_FRAME_COUNT
        ),

        "关节数量":
            chart["JointCount"]
            == EXPECTED_JOINT_COUNT,

        "视频帧率一致性": (
            abs(chart["Fps"] - EXPECTED_FPS) < 0.01
            and abs(video_fps - EXPECTED_FPS) < 0.01
            and abs(cache_fps - EXPECTED_FPS) < 0.01
        ),

        "原始视频尺寸": (
            (
                chart["SourceWidth"],
                chart["SourceHeight"]
            )
            == (cache_width, cache_height)
            == EXPECTED_SOURCE_SIZE
        ),

        "播放视频尺寸": (
            (
                chart["VideoWidth"],
                chart["VideoHeight"]
            )
            == (video_width, video_height)
            == EXPECTED_VIDEO_SIZE
        ),

        "歌曲持续时间":
            chart["DurationMs"]
            == EXPECTED_DURATION_MS,

        "镜像状态":
            chart["Mirror"] is False,

        "首尾时间戳": (
            json_timestamps[0] == 0
            and json_timestamps[-1] == 183500
        ),

        "时间戳严格递增":
            bool(np.all(intervals > 0)),

        "时间间隔正常":
            invalid_intervals == 0,

        "动作缓存时间戳一致性":
            max_time_error <= 0.5,

        "关节位置及编号顺序一致性":
            max_coordinate_error
            <= VALUE_TOLERANCE,

        "关节置信度一致性":
            max_confidence_error
            <= VALUE_TOLERANCE,

        "关节数据合法性":
            bool(np.all(np.isfinite(json_landmarks))),

        "评分标记一致性":
            len(scoreable_mismatch) == 0,

        "可评分帧数量":
            actual_scoreable_count
            == EXPECTED_SCOREABLE_COUNT,

        "不可评分帧数量":
            actual_invalid_count
            == EXPECTED_INVALID_COUNT,

        "人工异常帧保护":
            not np.any(
                json_scoreable[excluded_mask]
            ),

        "不可评分关节清零":
            bool(
                np.all(
                    json_landmarks[~json_scoreable]
                    == 0.0
                )
            ),

        "有效评分骨骼覆盖率":
            bool(
                np.all(
                    json_coverage[json_scoreable]
                    >= MINIMUM_COVERAGE - 1e-9
                )
            )

    }

    print("=" * 75)
    print("最终完整性检查结果")
    print("=" * 75)

    passed_count = 0

    for index, (name, passed) in enumerate(
        results.items(),
        start=1
    ):

        status = "通过" if passed else "未通过"

        if passed:
            passed_count += 1

        print(
            f"{index:02d}. {name}：{status}"
        )

    print("-" * 75)

    print(f"检测项目总数：{len(results)}")

    print(f"通过项目数量：{passed_count}")

    print(
        f"未通过项目数量："
        f"{len(results) - passed_count}"
    )

    print(
        f"测试通过率："
        f"{passed_count / len(results) * 100:.2f}%"
    )

    print("-" * 75)

    print(
        f"JSON读取耗时："
        f"{load_elapsed * 1000:.3f} ms"
    )

    print(
        f"逐帧解析耗时："
        f"{check_elapsed:.3f} 秒"
    )

    print("=" * 75)

    if passed_count == len(results):

        print("全部标准动作JSON完整性检查通过")

        print("可以进入游戏资源整理及Unity联调阶段")

    else:

        print("存在标准动作数据异常，请检查")

        raise SystemExit(1)

    print("=" * 75)


# ============================================================
# 程序入口
# ============================================================

if __name__ == "__main__":
    main()