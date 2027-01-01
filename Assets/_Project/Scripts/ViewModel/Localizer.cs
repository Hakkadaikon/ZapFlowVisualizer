using System;
using System.Globalization;
using ZapFlow.Application;

namespace ZapFlow.ViewModel;

public sealed class Localizer : ILocalizer
{
    public Localizer(string language) => Language = Supported(language);

    public string Language { get; private set; }
    public event Action? Changed;

    public void Use(string language)
    {
        language = Supported(language);
        if (language == Language) return;
        Language = language;
        Changed?.Invoke();
    }

    /// <summary>文言が無ければ英語、それも無ければキーをそのまま返す（ライブラリの名前など、訳さない語）。</summary>
    public string Text(string key, params object[] values)
    {
        if (!Messages.All[Language].TryGetValue(key, out var text) && !Messages.All[Messages.Fallback].TryGetValue(key, out text)) return key;
        return values.Length == 0 ? text : string.Format(CultureInfo.GetCultureInfo(Language), text, values);
    }

    /// <summary>「ja-JP」のような名前も受け付ける。対応していない言語なら英語。</summary>
    static string Supported(string language)
    {
        var name = language.Split('-', '_')[0].ToLowerInvariant();
        return Messages.All.ContainsKey(name) ? name : Messages.Fallback;
    }
}
