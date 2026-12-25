using Dance.Contracts;
using Dance.Input;
using NUnit.Framework;

namespace Dance.Tests
{
    public sealed class PoseJsonParserTests
    {
        [Test]
        public void TryParse_VisionPacket_ReadsTimestampAndAllJoints()
        {
            bool parsed = PoseJsonParser.TryParse(CreatePacket(), out PoseFrame frame);

            Assert.That(parsed, Is.True);
            Assert.That(frame.CaptureTimeMs, Is.EqualTo(1234.0));
            Assert.That(frame.Joints.Length, Is.EqualTo(PoseFrame.JointCount));

            for (int i = 0; i < PoseFrame.JointCount; i++)
            {
                PoseJoint joint = frame.Joints[i];
                Assert.That(joint.Position.x, Is.EqualTo(i / 100.0f).Within(0.0001f));
                Assert.That(joint.Position.y, Is.EqualTo(0.5f));
                Assert.That(joint.Confidence, Is.EqualTo(0.9f));
            }
        }

        [Test]
        public void TryParse_LegacyArrayPacket_ReadsTimestampAndAllJoints()
        {
            bool parsed = PoseJsonParser.TryParse(CreateLegacyPacket(), out PoseFrame frame);

            Assert.That(parsed, Is.True);
            Assert.That(frame.CaptureTimeMs, Is.EqualTo(1234.0));
            Assert.That(frame.GetJoint(JointId.RightAnkle).Position.x, Is.EqualTo(0.11f).Within(0.0001f));
            Assert.That(frame.GetJoint(JointId.RightAnkle).Confidence, Is.EqualTo(0.9f));
        }

        [Test]
        public void TryParse_WrongJointCount_ReturnsFalse()
        {
            const string json = "{\"timestamp_ms\":1234,\"points\":[[0.1,0.2,0.9]]}";

            bool parsed = PoseJsonParser.TryParse(json, out PoseFrame frame);

            Assert.That(parsed, Is.False);
            Assert.That(frame, Is.Null);
        }

        [Test]
        public void TryParse_MalformedJson_ReturnsFalse()
        {
            bool parsed = PoseJsonParser.TryParse("{broken", out PoseFrame frame);

            Assert.That(parsed, Is.False);
            Assert.That(frame, Is.Null);
        }

        public static string CreatePacket()
        {
            const string joints =
                "{\"Position\":{\"x\":0.00,\"y\":0.5},\"Confidence\":0.9}," +
                "{\"Position\":{\"x\":0.01,\"y\":0.5},\"Confidence\":0.9}," +
                "{\"Position\":{\"x\":0.02,\"y\":0.5},\"Confidence\":0.9}," +
                "{\"Position\":{\"x\":0.03,\"y\":0.5},\"Confidence\":0.9}," +
                "{\"Position\":{\"x\":0.04,\"y\":0.5},\"Confidence\":0.9}," +
                "{\"Position\":{\"x\":0.05,\"y\":0.5},\"Confidence\":0.9}," +
                "{\"Position\":{\"x\":0.06,\"y\":0.5},\"Confidence\":0.9}," +
                "{\"Position\":{\"x\":0.07,\"y\":0.5},\"Confidence\":0.9}," +
                "{\"Position\":{\"x\":0.08,\"y\":0.5},\"Confidence\":0.9}," +
                "{\"Position\":{\"x\":0.09,\"y\":0.5},\"Confidence\":0.9}," +
                "{\"Position\":{\"x\":0.10,\"y\":0.5},\"Confidence\":0.9}," +
                "{\"Position\":{\"x\":0.11,\"y\":0.5},\"Confidence\":0.9}";

            return "{\"CaptureTimeMs\":1234,\"Joints\":[" + joints + "]}";
        }

        private static string CreateLegacyPacket()
        {
            const string points =
                "[0.00,0.5,0.9],[0.01,0.5,0.9]," +
                "[0.02,0.5,0.9],[0.03,0.5,0.9]," +
                "[0.04,0.5,0.9],[0.05,0.5,0.9]," +
                "[0.06,0.5,0.9],[0.07,0.5,0.9]," +
                "[0.08,0.5,0.9],[0.09,0.5,0.9]," +
                "[0.10,0.5,0.9],[0.11,0.5,0.9]";

            return "{\"timestamp_ms\":1234,\"points\":[" + points + "]}";
        }
    }
}
