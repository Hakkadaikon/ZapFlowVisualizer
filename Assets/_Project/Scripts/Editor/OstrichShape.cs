using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ZapFlow.Editor;

/// <summary>ダチョウの形を、曲線から白黒の絵にする。座標は左上が原点の 1024×1024。</summary>
static class OstrichShape
{
    const int Size = 512, Fine = 2;

    /// <summary>胴と首。最初の2つが始点、あとは3次ベジェ曲線の6つずつ。</summary>
    static readonly float[] Body =
    {
        602, 470, 604, 560, 530, 612, 436, 608, 350, 606, 282, 580, 232, 520, 206, 498, 176, 486, 140, 486, 160, 470, 176, 462, 192, 458,
        168, 446, 146, 440, 118, 442, 144, 422, 172, 414, 204, 416, 186, 402, 168, 394, 146, 390, 196, 368, 240, 374, 282, 372,
        350, 332, 450, 326, 520, 366, 566, 348, 580, 286, 568, 226, 558, 168, 572, 118, 614, 104, 642, 95, 664, 106, 676, 122,
        702, 128, 726, 138, 740, 149, 716, 157, 692, 159, 668, 156, 636, 162, 612, 176, 610, 212, 608, 288, 642, 378, 602, 470,
    };

    /// <summary>脚。最初の2つが始点、あとは2次ベジェ曲線の4つずつ。</summary>
    static readonly float[][] Legs =
    {
        new float[] { 372, 580, 376, 690, 392, 752, 388, 840, 372, 926, 362, 940, 352, 946, 392, 952, 440, 944, 424, 926, 394, 922, 408, 840, 414, 750, 424, 690, 470, 580 },
        new float[] { 462, 575, 520, 660, 548, 724, 520, 800, 478, 872, 468, 884, 458, 892, 498, 906, 542, 898, 528, 878, 500, 872, 546, 800, 572, 722, 566, 660, 556, 540 },
    };

    public static Texture2D Create(string path)
    {
        var coverage = new float[Size * Size];
        var outlines = Legs.Select(x => Outline(x, 2)).Prepend(Outline(Body, 3)).ToArray();
        for (var row = 0; row < Size * Fine; row++)
        {
            var filled = new bool[Size * Fine];
            foreach (var outline in outlines) Fill(outline, (row + .5f) * 1024 / (Size * Fine), filled);
            for (var x = 0; x < filled.Length; x++)
                if (filled[x]) coverage[(Size - 1 - row / Fine) * Size + x / Fine] += 1f / (Fine * Fine);
        }
        var texture = new Texture2D(Size, Size, TextureFormat.R8, true, true) { name = "Ostrich", wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels(coverage.Select(x => new Color(x, 0, 0)).ToArray());
        texture.Apply(true, true);
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(texture, path);
        return texture;
    }

    /// <summary>横1行のうち、輪郭の内側にある点を塗る。</summary>
    static void Fill(List<Vector2> outline, float y, bool[] filled)
    {
        List<float> crossings = new();
        for (var i = 0; i < outline.Count; i++)
        {
            Vector2 a = outline[i], b = outline[(i + 1) % outline.Count];
            if (a.y <= y != b.y <= y) crossings.Add(Mathf.Lerp(a.x, b.x, (y - a.y) / (b.y - a.y)));
        }
        crossings.Sort();
        var scale = filled.Length / 1024f;
        for (var i = 0; i + 1 < crossings.Count; i += 2)
            for (var x = Mathf.CeilToInt(crossings[i] * scale - .5f); x < crossings[i + 1] * scale - .5f; x++) filled[x] = true;
    }

    static List<Vector2> Outline(float[] v, int degree)
    {
        List<Vector2> points = new();
        var from = new Vector2(v[0], v[1]);
        for (var i = 2; i < v.Length; i += degree * 2)
        {
            var control = Enumerable.Range(0, degree).Select(k => new Vector2(v[i + k * 2], v[i + k * 2 + 1])).Prepend(from).ToArray();
            for (var step = 0; step < 24; step++)
            {
                var level = control;
                while (level.Length > 1) level = level.Zip(level.Skip(1), (a, b) => Vector2.Lerp(a, b, step / 24f)).ToArray();
                points.Add(level[0]);
            }
            from = control[degree];
        }
        return points;
    }
}
