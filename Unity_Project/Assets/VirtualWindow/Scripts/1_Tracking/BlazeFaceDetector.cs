using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.InferenceEngine;
using UnityEngine;

namespace VirtualWindow
{
    /// <summary>A detected face. All positions are in image pixels, y pointing DOWN.</summary>
    public struct FaceDetection
    {
        public float score;
        public Rect box;
        public Vector2 rightEye, leftEye, nose, mouth, rightEar, leftEar; // the PERSON's right/left

        public Vector2 EyeCentre => (rightEye + leftEye) * 0.5f;
        public float EyeDistance => Vector2.Distance(rightEye, leftEye);
    }

    /// <summary>
    /// Finds a face with the pre-trained BlazeFace network (Google, Apache 2.0).
    /// The network only turns 128x128 pixels into numbers. Everything around it is our code:
    /// cropping and shrinking the picture, decoding the 896 anchor answers, and merging
    /// overlapping answers into one stable face.
    /// </summary>
    public class BlazeFaceDetector : IDisposable
    {
        public const int InputSize = 128;
        const int AnchorCount = 896;
        const int ValuesPerAnchor = 16;   // box x,y,w,h + 6 key points (x,y)
        const float MergeScore = 0.5f;    // answers that may help to average the position
        // The best answer must reach this score. In our first live test real faces scored about 0.69
        // or more, while hands covering the face scored mostly 0.50 to 0.68 and were accepted wrongly.
        const float MinScore = 0.68f;
        const float SameFaceOverlap = 0.3f;

        readonly Worker worker;
        readonly Tensor<float> input;
        readonly float[] inputData = new float[InputSize * InputSize * 3];
        readonly Vector2[] anchors;
        readonly List<int> candidates = new List<int>(64);
        readonly float[] scores = new float[AnchorCount];

        public BlazeFaceDetector(ModelAsset model, TextAsset anchorsCsv)
        {
            worker = new Worker(ModelLoader.Load(model), BackendType.CPU);
            input = new Tensor<float>(new TensorShape(1, InputSize, InputSize, 3));
            anchors = ParseAnchors(anchorsCsv.text);
        }

        static Vector2[] ParseAnchors(string csv)
        {
            var list = new List<Vector2>(AnchorCount);
            foreach (string line in csv.Split('\n'))
            {
                string[] v = line.Trim().Split(',');
                if (v.Length < 2) continue;
                list.Add(new Vector2(float.Parse(v[0], CultureInfo.InvariantCulture),
                                     float.Parse(v[1], CultureInfo.InvariantCulture)));
            }
            if (list.Count != AnchorCount) throw new Exception($"Expected {AnchorCount} anchors, got {list.Count}");
            return list.ToArray();
        }

        /// <summary>
        /// Looks for a face inside a square region of the picture.
        /// region.x, region.y = top-left corner in pixels (y down), region.width = side length.
        /// </summary>
        public bool Detect(CameraFrame frame, Rect region, out FaceDetection face)
        {
            face = default;
            FillInput(frame, region);
            input.Upload(inputData);
            worker.Schedule(input);

            var a = worker.PeekOutput(0) as Tensor<float>;
            var b = worker.PeekOutput(1) as Tensor<float>;
            // One output holds positions (16 values per anchor), the other one holds scores.
            float[] first = a.DownloadToArray();
            float[] second = b.DownloadToArray();
            float[] boxes = first.Length == AnchorCount * ValuesPerAnchor ? first : second;
            float[] rawScores = first.Length == AnchorCount * ValuesPerAnchor ? second : first;
            return Decode(boxes, rawScores, region, out face);
        }

        /// <summary>Copies the square region into the 128x128 network input, values from -1 to 1.</summary>
        void FillInput(CameraFrame f, Rect region)
        {
            float step = region.width / InputSize;
            // When shrinking, average several samples per output pixel to avoid flicker (aliasing).
            // One bilinear sample already covers two pixels, so step / 2 samples per direction are enough.
            int n = Mathf.Clamp(Mathf.CeilToInt(step / 2f), 1, 4);
            float weight = 1f / (n * n * 127.5f);
            int o = 0;
            for (int y = 0; y < InputSize; y++)
            {
                for (int x = 0; x < InputSize; x++)
                {
                    float r = 0, g = 0, b = 0;
                    for (int sy = 0; sy < n; sy++)
                    {
                        float py = region.y + (y + (sy + 0.5f) / n) * step - 0.5f;
                        for (int sx = 0; sx < n; sx++)
                        {
                            float px = region.x + (x + (sx + 0.5f) / n) * step - 0.5f;
                            AddBilinear(f, px, py, ref r, ref g, ref b);
                        }
                    }
                    inputData[o++] = r * weight - 1f;
                    inputData[o++] = g * weight - 1f;
                    inputData[o++] = b * weight - 1f;
                }
            }
        }

        static void AddBilinear(CameraFrame f, float x, float y, ref float r, ref float g, ref float b)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            if (x0 < 0 || y0 < 0 || x0 >= f.width - 1 || y0 >= f.height - 1) return; // outside = black
            float fx = x - x0, fy = y - y0;
            int row0 = (f.height - 1 - y0) * f.width + x0;
            int row1 = row0 - f.width;
            Color32 a = f.pixels[row0], c = f.pixels[row0 + 1], d = f.pixels[row1], e = f.pixels[row1 + 1];
            float wa = (1 - fx) * (1 - fy), wc = fx * (1 - fy), wd = (1 - fx) * fy, we = fx * fy;
            r += a.r * wa + c.r * wc + d.r * wd + e.r * we;
            g += a.g * wa + c.g * wc + d.g * wd + e.g * we;
            b += a.b * wa + c.b * wc + d.b * wd + e.b * we;
        }

        bool Decode(float[] raw, float[] rawScores, Rect region, out FaceDetection face)
        {
            face = default;
            candidates.Clear();
            int best = -1;
            float bestValue = 0;
            for (int i = 0; i < AnchorCount; i++)
            {
                // The sigmoid function turns the raw answer into a probability between 0 and 1.
                float s = 1f / (1f + Mathf.Exp(-Mathf.Clamp(rawScores[i], -80f, 80f)));
                scores[i] = s;
                if (s < MergeScore) continue;
                candidates.Add(i);
                float value = s * raw[i * ValuesPerAnchor + 2];  // prefer big (= close) and certain faces
                if (value > bestValue) { bestValue = value; best = i; }
            }
            if (best < 0 || scores[best] < MinScore) return false;

            // Weighted non-maximum suppression: several anchors usually see the same face.
            // Averaging them (weighted by score) is steadier than keeping only the best one.
            Rect bestBox = BoxOf(raw, best);
            var sum = new float[ValuesPerAnchor];
            float total = 0;
            foreach (int i in candidates)
            {
                if (Overlap(bestBox, BoxOf(raw, i)) < SameFaceOverlap) continue;
                float w = scores[i];
                total += w;
                int k = i * ValuesPerAnchor;
                sum[0] += w * (raw[k] / InputSize + anchors[i].x);
                sum[1] += w * (raw[k + 1] / InputSize + anchors[i].y);
                sum[2] += w * raw[k + 2] / InputSize;
                sum[3] += w * raw[k + 3] / InputSize;
                for (int p = 4; p < ValuesPerAnchor; p += 2)
                {
                    sum[p] += w * (raw[k + p] / InputSize + anchors[i].x);
                    sum[p + 1] += w * (raw[k + p + 1] / InputSize + anchors[i].y);
                }
            }
            for (int p = 0; p < ValuesPerAnchor; p++) sum[p] /= total;

            // Convert from "fraction of the region" to pixels of the full camera picture.
            Vector2 Px(int p) => new Vector2(region.x + sum[p] * region.width, region.y + sum[p + 1] * region.width);
            Vector2 size = new Vector2(sum[2], sum[3]) * region.width;
            face.score = scores[best];
            face.box = new Rect(Px(0) - size * 0.5f, size);
            face.rightEye = Px(4);
            face.leftEye = Px(6);
            face.nose = Px(8);
            face.mouth = Px(10);
            face.rightEar = Px(12);
            face.leftEar = Px(14);
            // Shape check: on a real face the eyes are about 0.3 to 0.5 face widths apart.
            float ratio = face.EyeDistance / Mathf.Max(face.box.width, 1f);
            return ratio > 0.25f && ratio < 0.55f;
        }

        Rect BoxOf(float[] raw, int i)
        {
            int k = i * ValuesPerAnchor;
            float w = raw[k + 2] / InputSize, h = raw[k + 3] / InputSize;
            return new Rect(raw[k] / InputSize + anchors[i].x - w / 2, raw[k + 1] / InputSize + anchors[i].y - h / 2, w, h);
        }

        /// <summary>Intersection over union: 0 = separate boxes, 1 = identical boxes.</summary>
        public static float Overlap(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            if (w <= 0 || h <= 0) return 0;
            float inter = w * h;
            return inter / (a.width * a.height + b.width * b.height - inter);
        }

        public void Dispose()
        {
            input.Dispose();
            worker.Dispose();
        }
    }
}
