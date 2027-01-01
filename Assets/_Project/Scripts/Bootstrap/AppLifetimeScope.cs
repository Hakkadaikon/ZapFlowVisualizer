using System;
using System.Linq;
using MessagePipe;
using Microsoft.Extensions.Logging;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using ZapFlow.Application;
using ZapFlow.Platform.Web;
using ZapFlow.View;
using ZapFlow.ViewModel;
using ZLogger.Unity;

namespace ZapFlow.Bootstrap;

/// <summary>すべての層を組み立てる唯一の場所。</summary>
public sealed class AppLifetimeScope : LifetimeScope
{
    /// <summary>起動の確認でつなぐリレー。既定のリレーの先頭。</summary>
    static readonly Uri CheckRelay = new("wss://nos.lol/");

    protected override void Configure(IContainerBuilder builder)
    {
        // ログ。Web ではファイルへの出力（Task.Run を使う）が動かないので、ブラウザーのコンソールだけに出す
        var factory = LoggerFactory.Create(x =>
        {
            x.SetMinimumLevel(LogLevel.Information);
            x.AddZLoggerUnityDebug();
        });
        builder.RegisterInstance(factory);
        builder.RegisterDisposeCallback(_ => factory.Dispose());

        builder.RegisterMessageBroker<Ping>(builder.RegisterMessagePipe());

        // 環境
        builder.Register<WebTransport>(Lifetime.Singleton).As<IPlatformTransport>();
        builder.Register<WebClipboard>(Lifetime.Singleton).As<IClipboard>();
        builder.Register<FrameDelay>(Lifetime.Singleton).As<IDelay>();

        // ViewModel
        builder.RegisterInstance<ILocalizer>(new Localizer(UnityEngine.Application.systemLanguage is SystemLanguage.Japanese ? "ja" : "en"));
        builder.Register(r => new StartupViewModel(
            LibraryChecks.Create(factory.CreateLogger("ZapFlow"), r.Resolve<IPublisher<Ping>>(), r.Resolve<ISubscriber<Ping>>())
                .Append(new RelayCheck(r.Resolve<IPlatformTransport>(), r.Resolve<IDelay>(), CheckRelay)),
            r.Resolve<IClipboard>(), r.Resolve<ILocalizer>()), Lifetime.Singleton);

        // View
        builder.RegisterComponentInHierarchy<StartupView>();
    }
}
