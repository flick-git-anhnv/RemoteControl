using Avalonia.Input;
using IPGS.RemoteControl.CcuUI.Input;
using IPGS.RemoteControl.CcuUI.ViewModels;
using IPGS.RemoteControl.CcuUI.Views;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C09-CcuUI")]
public class RemoteScreenInteractionTests
{
    [Fact]
    public void DeleteRepeatInterval_StartsWithInitialDelay_AndAcceleratesMonotonically()
    {
        int initial = RemoteScreenViewModel.GetDeleteRepeatIntervalMs(0);
        int early   = RemoteScreenViewModel.GetDeleteRepeatIntervalMs(1);
        int mid     = RemoteScreenViewModel.GetDeleteRepeatIntervalMs(6);
        int fast    = RemoteScreenViewModel.GetDeleteRepeatIntervalMs(16);
        int maxFast = RemoteScreenViewModel.GetDeleteRepeatIntervalMs(31);

        Assert.Equal(320, initial);
        Assert.True(initial > early);
        Assert.True(early > mid);
        Assert.True(mid > fast);
        Assert.True(fast > maxFast);
        Assert.Equal(12, maxFast);
    }

    [Theory]
    [InlineData(true, "WinAgent/1.2", true)]
    [InlineData(true, "winagent/1.0", true)]
    [InlineData(true, "ZcuAgent/1.2", false)]
    [InlineData(true, "", false)]
    [InlineData(true, null, false)]
    [InlineData(false, "WinAgent/1.2", false)]
    public void ShouldHideLocalCursor_OnlyTrueWhenStreamingWinAgent(bool isStreaming, string? serverName, bool expected)
    {
        Assert.Equal(expected, RemoteScreenControl.ShouldHideLocalCursor(isStreaming, serverName));
    }

    [Theory]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    public void ShouldCaptureSystemKeys_OnlyWhenStreamingActiveAndNotTypingInChat(
        bool isStreaming, bool windowActive, bool isTextInputFocused, bool expected)
    {
        Assert.Equal(expected, RemoteScreenControl.ShouldCaptureSystemKeys(isStreaming, windowActive, isTextInputFocused));
    }

    [Theory]
    [InlineData(true, true, false, true, true)]
    [InlineData(true, true, false, false, false)]
    public void ShouldCaptureSystemKeys_RespectsControlActiveInMultiSession(
        bool isStreaming, bool windowActive, bool isTextInputFocused, bool isControlActive, bool expected)
    {
        Assert.Equal(expected, RemoteScreenControl.ShouldCaptureSystemKeys(isStreaming, windowActive, isTextInputFocused, isControlActive));
    }

    [Fact]
    public void SystemKeyHook_InterceptsWinPlusR_AndOtherWinCombos_ButPassesPlainKeys()
    {
        using var hook = new WindowsSystemKeyHook((_, _, _) => { }, installHook: false)
        {
            IsCapturing = true
        };

        // Plain 'R' without Win held must NOT be intercepted (handled by normal Avalonia tunnel)
        Assert.False(hook.ProcessKeyEvent(0x52, isDown: true, isExtended: false, altDown: false, ctrlDown: false, out _, out _));

        // Win down -> intercepted
        Assert.True(hook.ProcessKeyEvent(WindowsSystemKeyHook.VK_LWIN, isDown: true, isExtended: true, altDown: false, ctrlDown: false, out var kWin, out var pWin));
        Assert.Equal(Key.LWin, kWin);
        Assert.Equal(PhysicalKey.MetaLeft, pWin);

        // 'R' down while Win held -> intercepted & mapped cleanly
        Assert.True(hook.ProcessKeyEvent(0x52, isDown: true, isExtended: false, altDown: false, ctrlDown: false, out var kR, out var pR));
        Assert.Equal(Key.R, kR);
        Assert.Equal(PhysicalKey.R, pR);

        // 'E' down while Win held -> intercepted (Win+E)
        Assert.True(hook.ProcessKeyEvent(0x45, isDown: true, isExtended: false, altDown: false, ctrlDown: false, out var kE, out var pE));
        Assert.Equal(Key.E, kE);
        Assert.Equal(PhysicalKey.E, pE);

        // Release Win BEFORE releasing R -> R up must STILL be intercepted to avoid mismatched key-up
        Assert.True(hook.ProcessKeyEvent(WindowsSystemKeyHook.VK_LWIN, isDown: false, isExtended: true, altDown: false, ctrlDown: false, out _, out _));
        Assert.True(hook.ProcessKeyEvent(0x52, isDown: false, isExtended: false, altDown: false, ctrlDown: false, out var kRUp, out _));
        Assert.Equal(Key.R, kRUp);
        Assert.True(hook.ProcessKeyEvent(0x45, isDown: false, isExtended: false, altDown: false, ctrlDown: false, out _, out _));

        // After releasing Win and combo keys, plain 'R' is no longer intercepted
        Assert.False(hook.ProcessKeyEvent(0x52, isDown: true, isExtended: false, altDown: false, ctrlDown: false, out _, out _));
    }

    [Fact]
    public void SystemKeyHook_DisablingCapture_ClearsHeldWinState()
    {
        using var hook = new WindowsSystemKeyHook((_, _, _) => { }, installHook: false)
        {
            IsCapturing = true
        };

        Assert.True(hook.ProcessKeyEvent(WindowsSystemKeyHook.VK_LWIN, isDown: true, isExtended: true, altDown: false, ctrlDown: false, out _, out _));

        // User alt-tabs or clicks outside remote window -> IsCapturing = false
        hook.IsCapturing = false;
        hook.IsCapturing = true;

        // Plain 'R' must NOT be treated as Win+R anymore
        Assert.False(hook.ProcessKeyEvent(0x52, isDown: true, isExtended: false, altDown: false, ctrlDown: false, out _, out _));
    }

    [Fact]
    public void SystemKeyHook_NotInstalled_DoesNotSwallowWinKeyInControl()
    {
        using var hook = new WindowsSystemKeyHook((_, _, _) => { }, installHook: false)
        {
            IsCapturing = true
        };

        Assert.False(hook.IsHookInstalled);
        Assert.False(RemoteScreenControl.ShouldSwallowWinKey(hook.IsHookInstalled, hook.IsCapturing, Key.LWin));
        Assert.True(RemoteScreenControl.ShouldSwallowWinKey(isHookInstalled: true, isCapturing: true, Key.LWin));
        Assert.True(RemoteScreenControl.ShouldSwallowWinKey(isHookInstalled: true, isCapturing: true, Key.RWin));
        Assert.False(RemoteScreenControl.ShouldSwallowWinKey(isHookInstalled: true, isCapturing: false, Key.LWin));
        Assert.False(RemoteScreenControl.ShouldSwallowWinKey(isHookInstalled: true, isCapturing: true, Key.R));
    }

    [Fact]
    public void IsForegroundWindowMatch_BlocksCaptureOnlyWhenHostDiffersFromForeground()
    {
        var hostHwnd = new IntPtr(0x1234);
        var otherHwnd = new IntPtr(0x5678);

        Assert.True(WindowsSystemKeyHook.IsForegroundWindowMatch(IntPtr.Zero, otherHwnd));
        Assert.True(WindowsSystemKeyHook.IsForegroundWindowMatch(hostHwnd, hostHwnd));
        Assert.False(WindowsSystemKeyHook.IsForegroundWindowMatch(hostHwnd, otherHwnd));
        Assert.False(WindowsSystemKeyHook.IsForegroundWindowMatch(hostHwnd, IntPtr.Zero));
    }
}
