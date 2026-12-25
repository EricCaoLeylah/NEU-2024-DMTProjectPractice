using System;
using Dance.Contracts;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Dance.Input
{
    public static class PoseJsonParser
    {
        public static bool TryParse(string json, out PoseFrame frame)
        {
            frame = null;

            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            try
            {
                JObject root = JObject.Parse(json);
                JToken timestamp = root["CaptureTimeMs"] ?? root["timestamp_ms"];
                JArray points = root["Joints"] as JArray ?? root["points"] as JArray;

                if (timestamp == null || points == null || points.Count != PoseFrame.JointCount)
                {
                    return false;
                }

                double captureTimeMs = timestamp.Value<double>();

                if (!IsFinite(captureTimeMs))
                {
                    return false;
                }

                PoseFrame parsed = new PoseFrame(captureTimeMs);

                for (int i = 0; i < PoseFrame.JointCount; i++)
                {
                    if (!TryReadJoint(points[i], out PoseJoint joint))
                    {
                        return false;
                    }

                    parsed.SetJoint((JointId)i, joint.Position, joint.Confidence);
                }

                frame = parsed;
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (OverflowException)
            {
                return false;
            }
            catch (FormatException)
            {
                return false;
            }
            catch (InvalidCastException)
            {
                return false;
            }
        }

        private static bool TryReadJoint(JToken token, out PoseJoint joint)
        {
            joint = default;

            if (token is JArray point)
            {
                return point.Count == 3 &&
                    TryCreateJoint(point[0], point[1], point[2], out joint);
            }

            if (token is JObject jointObject &&
                jointObject["Position"] is JObject position)
            {
                return TryCreateJoint(
                    position["x"],
                    position["y"],
                    jointObject["Confidence"],
                    out joint);
            }

            return false;
        }

        private static bool TryCreateJoint(
            JToken xToken,
            JToken yToken,
            JToken confidenceToken,
            out PoseJoint joint)
        {
            joint = default;

            if (xToken == null || yToken == null || confidenceToken == null)
            {
                return false;
            }

            float x = xToken.Value<float>();
            float y = yToken.Value<float>();
            float confidence = confidenceToken.Value<float>();

            if (!IsFinite(x) || !IsFinite(y) || !IsFinite(confidence))
            {
                return false;
            }

            joint = new PoseJoint(new Vector2(x, y), confidence);
            return true;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
