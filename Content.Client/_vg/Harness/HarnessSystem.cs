using System;
using System.IO;
using Content.Shared._vg.Harness;
using Robust.Client;
using Robust.Client.Graphics;
using Robust.Shared.ContentPack;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Utility;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._vg.Harness;

/// <summary>
/// Client-side half of the in-game test harness. Dormant unless the
/// <c>vg.harness.client</c> CVar is set. Renders real pixels: on a server request it
/// captures a screenshot and acks it; it quits when the scenario completes. Camera
/// framing is handled server-side (the harness retargets the user's eye), so this
/// side only obeys screenshot and quit events.
///
/// Screenshots are written through <see cref="IResourceManager.UserData"/> — the only
/// file IO the client content sandbox permits — into a <c>/harness</c> folder under
/// the user-data directory; the launcher copies them out into the run's artifacts
/// directory afterward.
/// </summary>
public sealed partial class HarnessSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IResourceManager _resource = default!;
    [Dependency] private IGameController _gameController = default!;

    private static readonly ResPath ScreenshotDir = new("/harness");

    public override void Initialize()
    {
        base.Initialize();
        if (!_cfg.GetCVar(HarnessCVars.Client))
            return; // dormant

        SubscribeNetworkEvent<HarnessScreenshotEvent>(OnScreenshot);
        SubscribeNetworkEvent<HarnessQuitEvent>(OnQuit);
    }

    private void OnScreenshot(HarnessScreenshotEvent ev)
    {
        // Screenshot is captured on the next rendered frame; the callback acks it.
        _clyde.Screenshot(ScreenshotType.Final, img => Save(img, ev.Name));
    }

    private void Save(Image<Rgb24> img, string name)
    {
        try
        {
            _resource.UserData.CreateDir(ScreenshotDir);
            using var stream = _resource.UserData.Open(
                ScreenshotDir / $"{name}.png", FileMode.Create, FileAccess.Write, FileShare.None);
            img.SaveAsPng(stream);
            RaiseNetworkEvent(new HarnessScreenshotAckEvent(name, true));
        }
        catch (Exception e)
        {
            RaiseNetworkEvent(new HarnessScreenshotAckEvent(name, false, e.Message));
        }
    }

    private void OnQuit(HarnessQuitEvent ev)
    {
        _gameController.Shutdown("harness complete");
    }
}
