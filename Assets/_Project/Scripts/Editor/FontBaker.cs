using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using ZapFlow.ViewModel;

namespace ZapFlow.Editor;

/// <summary>
/// 画面の文言に使う字だけを Noto Sans JP（SIL OFL）から焼き込む。Web では OS のフォントを使えないため。
/// 利用者の投稿や名前を出すようになったら（M2）、字の範囲を広げる。
/// </summary>
public static class FontBaker
{
    public const string AssetPath = "Assets/_Project/Fonts/NotoSansJP Medium.asset";
    const string Marks = "●○×–…→「」、。・〜％：";

    [MenuItem("Tools/Zap Flow Visualizer/フォントを焼き込む")]
    public static void Bake()
    {
        var path = Environment.GetEnvironmentVariable("ZAPFLOW_FONT") is { Length: > 0 } other ? other
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "NotoSansJP-VF.ttf");
        if (!File.Exists(path)) throw new FileNotFoundException("Noto Sans JP がありません。環境変数 ZAPFLOW_FONT にファイルを指定してください", path);

        var characters = new string(Enumerable.Range(0x20, 0x5F).Select(x => (char)x)
            .Concat(Enumerable.Range(0x3041, 0x56).Select(x => (char)x)).Concat(Enumerable.Range(0x30A1, 0x5C).Select(x => (char)x))
            .Concat(Marks).Concat(Messages.All.Values.SelectMany(x => x.Values).SelectMany(x => x)).Distinct().OrderBy(x => x).ToArray());
        var font = Medium(path);
        if (!font.TryAddCharacters(characters, out var missing)) throw new InvalidOperationException($"フォントに無い字: {missing}");
        font.name = Path.GetFileNameWithoutExtension(AssetPath);
        font.atlasPopulationMode = AtlasPopulationMode.Static;

        Directory.CreateDirectory(Path.GetDirectoryName(AssetPath)!);
        AssetDatabase.DeleteAsset(AssetPath);
        AssetDatabase.CreateAsset(font, AssetPath);
        foreach (var texture in font.atlasTextures) { texture.name = font.name + " Atlas"; AssetDatabase.AddObjectToAsset(texture, font); }
        font.material.name = font.name + " Material";
        AssetDatabase.AddObjectToAsset(font.material, font);
        AssetDatabase.SaveAssets();
        Debug.Log($"[ZF] font {font.faceInfo.familyName} {font.faceInfo.styleName} {characters.Length}字 atlas={font.atlasTextures.Length}");
    }

    /// <summary>1つのファイルに全部の太さが入っている。番号の上16桁で太さを選ぶ。</summary>
    static TMP_FontAsset Medium(string path)
    {
        List<string> styles = new();
        for (var i = 1; i <= 9; i++)
        {
            var font = TMP_FontAsset.CreateFontAsset(path, i << 16, 64, 7, GlyphRenderMode.SDFAA, 2048, 2048);
            if (font == null) continue;
            if (font.faceInfo.styleName == "Medium") return font;
            styles.Add(font.faceInfo.styleName);
            UnityEngine.Object.DestroyImmediate(font);
        }
        throw new InvalidOperationException($"Medium がありません: {string.Join(", ", styles)}");
    }
}
