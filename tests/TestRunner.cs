using System;
using System.Collections.Generic;
using System.Reflection;

[AttributeUsage(AttributeTargets.Method)]
public class TestAttribute : Attribute { }

public static class Check
{
    public static void Equal<T>(T expected, T actual, string what = "value")
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception(what + ": expected <" + expected + "> but was <" + actual + ">");
    }

    public static void True(bool condition, string what)
    {
        if (!condition) throw new Exception(what);
    }

    public static void Sequence<T>(IList<T> expected, IList<T> actual, string what = "sequence")
    {
        string e = "[" + string.Join(" | ", expected) + "]", a = "[" + string.Join(" | ", actual) + "]";
        if (e != a) throw new Exception(what + ": expected " + e + " but was " + a);
    }
}

// Runs every public static method marked [Test] in this assembly. Exit code 1 when any fails.
public static class Program
{
    public static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        int passed = 0, failed = 0;
        foreach (Type t in Assembly.GetExecutingAssembly().GetTypes())
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (m.GetCustomAttributes(typeof(TestAttribute), false).Length == 0) continue;
                try { m.Invoke(null, null); passed++; }
                catch (TargetInvocationException ex)
                {
                    failed++;
                    Console.WriteLine("FAIL " + t.Name + "." + m.Name + ": " + ex.InnerException.Message);
                }
            }
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
