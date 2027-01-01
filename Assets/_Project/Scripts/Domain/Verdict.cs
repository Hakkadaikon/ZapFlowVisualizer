namespace ZapFlow.Domain;

/// <summary>検証の結果。確かめられなかったことを、違反と混ぜない。</summary>
public enum Verdict
{
    /// <summary>条件を満たした。</summary>
    Pass,
    /// <summary>仕様の MUST に反する。</summary>
    Fail,
    /// <summary>SHOULD に反する、または別の理由でも起こる。</summary>
    Warning,
    /// <summary>情報が取れない。</summary>
    Unknown,
    /// <summary>項目が無く、調べる必要がない。</summary>
    NotApplicable,
}
