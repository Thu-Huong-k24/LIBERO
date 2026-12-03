namespace LIBERO.Controls { public enum BadgeKind { Info, Success, Warning, Danger } public enum TrendDirection { None, Up, Down } }
namespace System.Windows.Input { public static class CommandManager { public static event EventHandler? RequerySuggested { add { } remove { } } public static void InvalidateRequerySuggested() { } } }
