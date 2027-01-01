using UnityEngine;

namespace ZapFlow.View;

/// <summary>見た目と速さを確かめる試作。中継ノードの構造体を光の筋が抜け、芯が順に灯る。</summary>
public sealed class FlowSculpture : MonoBehaviour
{
    const float Period = 5f;
    static readonly int Head = Shader.PropertyToID("_Head"), Tint = Shader.PropertyToID("_Color");

    [SerializeField] Renderer[] streaks = null!;
    [SerializeField] Renderer[] cores = null!;
    [SerializeField, ColorUsage(false, true)] Color coreColor = Color.white;

    readonly float[] light = new float[8];
    MaterialPropertyBlock block = null!;

    void Awake() => block = new();

    void Update()
    {
        var time = Time.time % Period;
        for (var i = 0; i < streaks.Length; i++)
        {
            streaks[i].GetPropertyBlock(block);
            block.SetFloat(Head, Ease((time - .4f - i * .7f) / .7f) * 1.2f);
            streaks[i].SetPropertyBlock(block);
        }
        for (var i = 0; i < cores.Length; i++)
        {
            var goal = time > .4f + (i + 1) * .7f - .1f && time < Period - .5f ? 1f : 0f;
            light[i] += (goal - light[i]) * (1 - Mathf.Exp(-Time.deltaTime * 5));
            cores[i].GetPropertyBlock(block);
            block.SetColor(Tint, coreColor * (.04f + light[i]));
            cores[i].SetPropertyBlock(block);
        }
        transform.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * .25f) * 9, 0);
    }

    static float Ease(float x) { x = Mathf.Clamp01(x); return x < .5f ? 4 * x * x * x : 1 - Mathf.Pow(-2 * x + 2, 3) / 2; }
}
