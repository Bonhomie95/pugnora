#!/usr/bin/env python3
"""Run the EditMode tests that need no Unity (the fight engine, career, economy and other plain C# logic) in seconds.

    python3 tools/test.py              # every [Test] in game/Assets/Tests/EditMode
    python3 tools/test.py Taunt        # only tests whose Class.Method name contains "Taunt"

It compiles with Unity's compiler (see check.py) and runs the tests on the .NET runtime that ships inside Unity.
A test that touches the Unity engine itself (meshes, PlayerPrefs, JsonUtility, audio) cannot run here: it is listed
as "needs Unity" and does not count as a failure. Plain [Test] methods only: no [TestCase], no [UnityTest].
The Unity test run stays the final word before a commit; this is the fast loop. Arithmetic is not bit-for-bit the same
as in Unity, so a test that plays hundreds of simulated fights to a statistic can land differently here:
CareerPlaythroughTests.AGoodPlayerClimbsToATitle is known to fail here and pass in Unity.
"""
import glob, os, subprocess, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check

RUNNER = r'''
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection;
static class Runner
{
    static bool Has(MethodInfo m, string attr) => m.GetCustomAttributesData().Any(c => c.AttributeType.Name == attr);
    static bool NeedsUnity(Exception e)
    {
        for (var x = e; x != null; x = x.InnerException)
            if (x is System.Security.SecurityException || x is MissingMethodException || x is EntryPointNotFoundException || x is DllNotFoundException || x is TypeLoadException
                || x is BadImageFormatException || x is FileNotFoundException && (x.Message ?? "").Contains("Unity") || (x.Message ?? "").Contains("ECall") || (x.StackTrace ?? "").Contains("at UnityEngine.")) return true;
        return false;
    }
    /// NUnit keeps the running test in a context that TestContext.WriteLine and friends read: give each test one.
    static void Context(Type t, MethodInfo m)
    {
        try
        {
            var nunit = AppDomain.CurrentDomain.GetAssemblies().First(x => x.GetName().Name == "nunit.framework");
            var kind = nunit.GetType("NUnit.Framework.Internal.TestExecutionContext");
            var context = Activator.CreateInstance(kind);
            var wrapped = Activator.CreateInstance(nunit.GetType("NUnit.Framework.Internal.MethodWrapper"), t, m);
            var test = Activator.CreateInstance(nunit.GetType("NUnit.Framework.Internal.TestMethod"), wrapped);
            kind.GetProperty("CurrentTest").SetValue(context, test);
            kind.GetProperty("CurrentResult").SetValue(context, test.GetType().GetMethod("MakeTestResult").Invoke(test, null));
            kind.GetMethod("EstablishExecutionEnvironment").Invoke(context, null);
        }
        catch (Exception e) { if (!warned) { warned = true; Console.WriteLine("note: no NUnit context (" + (e.InnerException ?? e).Message + ")"); } }
    }
    static bool warned;

    static int Main(string[] a)
    {
        foreach (var d in (Environment.GetEnvironmentVariable("PUGNORA_REF_DIRS") ?? "").Split(':'))
            if (File.Exists(Path.Combine(d, "nunit.framework.dll"))) Assembly.LoadFrom(Path.Combine(d, "nunit.framework.dll"));
        var dirs = new List<string> { Path.GetDirectoryName(Path.GetFullPath(a[0])) };
        dirs.AddRange((Environment.GetEnvironmentVariable("PUGNORA_REF_DIRS") ?? "").Split(':').Where(d => d != ""));
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string file = new AssemblyName(e.Name).Name + ".dll";
            foreach (var d in dirs) { var p = Path.Combine(d, file); if (File.Exists(p)) return Assembly.LoadFrom(p); }
            return null;
        };
        string filter = a.Length > 1 ? a[1] : "";
        int pass = 0, fail = 0, unity = 0;
        foreach (var t in Assembly.LoadFrom(a[0]).GetTypes().OrderBy(t => t.FullName))
        {
            var all = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            foreach (var m in all.Where(m => Has(m, "TestAttribute")).OrderBy(m => m.Name))
            {
                string name = t.Name + "." + m.Name;
                if (filter != "" && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                try
                {
                    Context(t, m);
                    object o = m.IsStatic ? null : Activator.CreateInstance(t);
                    foreach (var s in all.Where(x => Has(x, "SetUpAttribute"))) s.Invoke(o, null);
                    m.Invoke(o, null);
                    foreach (var s in all.Where(x => Has(x, "TearDownAttribute"))) s.Invoke(o, null);
                    pass++;
                }
                catch (Exception ex)
                {
                    var e = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                    if (e.GetType().Name == "IgnoreException" || e.GetType().Name == "InconclusiveException") { unity++; Console.WriteLine("skipped      " + name + ": " + e.Message); }
                    else if (NeedsUnity(e)) { unity++; Console.WriteLine("needs Unity  " + name); }
                    else { fail++; Console.WriteLine("FAILED       " + name + "\n    " + e.GetType().Name + ": " + (e.Message ?? "").Trim().Replace("\n", "\n    ") + "\n" + string.Join("\n", (e.StackTrace ?? "").Split('\n').Where(l => l.Contains(".cs:")).Take(4))); }
                }
            }
        }
        Console.WriteLine("tests: " + pass + " passed, " + fail + " failed, " + unity + " need Unity or were skipped");
        return fail > 0 ? 1 : 0;
    }
}
'''


def main():
    ok, out = check.build()
    if not ok: print("check: FAILED"); sys.exit(1)
    dotnet = os.path.join(check.SCRIPTING, "NetCoreRuntime/dotnet")
    core = max(glob.glob(os.path.join(check.SCRIPTING, "NetCoreRuntime/shared/Microsoft.NETCore.App/*")))
    src = os.path.join(out, "Runner.cs"); open(src, "w").write(RUNNER)
    refs = [f'-r:"{p}"' for p in glob.glob(os.path.join(core, "*.dll")) if os.path.basename(p).startswith(("System.", "netstandard", "mscorlib")) and "Native" not in p]
    rsp = os.path.join(out, "Runner.rsp")
    open(rsp, "w").write("\n".join(["-target:exe", "-nologo", "-nostdlib", "-nowarn:CS1701,CS1702", f'-out:"{os.path.join(out, "Runner.dll")}"', f'"{src}"'] + refs))
    run = subprocess.run([dotnet, os.path.join(check.SCRIPTING, "DotNetSdkRoslyn/csc.dll"), "@" + rsp], capture_output=True, text=True)
    if run.returncode != 0: print("could not build the test runner:\n" + (run.stdout + run.stderr)[-1500:]); sys.exit(1)
    version = os.path.basename(core)
    open(os.path.join(out, "Runner.runtimeconfig.json"), "w").write(
        '{"runtimeOptions":{"tfm":"net%s","framework":{"name":"Microsoft.NETCore.App","version":"%s"}}}' % (".".join(version.split(".")[:2]), version))
    library = os.path.abspath(check.LIBRARY_HOME)
    nunit = glob.glob(os.path.join(library, "Library/PackageCache/com.unity.ext.nunit*/net40/unity-custom"))
    env = dict(os.environ, PUGNORA_REF_DIRS=":".join(nunit + [os.path.join(check.SCRIPTING, "Managed/UnityEngine"), os.path.join(check.SCRIPTING, "Managed"), os.path.join(library, "Library/ScriptAssemblies")]))
    done = subprocess.run([dotnet, os.path.join(out, "Runner.dll"), os.path.join(out, "Pugnora.Tests.dll")] + sys.argv[1:2], env=env)
    sys.exit(done.returncode)


if __name__ == "__main__":
    main()
