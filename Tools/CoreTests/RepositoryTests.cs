using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;
using ZapFlow.ViewModel;

namespace ZapFlow.Tests;

/// <summary>文書、版の番号、層の分け方が、コードと食い違っていないかを確かめる。</summary>
public class RepositoryTests
{
    static readonly string Root = FindRoot();

    static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Packages", "manifest.json"))) folder = folder.Parent ?? throw new DirectoryNotFoundException();
        return folder.FullName;
    }

    static string Read(string path) => File.ReadAllText(Path.Combine(Root, path));

    /// <summary>用語集の、表の最後の列にある「使わない表記」。</summary>
    static IEnumerable<string> BannedWords() => Read("docs/用語集.md").Split('\n')
        .Where(x => x.StartsWith("| ") && !x.Contains("使わない表記"))
        .SelectMany(x => Regex.Matches(x.TrimEnd().TrimEnd('|').Split('|').Last(), "`([^`]+)`")).Select(x => x.Groups[1].Value);

    [Test]
    public void 用語集から使わない表記を読める() => Assert.That(BannedWords(), Does.Contain("領収書").And.Contain("請求書").And.Contain("ルートヒント"));

    [Test]
    public void 使わない表記が日本語の画面に無い()
    {
        foreach (var word in BannedWords())
            foreach (var (key, text) in Messages.All["ja"]) Assert.That(text, Does.Not.Contain(word), key);
    }

    [Test]
    public void 使わない表記が仕様に無い()
    {
        var text = Read("docs/仕様.md");
        Assert.That(BannedWords().Where(x => text.Contains(x)), Is.Empty);
    }

    [TestCase("R3", "com.cysharp.r3")]
    [TestCase("ZLogger", "com.cysharp.zlogger")]
    [TestCase("MemoryPack", "com.cysharp.memorypack")]
    public void NuGetとUnity側の版が揃っている(string nuget, string upm)
    {
        var version = (string?)XDocument.Parse(Read("Tools/Directory.Packages.props")).Descendants("PackageVersion").Single(x => (string?)x.Attribute("Include") == nuget).Attribute("Version");
        using var manifest = JsonDocument.Parse(Read("Packages/manifest.json"));
        Assert.That(manifest.RootElement.GetProperty("dependencies").GetProperty(upm).GetString(), Is.EqualTo(version));
    }

    [Test]
    public void Unityに頼ってよいのはPlatformとViewとBootstrapとEditorだけ()
    {
        var free = Directory.GetFiles(Path.Combine(Root, "Assets/_Project/Scripts"), "*.asmdef", SearchOption.AllDirectories)
            .Where(x => JsonDocument.Parse(File.ReadAllText(x)).RootElement.TryGetProperty("noEngineReferences", out var value) && value.GetBoolean())
            .Select(x => Path.GetFileNameWithoutExtension(x)).OrderBy(x => x);
        Assert.That(free, Is.EqualTo(new[] { "ZapFlow.Application", "ZapFlow.Domain", "ZapFlow.Infrastructure", "ZapFlow.ViewModel" }));
    }
}
