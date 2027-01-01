using System;
using Cysharp.Text;
using Cysharp.Threading.Tasks;
using ObservableCollections;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using ZapFlow.Application;
using ZapFlow.Domain;
using ZapFlow.ViewModel;

namespace ZapFlow.View;

/// <summary>起動の確認の画面。判定は ViewModel が決め、ここでは見せるだけ。</summary>
public sealed class StartupView : MonoBehaviour
{
    [SerializeField] TMP_Text subtitle = null!, heading = null!, list = null!, frame = null!, caption = null!, notice = null!;
    [SerializeField] Button copy = null!, language = null!;

    readonly float[] times = new float[120];
    int count;
    StartupViewModel vm = null!;
    ILocalizer localizer = null!;

    [Inject]
    public void Construct(StartupViewModel vm, ILocalizer localizer)
    {
        this.vm = vm;
        this.localizer = localizer;
    }

    void Start()
    {
        vm.Rows.ObserveChanged().Subscribe(_ => Draw()).AddTo(this);
        vm.Notice.Subscribe(_ => Draw()).AddTo(this);
        Observable.FromEvent(h => localizer.Changed += h, h => localizer.Changed -= h).Subscribe(_ => Draw()).AddTo(this);
        copy.OnClickAsObservable().Subscribe(_ => vm.CopyAsync().AsUniTask().Forget()).AddTo(this);
        language.OnClickAsObservable().Subscribe(_ => localizer.Use(localizer.Language == "ja" ? "en" : "ja")).AddTo(this);
        Draw();
        vm.RunAsync(destroyCancellationToken).AsUniTask().SuppressCancellationThrow().Forget();
    }

    void Draw()
    {
        subtitle.text = localizer.Text("app.subtitle");
        heading.text = localizer.Text("checks.title");
        caption.text = localizer.Text("actor.RoutingNode");
        notice.text = vm.Notice.CurrentValue is { } key ? localizer.Text(key) : "";
        copy.GetComponentInChildren<TMP_Text>().text = localizer.Text("copy");
        language.GetComponentInChildren<TMP_Text>().text = localizer.Text("language.next");
        using var text = ZString.CreateStringBuilder();
        foreach (var row in vm.Rows)
        {
            var (mark, color) = row.Verdict switch
            {
                Verdict.Pass => ("●", "#FFF1DC"),
                Verdict.Fail => ("×", "#FF7466"),
                null => ("–", "#8A8698"),
                _ => ("○", "#A8A9AC"),
            };
            text.AppendFormat("<color={0}>{1} {2}</color><pos=38%>{3}\n", color, mark, localizer.Text(row.Verdict is { } v ? $"verdict.{v}" : "checks.running"), localizer.Text(row.Name));
        }
        list.SetText(text);
    }

    /// <summary>1フレームの長さの中央値を、120フレームごとに出す。</summary>
    void Update()
    {
        times[count++] = Time.unscaledDeltaTime * 1000;
        if (count < times.Length) return;
        count = 0;
        Array.Sort(times);
        var middle = times[times.Length / 2];
        frame.text = localizer.Text("frame", Mathf.RoundToInt(1000 / middle), middle.ToString("0.0"));
    }
}
