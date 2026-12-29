using System;
using System.Collections.Generic;
using System.IO;
using Dance.Contracts;
using Dance.Input;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Dance.Gameplay.Songs
{
    public static class PoseChartLoader
    {
        // TODO: B01 与 A 确认最终谱面是 JSON 还是 NPZ，并保存一份真实样例及字段说明。
        // TODO: B01 明确 CaptureTimeMs 单位、12 关节顺序、归一化坐标、Y 轴方向和镜像约定。
        public static IReadOnlyList<PoseFrame> Load(string chartPath)
        {
            return Load(chartPath, out _);
        }

        public static IReadOnlyList<PoseFrame> Load(string chartPath, out float aspect)
        {
            if (string.IsNullOrWhiteSpace(chartPath))
            {
                throw new ArgumentException("A chart path is required.", nameof(chartPath));
            }

            if (!File.Exists(chartPath))
            {
                throw new FileNotFoundException("The pose chart was not found.", chartPath);
            }

            return FromJson(File.ReadAllText(chartPath), out aspect);
        }

        public static IReadOnlyList<PoseFrame> FromJson(string json)
        {
            return FromJson(json, out _);
        }

        public static IReadOnlyList<PoseFrame> FromJson(string json, out float aspect)
        {
            aspect = 1.0f;

            if (string.IsNullOrWhiteSpace(json))
            {
                throw new InvalidDataException("The pose chart is empty.");
            }

            try
            {
                JObject root = JObject.Parse(json);
                aspect = ReadAspectRatio(root);
                JArray frameTokens = root["Frames"] as JArray;

                if (frameTokens == null)
                {
                    throw new InvalidDataException("The pose chart requires a Frames array.");
                }

                if (frameTokens.Count == 0)
                {
                    throw new InvalidDataException("The pose chart contains no frames.");
                }

                List<PoseFrame> frames = new List<PoseFrame>(frameTokens.Count);
                double previousCaptureTimeMs = -1.0;

                for (int i = 0; i < frameTokens.Count; i++)
                {
                    PoseFrame frame = ParseFrame(frameTokens[i], i);

                    if (frame.CaptureTimeMs < 0.0)
                    {
                        throw new InvalidDataException($"Frame {i} has a negative capture time.");
                    }

                    if (i > 0 && frame.CaptureTimeMs <= previousCaptureTimeMs)
                    {
                        throw new InvalidDataException(
                            "Frame capture times must be strictly increasing.");
                    }

                    ValidateJoints(frame, i);
                    previousCaptureTimeMs = frame.CaptureTimeMs;
                    frames.Add(frame);
                }

                return frames.AsReadOnly();
            }
            catch (InvalidDataException)
            {
                throw;
            }
            catch (Exception exception) when (IsJsonException(exception))
            {
                throw new InvalidDataException("The pose chart JSON is invalid.", exception);
            }
        }

        private static float ReadAspectRatio(JObject root)
        {
            JToken widthToken = root["VideoWidth"];
            JToken heightToken = root["VideoHeight"];

            if (widthToken == null && heightToken == null)
                return 1.0f;
            if (widthToken == null || heightToken == null)
                throw new InvalidDataException("VideoWidth and VideoHeight must be provided together.");

            float width = widthToken.Value<float>();
            float height = heightToken.Value<float>();

            if (!IsFinite(width) || !IsFinite(height) || width <= 0.0f || height <= 0.0f)
                throw new InvalidDataException("The chart video dimensions must be positive numbers.");

            return width / height;
        }

        private static PoseFrame ParseFrame(JToken token, int index)
        {
            if (!PoseJsonParser.TryParse(token.ToString(Formatting.None), out PoseFrame frame))
            {
                throw new InvalidDataException(
                    $"Frame {index} requires CaptureTimeMs and {PoseFrame.JointCount} valid Joints.");
            }

            return frame;
        }

        private static void ValidateJoints(PoseFrame frame, int frameIndex)
        {
            for (int i = 0; i < PoseFrame.JointCount; i++)
            {
                PoseJoint joint = frame.Joints[i];

                if (!IsFinite(joint.Position.x) || !IsFinite(joint.Position.y) ||
                    joint.Position.x < 0.0f || joint.Position.x > 1.0f ||
                    joint.Position.y < 0.0f || joint.Position.y > 1.0f)
                {
                    throw new InvalidDataException(
                        $"Frame {frameIndex}, joint {i} has a non-normalized position.");
                }

                if (!IsFinite(joint.Confidence) ||
                    joint.Confidence < 0.0f || joint.Confidence > 1.0f)
                {
                    throw new InvalidDataException(
                        $"Frame {frameIndex}, joint {i} has an invalid confidence.");
                }
            }
        }

        private static bool IsJsonException(Exception exception)
        {
            return exception is JsonException ||
                exception is ArgumentException ||
                exception is FormatException ||
                exception is OverflowException ||
                exception is InvalidCastException;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
