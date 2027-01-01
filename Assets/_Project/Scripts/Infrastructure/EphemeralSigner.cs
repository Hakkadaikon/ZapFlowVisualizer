using System;
using System.Security.Cryptography;
using NBitcoin.Secp256k1;

namespace ZapFlow.Infrastructure;

/// <summary>その場で作ってメモリ上だけに置き、終わったら捨てる鍵での署名（BIP-340）。利用者の鍵は扱わない。</summary>
public sealed class EphemeralSigner : IDisposable
{
    readonly ECPrivKey key;

    public EphemeralSigner()
    {
        var seed = new byte[32];
        ECPrivKey? made;
        do RandomNumberGenerator.Fill(seed); while (!ECPrivKey.TryCreate(seed, out made)); // 範囲外の値はまず出ない
        key = made!;
        CryptographicOperations.ZeroMemory(seed);
    }

    public byte[] Pubkey => key.CreateXOnlyPubKey().ToBytes();

    public byte[] Sign(byte[] hash)
    {
        var random = new byte[32];
        RandomNumberGenerator.Fill(random);
        var bytes = new byte[64];
        key.SignBIP340(hash, random).WriteToSpan(bytes);
        return bytes;
    }

    public void Dispose() => key.Dispose();
}

public static class Schnorr
{
    /// <summary>BIP-340 の署名を確かめる。形の崩れた入力は false。</summary>
    public static bool Verify(byte[] pubkey, byte[] hash, byte[] signature)
        => pubkey.Length == 32 && hash.Length == 32
           && ECXOnlyPubKey.TryCreate(pubkey, out var key)
           && SecpSchnorrSignature.TryCreate(signature, out var parsed)
           && key.SigVerifyBIP340(parsed, hash);
}
