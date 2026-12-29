using UnityEngine;

namespace JustDanceLab.NeonDemo
{
    /// <summary>
    /// 一条关键帧对应的“领舞小人”：圆头 + 粗圆角的躯干和四肢。
    /// 它不是实时跟踪骨架；输入的姿态会以髋部中点为原点、以肩髋躯干长度定比例并竖直摆正。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CoachCueIconView : MonoBehaviour
    {
        [Header("由搭建脚本自动绑定")]
        public LineRenderer[] bones = new LineRenderer[12];
        [Tooltip("小人脚下的同色短下划线；是图标的子物体，所以会跟着小人一起移动、放大、隐藏。")]
        public LineRenderer underline;
        public MeshRenderer headRenderer;
        public MeshFilter torsoFillFilter;
        public MeshRenderer torsoFillRenderer;

        [Header("图标标准化尺寸（世界单位，1 单位 = 100 像素）")]
        [Min(0.05f)] public float canonicalTorsoLength = 0.60f;
        [Min(0.01f)] public float headRadius = 0.13f;
        [Min(0f)] public float neckGap = 0.028f;

        [Header("磨砂玻璃胸腹填充")]
        [Range(0.05f, 1f)] public float torsoFillOpacity = 1.0f;

        [Header("二维深度遮挡（可选，不需要改 3D 模型）")]
        [Tooltip("关节点 depth 相对躯干平均深度的差值超过这个阈值，就判定肢体在躯干后或前。旧数据全部为0时全部按普通前层绘制。")]
        [Min(0f)] public float depthTolerance = 0.08f;

        // 与 NeonSkeletonView 相同：12 个点连成肩带、左右躯干、髋带和八段肢体。
        static readonly int[] A = { 0, 0, 1, 6, 0, 1, 2, 3, 6, 7, 8, 9 };
        static readonly int[] B = { 1, 6, 7, 7, 2, 3, 4, 5, 8, 9, 10, 11 };
        static readonly int ColorId = Shader.PropertyToID("_NeonColor");

        readonly Vector2[] localPoints = new Vector2[12];
        readonly float[] localDepths = new float[12];
        readonly Vector3[] torsoVertices = new Vector3[4];
        static readonly Vector2[] TorsoUv =
        {
            new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(1f, 0f), new Vector2(0f, 0f)
        };
        MaterialPropertyBlock block;
        Mesh torsoMesh;
        int renderBaseOrder;

        /// <summary>
        /// 把归一化原始关节（左上原点、y 向下）转换为图标局部坐标并写入渲染器。
        /// 返回 false 表示该帧不可用（点数不足或躯干长度为 0）。
        /// </summary>
        public bool SetPose(Joint[] raw, float sourceAspect)
        {
            if (raw == null || raw.Length < 12) return false;

            float aspect = Mathf.Max(0.05f, sourceAspect);

            // 先消除宽高比影响：以图像宽度为同一尺度，再计算肩、髋中点。
            Vector2 ls = Iso(raw[0], aspect), rs = Iso(raw[1], aspect);
            Vector2 lh = Iso(raw[6], aspect), rh = Iso(raw[7], aspect);
            Vector2 shoulderCenter = (ls + rs) * 0.5f;
            Vector2 hipCenter = (lh + rh) * 0.5f;

            // 原始 y 向下；转到“y 向上”的向量，再把髋→肩方向作为图标的上方向。
            Vector2 upVector = new Vector2(
                shoulderCenter.x - hipCenter.x,
                -(shoulderCenter.y - hipCenter.y));
            float torso = upVector.magnitude;
            if (torso < 0.0001f) return false;

            Vector2 up = upVector / torso;
            Vector2 right = new Vector2(up.y, -up.x);
            float scale = canonicalTorsoLength / torso;

            for (int i = 0; i < 12; i++)
            {
                Vector2 p = Iso(raw[i], aspect) - hipCenter;
                Vector2 q = new Vector2(p.x * scale, -p.y * scale);
                float x = Vector2.Dot(q, right);
                float y = Vector2.Dot(q, up);
                localPoints[i] = new Vector2(x, y);
                localDepths[i] = raw[i].depth;
            }

            int count = Mathf.Min(bones.Length, A.Length);
            for (int b = 0; b < count; b++)
            {
                LineRenderer line = bones[b];
                if (line == null) continue;
                line.enabled = true;
                line.SetPosition(0, localPoints[A[b]]);
                line.SetPosition(1, localPoints[B[b]]);
            }

            if (headRenderer != null)
            {
                Vector2 shoulderMid = (localPoints[0] + localPoints[1]) * 0.5f;
                Vector2 headCenter = shoulderMid + Vector2.up * (headRadius + neckGap);
                headRenderer.transform.localPosition = new Vector3(headCenter.x, headCenter.y, 0f);
                headRenderer.transform.localScale = Vector3.one * (headRadius * 2f);
                headRenderer.enabled = true;
            }

            UpdateTorsoFill();
            ApplyRenderOrders();
            return true;
        }

        void UpdateTorsoFill()
        {
            if (torsoFillRenderer == null) return;
            EnsureTorsoMesh();

            // 填充区域就是肩带、左右躯干、髋带围成的四边形：左肩 → 右肩 → 右髋 → 左髋。
            torsoVertices[0] = localPoints[0];
            torsoVertices[1] = localPoints[1];
            torsoVertices[2] = localPoints[7];
            torsoVertices[3] = localPoints[6];
            torsoMesh.SetVertices(torsoVertices);
            torsoMesh.RecalculateBounds();
            torsoFillRenderer.enabled = true;
        }

        void EnsureTorsoMesh()
        {
            if (torsoMesh != null) return;
            torsoMesh = new Mesh();
            torsoMesh.name = "CoachTorsoFill";
            torsoMesh.MarkDynamic();
            torsoMesh.SetVertices(torsoVertices);
            torsoMesh.SetUVs(0, TorsoUv);
            torsoMesh.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
            // 左上、右上、右下、左下 → 两个三角形，完整覆盖胸腹。
            torsoMesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            if (torsoFillFilter != null) torsoFillFilter.sharedMesh = torsoMesh;
        }

        /// <summary>给这个小人上色；所有笔画和圆头使用同一个颜色和透明度。</summary>
        public void SetColor(Color color, float gain, float alpha = 1f)
        {
            if (block == null) block = new MaterialPropertyBlock();
            Color hdr = new Color(
                color.r * gain,
                color.g * gain,
                color.b * gain,
                Mathf.Clamp01(color.a * alpha));

            for (int i = 0; i < bones.Length; i++)
            {
                LineRenderer line = bones[i];
                if (line == null) continue;
                line.GetPropertyBlock(block);
                block.SetColor(ColorId, hdr);
                line.SetPropertyBlock(block);
            }

            if (underline != null)
            {
                underline.GetPropertyBlock(block);
                block.SetColor(ColorId, hdr);
                underline.SetPropertyBlock(block);
            }

            if (headRenderer != null)
            {
                headRenderer.GetPropertyBlock(block);
                block.SetColor(ColorId, hdr);
                headRenderer.SetPropertyBlock(block);
            }

            if (torsoFillRenderer != null)
            {
                // 胸腹是实心磨砂色块：与外层同一染色和完全不透明度，仅靠表面颗粒与高光体现质感。
                Color fill = new Color(
                    color.r * gain,
                    color.g * gain,
                    color.b * gain,
                    Mathf.Clamp01(color.a * alpha * torsoFillOpacity));
                torsoFillRenderer.GetPropertyBlock(block);
                block.SetColor(ColorId, fill);
                torsoFillRenderer.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// 让正在放大/即将消失的那一个领舞小人盖在相邻小人上方，避免它的手臂、腿被旁边的小人遮住。
        /// 普通小人恢复为 0。只改渲染排序，不动姿态、世界位置或缩放。
        /// </summary>
        public void SetRenderOrder(int order)
        {
            renderBaseOrder = order;
            ApplyRenderOrders();
        }

        /// <summary>
        /// 2D 前后遮挡：层内顺序为 下划线(0) → 后方肢体(1) → 躯干填充(3) → 头(4) → 躯干轮廓(5) → 前方肢体(6~9)。
        /// 每根肢体用两端 depth 的平均值与躯干平均 depth 比较；肘/腕都在身后时整段手臂会被躯干填色遮住。
        /// 所有偏移都小于 10，因此 CoachCueStrip 传入的 0/10 高亮分组不会互相覆盖。
        /// </summary>
        void ApplyRenderOrders()
        {
            if (underline != null) underline.sortingOrder = renderBaseOrder;
            if (torsoFillRenderer != null) torsoFillRenderer.sortingOrder = renderBaseOrder + 3;
            if (headRenderer != null) headRenderer.sortingOrder = renderBaseOrder + 4;

            float torsoDepth = (localDepths[0] + localDepths[1] + localDepths[6] + localDepths[7]) * 0.25f;
            int count = Mathf.Min(bones.Length, A.Length);
            for (int b = 0; b < count; b++)
            {
                LineRenderer line = bones[b];
                if (line == null) continue;
                int offset = 5; // 肩带/左右躯干/髋带：轮廓永远盖在躯干填充上，保证身体边界清楚。
                if (b >= 4)
                {
                    float boneDepth = (localDepths[A[b]] + localDepths[B[b]]) * 0.5f;
                    float relative = boneDepth - torsoDepth;
                    if (relative < -depthTolerance)
                    {
                        offset = 1; // 在躯干后：会被填充挡住，露在身体外面的部分仍可见。
                    }
                    else if (relative > depthTolerance)
                    {
                        float t = Mathf.Clamp01((relative - depthTolerance) / Mathf.Max(0.0001f, 1f - depthTolerance));
                        offset = 6 + Mathf.Min(3, Mathf.FloorToInt(t * 4f)); // 在躯干前：越靠前层数越高。
                    }
                    else
                    {
                        offset = 6; // 没有深度数据或深度接近零：沿用原来的前层外观。
                    }
                }
                line.sortingOrder = renderBaseOrder + offset;
            }
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        static Vector2 Iso(Joint j, float aspect)
        {
            return new Vector2(j.x * aspect, j.y);
        }

        void OnDestroy()
        {
            if (torsoMesh != null) Destroy(torsoMesh);
        }
    }
}
