using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;
using Microsoft.Win32;
using Thor.Core.Logging;

namespace Thor.App.Diagnostics;

/// <summary>
/// Journalise ce qui fige l'interface, pour diagnostiquer les gels après une longue inactivité :
/// fil d'interface sans réponse (> 10 s), fenêtre principale bloquée par une boîte modale (> 60 s),
/// mise en veille, reprise, verrouillage et reconnexion de la session Windows. N'écrit que des titres de fenêtres.
/// </summary>
internal static class UiHangWatchdog
{
    private static readonly TimeSpan HangThreshold = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ModalThreshold = TimeSpan.FromSeconds(60);
    private static long _lastBeat = Environment.TickCount64;
    private static DispatcherTimer? _beat;

    public static void Start(Dispatcher dispatcher)
    {
        if (_beat is not null)
        {
            return;
        }

        _beat = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Normal, (_, _) => Interlocked.Exchange(ref _lastBeat, Environment.TickCount64), dispatcher);
        _beat.Start();
        SystemEvents.PowerModeChanged += (_, e) => AppLog.Info("Windows : " + (e.Mode == PowerModes.Suspend ? "mise en veille" : e.Mode == PowerModes.Resume ? "sortie de veille" : "alimentation modifiée"));
        SystemEvents.SessionSwitch += (_, e) => AppLog.Info("Session Windows : " + e.Reason);
        new Thread(() => Watch(Environment.ProcessId)) { IsBackground = true, Name = "Thor UI watchdog", Priority = ThreadPriority.AboveNormal }.Start();
    }

    private static void Watch(int pid)
    {
        var hangReported = false;
        long? modalSince = null;
        var modalReported = false;
        while (true)
        {
            Thread.Sleep(2000);
            try
            {
                var silent = TimeSpan.FromMilliseconds(Environment.TickCount64 - Interlocked.Read(ref _lastBeat));
                if (silent > HangThreshold && !hangReported)
                {
                    hangReported = true;
                    AppLog.Warn($"Interface figée depuis {(int)silent.TotalSeconds} s. Fenêtres : {DescribeWindows(pid)}");
                }
                else if (silent < TimeSpan.FromSeconds(3) && hangReported)
                {
                    hangReported = false;
                    AppLog.Info("Interface de nouveau réactive.");
                }

                IntPtr main;
                using (var self = Process.GetCurrentProcess())
                {
                    main = self.MainWindowHandle;
                }

                var blocked = main != IntPtr.Zero && IsWindowVisible(main) && !IsWindowEnabled(main);
                if (!blocked)
                {
                    modalSince = null;
                    modalReported = false;
                    continue;
                }

                modalSince ??= Environment.TickCount64;
                if (!modalReported && Environment.TickCount64 - modalSince.Value > ModalThreshold.TotalMilliseconds)
                {
                    modalReported = true;
                    AppLog.Warn($"Fenêtre principale bloquée par une boîte modale depuis plus de {(int)ModalThreshold.TotalSeconds} s. Fenêtres : {DescribeWindows(pid)}");
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn("Surveillance de l'interface", ex);
            }
        }
    }

    // fenêtres de premier niveau du processus : classe, titre, visibilité, activation, position
    private static string DescribeWindows(int pid)
    {
        var sb = new StringBuilder();
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out var owner);
            if (owner != (uint)pid || !IsWindowVisible(hwnd))
            {
                return true;
            }

            var cls = new StringBuilder(128);
            GetClassName(hwnd, cls, cls.Capacity);
            var title = new StringBuilder(160);
            GetWindowText(hwnd, title, title.Capacity);
            GetWindowRect(hwnd, out var r);
            sb.Append($"[{cls} « {title} » {(IsWindowEnabled(hwnd) ? "active" : "désactivée")} {r.Left},{r.Top} {r.Right - r.Left}x{r.Bottom - r.Top}] ");
            return true;
        }, IntPtr.Zero);
        return sb.Length == 0 ? "aucune visible" : sb.ToString().TrimEnd();
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowEnabled(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
}
