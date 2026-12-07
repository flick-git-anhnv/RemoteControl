using IPGS.RemoteControl.ArmDrmAgent.Capture;
using IPGS.RemoteControl.ArmDrmAgent.Input;
using IPGS.RemoteControl.ArmDrmAgent.Platform;
using IPGS.RemoteControl.ZcuAgent;
using IPGS.RemoteControl.ZcuAgent.Auth;
using IPGS.RemoteControl.ZcuAgent.Capture;
using IPGS.RemoteControl.ZcuAgent.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var host = Host.CreateDefaultBuilder(args)
    .UseContentRoot(AppContext.BaseDirectory)
    .ConfigureServices((ctx, services) =>
    {
        services.Configure<AgentOptions>(ctx.Configuration.GetSection(AgentOptions.Section));
        // Board ARM64 DRM không có X11/xrandr → luôn tắt AutoHeadlessResolution.
        services.PostConfigure<AgentOptions>(o => o.AutoHeadlessResolution = false);

        services.AddSingleton<AuthManager>();
        services.AddSingleton<DrmScreenCapturer>();
        services.AddSingleton<IScreenCapturer>(sp => sp.GetRequiredService<DrmScreenCapturer>());
        services.AddSingleton<IFrameEncoder>(sp =>
            new CopyingFrameEncoder(ActivatorUtilities.CreateInstance<ArmDrmTurboJpegEncoder>(sp)));
        services.AddSingleton<IMouseInjector, EvdevTouchMouseInjector>();
        services.AddSingleton<IKeyboardInjector, NoopKeyboardInjector>();
        services.AddSingleton<IClipboardService, ArmDrmClipboardService>();
        services.AddSingleton<IMonitorProvider, ArmDrmMonitorProvider>();
        services.AddSingleton<IDesktopPlatformService, ArmDrmDesktopPlatformService>();
        services.AddSingleton<ArmDrmPipelinedBroadcaster>();
        services.AddSingleton<IScreenCaptureBroadcaster>(sp => sp.GetRequiredService<ArmDrmPipelinedBroadcaster>());
        services.AddHostedService(sp => sp.GetRequiredService<ArmDrmPipelinedBroadcaster>());
        services.AddSingleton<TcpServer>();

        services.AddHostedService<RemoteControlHostedService>();
    })
    .ConfigureLogging(logging =>
    {
        logging.ClearProviders();
        logging.AddSimpleConsole(o =>
            o.ColorBehavior = Microsoft.Extensions.Logging.Console.LoggerColorBehavior.Disabled);
    })
    .Build();

await host.RunAsync();
return 0;
