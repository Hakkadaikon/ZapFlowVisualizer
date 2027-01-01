namespace ZapFlow.Domain;

/// <summary>調べる規則。</summary>
/// <param name="Id">画面の文言やテストで使う名前。例: receipt.pubkey</param>
/// <param name="Source">仕様の該当箇所。</param>
public sealed record Rule(string Id, string Source);

/// <summary>判定に必ず添える説明。</summary>
public enum FindingNote
{
    /// <summary>今の応答としか比べられない。受取人がウォレットサービスを替えた後の可能性がある。</summary>
    ServiceMayHaveChanged,
    /// <summary>Zap Receipt の日時は、支払いの日時と同じとは限らない。</summary>
    TimeIsNotPaymentTime,
    /// <summary>NIP-57 の付録 D と付録 E で、P の意味が食い違っている。</summary>
    SpecDisagreesOnSender,
}

/// <summary>1つの規則を調べた結果。</summary>
public sealed record Finding(Rule Rule, Verdict Verdict, string? Expected = null, string? Actual = null, FindingNote? Note = null);
