using System.Linq;
using NUnit.Framework;
using ZapFlow.Domain;

namespace ZapFlow.Tests;

public class Nip19Tests
{
    const string Fiatjaf = "3bf0c63fcb93463407af97a5e5ee64fa883d107ef9e558472c4eb9aaaefa459d";

    /// <summary>NIP-19 に載っている例。</summary>
    [TestCase("npub10elfcs4fr0l0r8af98jlmgdh9c8tcxjvz9qkw038js35mp4dma8qzvjptg", "7e7e9c42a91bfef19fa929e5fda1b72e0ebc1a4c1141673e2794234d86addf4e")]
    [TestCase("npub180cvv07tjdrrgpa0j7j7tmnyl2yr6yr7l8j4s3evf6u64th6gkwsyjh6w6", Fiatjaf)]
    public void 公開鍵を読む(string text, string hex)
    {
        Assert.That(Nip19.TryParse(text, out var entity), Is.EqualTo(Nip19Error.None));
        Assert.That(entity!.Type, Is.EqualTo(Nip19Type.Npub));
        Assert.That(entity.Hex, Is.EqualTo(hex));
    }

    [Test]
    public void プロフィールと添えられたリレーを読む()
    {
        Nip19.TryParse("nprofile1qqsrhuxx8l9ex335q7he0f09aej04zpazpl0ne2cgukyawd24mayt8gpp4mhxue69uhhytnc9e3k7mgpz4mhxue69uhkg6nzv9ejuumpv34kytnrdaksjlyr9p", out var entity);
        Assert.That(entity!.Hex, Is.EqualTo(Fiatjaf));
        Assert.That(entity.Relays.Select(x => x.Host), Is.EqualTo(new[] { "r.x.com", "djbas.sadkb.com" }));
    }

    [TestCase("nsec1vl029mgpspedva04g90vltkh6fvh240zqtv9k0t9af8935ke9laqsnlfe5")]
    [TestCase(" NSEC1VL029MGPSPEDVA04G90VLTKH6FVH240ZQTV9K0T9AF8935KE9LAQSNLFE5")]
    [TestCase("nsec1こわれた文字列でも中身を見ない")]
    public void 秘密鍵は読まずに断る(string text)
    {
        Assert.That(Nip19.TryParse(text, out var entity), Is.EqualTo(Nip19Error.PrivateKey));
        Assert.That(entity, Is.Null);
    }

    static byte[] Tlv(params (byte Type, byte[] Value)[] items) => items.SelectMany(x => new[] { x.Type, (byte)x.Value.Length }.Concat(x.Value)).ToArray();
    static byte[] Ascii(string text) => System.Text.Encoding.ASCII.GetBytes(text);

    [Test]
    public void イベントの投稿者とkindを読み知らない項目と危ないリレーは捨てる()
    {
        var id = Hex.Parse(Fiatjaf)!;
        var text = Bech32.EncodeBytes("nevent", Tlv((0, id), (1, Ascii("wss://relay.example.com")), (1, Ascii("ws://127.0.0.1")), (2, id), (3, new byte[] { 0, 0, 0x26, 0x07 }), (200, new byte[] { 1 })));
        Assert.That(Nip19.TryParse(text, out var entity), Is.EqualTo(Nip19Error.None));
        Assert.That((entity!.Type, entity.Hex, entity.Author, entity.Kind), Is.EqualTo((Nip19Type.Nevent, Fiatjaf, Fiatjaf, (int?)9735)));
        Assert.That(entity.Relays.Single().Host, Is.EqualTo("relay.example.com"));
    }

    [Test]
    public void 置き換え可能なイベントの座標を作る()
    {
        var text = Bech32.EncodeBytes("naddr", Tlv((0, Ascii("my-post")), (2, Hex.Parse(Fiatjaf)!), (3, new byte[] { 0, 0, 0x75, 0x37 })));
        Nip19.TryParse(text, out var entity);
        Assert.That(entity!.Coordinate, Is.EqualTo($"30007:{Fiatjaf}:my-post"));
    }

    [Test]
    public void 形の崩れたものは断る()
    {
        foreach (var text in new[] { null, "", "npub1", "npub180cvv07tjdrrgpa0j7j7tmnyl2yr6yr7l8j4s3evf6u64th6gkwsyjh6w7", // 最後の1字が違う
            Bech32.EncodeBytes("npub", new byte[31]), Bech32.EncodeBytes("nevent", new byte[] { 0, 32, 1 }), Bech32.EncodeBytes("nevent", new byte[0]),
            Bech32.EncodeBytes("naddr", Tlv((0, Ascii("x")))), Bech32.EncodeBytes("nrelay", new byte[32]), Bech32.EncodeBytes("note", new byte[32]) + new string('q', 5000) })
            Assert.That(Nip19.TryParse(text, out _), Is.EqualTo(Nip19Error.Malformed), text);
    }
}
