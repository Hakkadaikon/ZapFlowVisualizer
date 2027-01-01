using System.Collections.Generic;

namespace ZapFlow.Domain;

/// <summary>シーケンス図の登場者。並びは左から右。</summary>
public enum Actor { SenderApp, SenderWallet, RoutingNode, WalletService, Relay, ViewerApp }

/// <summary>手順が使う通信。</summary>
public enum StepChannel
{
    /// <summary>Nostr のイベントのやり取り。</summary>
    Nostr,
    /// <summary>LNURL-pay とインボイスのやり取り。</summary>
    LnurlPay,
    /// <summary>送金者のアプリと、送金者のウォレットのやり取り。公開情報からは確認できない。</summary>
    Wallet,
    /// <summary>Lightning の支払い。公開情報からは確認できない。</summary>
    Lightning,
}

/// <summary>Zap の手順。番号は画面に出すものと同じ。</summary>
public enum Step
{
    FetchProfile = 1,
    QueryLnurlPay,
    AnswerLnurlPay,
    SendZapRequest,
    ReturnInvoice,
    HandInvoice,
    SendHtlc,
    ForwardHtlc,
    RevealPreimage,
    ReturnPreimage,
    ReturnResult,
    PublishZapReceipt,
    VerifyZapReceipt,
}

/// <summary>手順を、どの登場者がどの登場者へ、何を使って行うか。</summary>
public sealed record StepRoute(Step Step, Actor From, Actor To, StepChannel Channel)
{
    /// <summary>公開情報から確かめられるか。</summary>
    public bool IsVerifiable => Channel is not (StepChannel.Wallet or StepChannel.Lightning);
}

public static class Flow
{
    /// <summary>順番に並べた全手順。</summary>
    public static IReadOnlyList<StepRoute> Steps { get; } = new StepRoute[]
    {
        new(Step.FetchProfile, Actor.Relay, Actor.SenderApp, StepChannel.Nostr),
        new(Step.QueryLnurlPay, Actor.SenderApp, Actor.WalletService, StepChannel.LnurlPay),
        new(Step.AnswerLnurlPay, Actor.WalletService, Actor.SenderApp, StepChannel.LnurlPay),
        new(Step.SendZapRequest, Actor.SenderApp, Actor.WalletService, StepChannel.Nostr),
        new(Step.ReturnInvoice, Actor.WalletService, Actor.SenderApp, StepChannel.LnurlPay),
        new(Step.HandInvoice, Actor.SenderApp, Actor.SenderWallet, StepChannel.Wallet),
        new(Step.SendHtlc, Actor.SenderWallet, Actor.RoutingNode, StepChannel.Lightning),
        new(Step.ForwardHtlc, Actor.RoutingNode, Actor.WalletService, StepChannel.Lightning),
        new(Step.RevealPreimage, Actor.WalletService, Actor.RoutingNode, StepChannel.Lightning),
        new(Step.ReturnPreimage, Actor.RoutingNode, Actor.SenderWallet, StepChannel.Lightning),
        new(Step.ReturnResult, Actor.SenderWallet, Actor.SenderApp, StepChannel.Wallet),
        new(Step.PublishZapReceipt, Actor.WalletService, Actor.Relay, StepChannel.Nostr),
        new(Step.VerifyZapReceipt, Actor.Relay, Actor.ViewerApp, StepChannel.Nostr),
    };
}
