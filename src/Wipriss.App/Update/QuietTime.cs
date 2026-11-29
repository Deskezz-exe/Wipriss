using System.Runtime.InteropServices;

namespace Wipriss.App.Update;

/// <summary>Asks Windows whether a notification would get in the way right now (game, film, presentation, lock screen).</summary>
internal static class QuietTime
{
    private const int NotPresent = 1, Busy = 2, RunningD3dFullScreen = 3, PresentationMode = 4;

    public static bool IsNow => SHQueryUserNotificationState(out int state) == 0
        && state is NotPresent or Busy or RunningD3dFullScreen or PresentationMode;

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);
}
