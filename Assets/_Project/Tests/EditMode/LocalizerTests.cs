using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ZapFlow.ViewModel;

namespace ZapFlow.Tests;

public class LocalizerTests
{
    static string[] Slots(string text) => Regex.Matches(text, @"\{\d+\}").Select(x => x.Value).Distinct().OrderBy(x => x).ToArray();

    [Test]
    public void すべての言語に同じキーと同じ差し込み口がある()
    {
        var fallback = Messages.All[Messages.Fallback];
        foreach (var (language, texts) in Messages.All)
        {
            Assert.That(texts.Keys, Is.EquivalentTo(fallback.Keys), language);
            foreach (var (key, text) in texts) Assert.That(Slots(text), Is.EqualTo(Slots(fallback[key])), $"{language}: {key}");
        }
    }

    [TestCase("ja-JP", "ja")]
    [TestCase("en_US", "en")]
    [TestCase("fr", "en")]
    [TestCase("", "en")]
    public void 対応していない言語は英語にする(string language, string expected) => Assert.That(new Localizer(language).Language, Is.EqualTo(expected));

    [Test]
    public void 切り替えを1度だけ知らせる()
    {
        var localizer = new Localizer("ja");
        var count = 0;
        localizer.Changed += () => count++;
        localizer.Use("en");
        localizer.Use("en-GB");
        Assert.That(count, Is.EqualTo(1));
        Assert.That(localizer.Text("frame", 60, 16.6), Is.EqualTo("60 fps (median 16.6 ms)"));
        Assert.That(localizer.Text("R3"), Is.EqualTo("R3"));
    }
}
