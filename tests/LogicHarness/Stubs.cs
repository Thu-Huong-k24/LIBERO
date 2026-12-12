namespace LIBERO.Controls { public enum BadgeKind { Info, Success, Warning, Danger } public enum TrendDirection { None, Up, Down } }
namespace LIBERO.Helpers { public static class MotionHelper { public static bool AnimationsEnabled => false; } }
namespace System.Windows.Threading
{
    public sealed class DispatcherTimer
    {
        public TimeSpan Interval { get; set; }
        public event EventHandler? Tick { add { } remove { } }
        public void Start() { }
        public void Stop() { }
    }
}
namespace System.Windows.Input { public static class CommandManager { public static event EventHandler? RequerySuggested { add { } remove { } } public static void InvalidateRequerySuggested() { } } }
