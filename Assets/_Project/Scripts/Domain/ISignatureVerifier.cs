namespace ZapFlow.Domain;

/// <summary>署名の計算。楕円曲線のライブラリを使うので、実装は Infrastructure に置く。</summary>
public interface ISignatureVerifier
{
    /// <summary>BIP-340 の公開鍵として使えるか。</summary>
    bool IsPubkey(byte[] pubkey);

    /// <summary>BIP-340 の署名を確かめる。形の崩れた入力は false。</summary>
    bool VerifySchnorr(byte[] pubkey, byte[] hash, byte[] signature);

    /// <summary>インボイスの署名を確かめ、支払い先のノードの公開鍵を返す。正しくなければ null。</summary>
    string? FindPayee(Bolt11Invoice invoice);
}
