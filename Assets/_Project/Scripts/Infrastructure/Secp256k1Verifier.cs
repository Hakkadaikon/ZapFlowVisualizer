using NBitcoin.Secp256k1;
using ZapFlow.Domain;

namespace ZapFlow.Infrastructure;

public sealed class Secp256k1Verifier : ISignatureVerifier
{
    public bool IsPubkey(byte[] pubkey) => ECXOnlyPubKey.TryCreate(pubkey, out _);

    public bool VerifySchnorr(byte[] pubkey, byte[] hash, byte[] signature) => Schnorr.Verify(pubkey, hash, signature);

    public string? FindPayee(Bolt11Invoice invoice)
    {
        var compact = invoice.Signature[..64];
        if (invoice.DeclaredPayee is { } declared)
        {
            // n があれば、その公開鍵で確かめる。SigVerify は S が大きい方の署名を断る（BOLT11 の決まりどおり）
            return ECPubKey.TryCreate(Hex.Parse(declared, 33), Context.Instance, out _, out var key)
                   && SecpECDSASignature.TryCreateFromCompact(compact, out var signature)
                   && key.SigVerify(signature, invoice.SigningHash) ? declared : null;
        }
        return invoice.Signature[64] < 4
               && SecpRecoverableECDSASignature.TryCreateFromCompact(compact, invoice.Signature[64], out var recoverable)
               && ECPubKey.TryRecover(Context.Instance, recoverable, invoice.SigningHash, out var payee)
            ? Hex.Format(payee.ToBytes(true)) : null;
    }
}
