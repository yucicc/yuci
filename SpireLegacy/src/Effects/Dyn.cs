using System.Reflection;

namespace SpireLegacy;

/// <summary>
/// “按名字找东西”的工具：游戏还在测试版，很多内部名字会变。
/// 这里在运行时按名字找类型、方法，并自动补全参数调用；找不到就返回 null 并写日志，不会让游戏出错。
/// </summary>
internal static class Dyn
{
    public const BindingFlags Statics = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

    public static Assembly GameAssembly => typeof(RunManager).Assembly;

    private static Type[]? _types;
    private static readonly Dictionary<string, Type?> TypeCache = new();

    public static Type[] GameTypes()
    {
        if (_types != null) return _types;
        try
        {
            _types = GameAssembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            _types = e.Types.Where(t => t != null).Cast<Type>().ToArray();
        }

        return _types;
    }

    /// <summary>按类名（不含命名空间）找游戏里的类型。</summary>
    public static Type? GameType(string simpleName)
    {
        if (TypeCache.TryGetValue(simpleName, out var t)) return t;
        t = GameTypes().FirstOrDefault(x => x.Name == simpleName);
        TypeCache[simpleName] = t;
        return t;
    }

    /// <summary>
    /// 调用一个静态方法：依次尝试每一组“前几个参数”，剩下的参数自动用默认值补上。
    /// 成功返回方法的结果（Task 会原样返回，方便 await）；全都不匹配返回 null。
    /// </summary>
    public static object? Call(Type? type, string name, params object?[][] argSets)
    {
        if (type == null) return null;
        var methods = type.GetMethods(Statics)
            .Where(m => m.Name == name && !m.ContainsGenericParameters)
            .OrderBy(m => m.GetParameters().Length)
            .ToList();
        foreach (var leading in argSets)
        {
            foreach (var m in methods)
            {
                var args = Fill(m.GetParameters(), leading);
                if (args == null) continue;
                try
                {
                    return m.Invoke(null, args) ?? true;
                }
                catch (Exception e)
                {
                    ModEntry.Log.Warn($"{type.Name}.{name} failed: {e.GetBaseException().Message}");
                    return null;
                }
            }
        }

        return null;
    }

    /// <summary>调用并等待（结果是 Task 就 await）。返回是否找到并调用成功。</summary>
    public static async Task<bool> CallAsync(Type? type, string name, params object?[][] argSets)
    {
        var r = Call(type, name, argSets);
        if (r == null) return false;
        if (r is Task t) await t;
        return true;
    }

    private static object?[]? Fill(ParameterInfo[] ps, object?[] leading)
    {
        if (ps.Length < leading.Length) return null;
        var args = new object?[ps.Length];
        for (var i = 0; i < ps.Length; i++)
        {
            var pt = ps[i].ParameterType;
            if (pt.IsByRef) return null;
            var under = Nullable.GetUnderlyingType(pt) ?? pt;
            if (i < leading.Length)
            {
                var v = leading[i];
                if (v == null)
                {
                    if (pt.IsValueType && Nullable.GetUnderlyingType(pt) == null) return null;
                    args[i] = null;
                    continue;
                }

                if (pt.IsInstanceOfType(v))
                {
                    args[i] = v;
                    continue;
                }

                if (IsNumber(under) && IsNumber(v.GetType()))
                {
                    try
                    {
                        args[i] = Convert.ChangeType(v, under);
                        continue;
                    }
                    catch
                    {
                        return null;
                    }
                }

                return null;
            }

            if (ps[i].HasDefaultValue)
            {
                args[i] = ps[i].DefaultValue is DBNull ? null : ps[i].DefaultValue;
                continue;
            }

            if (under == typeof(bool)) args[i] = false;
            else if (under.IsEnum) args[i] = EnumDefault(under);
            else if (IsNumber(under)) args[i] = Convert.ChangeType(0, under);
            else if (!pt.IsValueType || Nullable.GetUnderlyingType(pt) != null) args[i] = null;
            else return null;
        }

        return args;
    }

    private static bool IsNumber(Type t) =>
        t == typeof(int) || t == typeof(decimal) || t == typeof(float) || t == typeof(double) || t == typeof(long);

    /// <summary>枚举参数的默认值：优先“没有加成”这类含义的值。</summary>
    private static object EnumDefault(Type t)
    {
        foreach (var name in new[] { "Unpowered", "None", "Default", "Normal" })
        {
            if (Enum.IsDefined(t, name)) return Enum.Parse(t, name);
        }

        var values = Enum.GetValues(t);
        return values.Length > 0 ? values.GetValue(0)! : Activator.CreateInstance(t)!;
    }

    /// <summary>按参数名在一次方法调用的参数里找值（名字不分大小写，找不到再按“包含”找）。</summary>
    public static object? Arg(MethodBase m, object?[] args, string name)
    {
        var ps = m.GetParameters();
        for (var i = 0; i < ps.Length && i < args.Length; i++)
        {
            if (string.Equals(ps[i].Name, name, StringComparison.OrdinalIgnoreCase)) return args[i];
        }

        for (var i = 0; i < ps.Length && i < args.Length; i++)
        {
            if ((ps[i].Name ?? "").Contains(name, StringComparison.OrdinalIgnoreCase)) return args[i];
        }

        return null;
    }

    /// <summary>参数里第一个某种类型的值。</summary>
    public static T? ArgOf<T>(object?[] args) where T : class => args.OfType<T>().FirstOrDefault();

    public static string Describe(MethodInfo m) =>
        $"{m.Name}({string.Join(", ", m.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"))}) -> {m.ReturnType.Name}";
}
