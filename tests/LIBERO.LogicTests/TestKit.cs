namespace LIBERO.LogicTests;

/// <summary>Bộ kiểm thử tối giản (không cần gói NuGet): mỗi Check ghi một dòng PASS/FAIL, thoát mã 1 nếu có lỗi.</summary>
public static class T
{
    private static int _pass;
    private static int _fail;
    private static string _group = string.Empty;

    public static void Group(string name)
    {
        _group = name;
        Console.WriteLine($"\n== {name}");
    }

    public static void Check(bool condition, string name, string? detail = null)
    {
        if (condition)
        {
            _pass++;
            Console.WriteLine($"  PASS  {name}");
        }
        else
        {
            _fail++;
            Console.WriteLine($"  FAIL  {name}{(detail == null ? string.Empty : "  → " + detail)}");
        }
    }

    public static void Eq<TV>(TV expected, TV actual, string name) => Check(Equals(expected, actual), name, $"mong đợi {expected}, thực tế {actual}");

    public static T2 Await<T2>(Task<T2> task) => task.GetAwaiter().GetResult();

    public static void Await(Task task) => task.GetAwaiter().GetResult();

    public static int Finish()
    {
        Console.WriteLine($"\nTỔNG: {_pass} đạt, {_fail} lỗi ({_pass + _fail} kiểm tra)");
        return _fail == 0 ? 0 : 1;
    }
}
