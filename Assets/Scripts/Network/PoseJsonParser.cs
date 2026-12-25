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
                JToken timestamp = root["timestamp_ms"];
                JArray points = root["points"] as JArray;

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
                    JArray point = points[i] as JArray;

                    if (point == null || point.Count != 3)
                    {
                        return false;
                    }

                    float x = point[0].Value<float>();
                    float y = point[1].Value<float>();
                    float confidence = point[2].Value<float>();

                    if (!IsFinite(x) || !IsFinite(y) || !IsFinite(confidence))
                    {
                        return false;
                    }

                    parsed.SetJoint((JointId)i, new Vector2(x, y), confidence);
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

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
