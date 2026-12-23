#!/usr/bin/env python3
"""Compile the game, its tests and the editor scripts with Unity's own compiler, without starting Unity.

    python3 tools/check.py            # a few seconds; prints "error CS..." lines and exits 1 if any

Unity can only open the project once, and a test run takes minutes. This reuses the compiler arguments Unity
wrote on its last run (Library/Bee/artifacts/*.rsp) with today's source files, so several people or agents can
check their work at the same time. It proves the code compiles, nothing more: run the Unity tests before a commit.
Needs one earlier Unity run on this machine (for Library/).
"""
import glob, os, subprocess, sys, tempfile

GAME = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "game")
# A git worktree has no Library/ of its own: point this at the main checkout's game folder to borrow its compiler arguments.
LIBRARY_HOME = os.environ.get("PUGNORA_LIBRARY_FROM", GAME)
UNITY = os.environ.get("UNITY_APP", "/Applications/Unity/Hub/Editor/6000.4.11f1/Unity.app")
SCRIPTING = os.path.join(UNITY, "Contents/Resources/Scripting")
ASSEMBLIES = [  # name, source folder, assemblies of ours it references
    ("Pugnora", "Assets/Scripts", []),
    ("Pugnora.Tests", "Assets/Tests/EditMode", ["Pugnora"]),
    ("Pugnora.PlayTests", "Assets/Tests/PlayMode", ["Pugnora"]),
    ("Assembly-CSharp-Editor", "Assets/Editor", ["Pugnora"]),
]


def newest_rsp(name):
    found = glob.glob(os.path.join(LIBRARY_HOME, "Library/Bee/artifacts/*E.dag", name + ".rsp"))
    if not found: sys.exit(f"no compiler arguments for {name}: open the project in Unity once first")
    return max(found, key=os.path.getmtime)


def build():
    """Compile everything; returns (ok, folder holding the fresh assemblies)."""
    os.chdir(GAME)
    out = tempfile.mkdtemp(prefix="pugnora-check-")
    failed = False
    for name, folder, ours in ASSEMBLIES:
        args = []
        for line in open(newest_rsp(name)).read().splitlines():
            bare = line.strip().strip('"')
            if bare.endswith(".cs") or line.startswith(("-out:", "-refout:", "-analyzer:", "-additionalfile:", "-doc:")): continue
            if line.startswith("-r:") and any(os.path.basename(line[3:].strip('"')) in (o + ".ref.dll", o + ".dll") for o in ours):
                continue   # ours: use the copy compiled a moment ago instead of Unity's last one
            if line.startswith("-r:"):   # references are written relative to the project that owns the Library
                ref = line[3:].strip('"')
                if not os.path.isabs(ref): line = f'-r:"{os.path.join(os.path.abspath(LIBRARY_HOME), ref)}"'
            args.append(line)
        args += [f'-r:"{os.path.join(out, o + ".dll")}"' for o in ours]
        args += [f'-out:"{os.path.join(out, name + ".dll")}"', "-nologo"]
        args += [f'"{p}"' for p in sorted(glob.glob(folder + "/**/*.cs", recursive=True))]
        rsp = os.path.join(out, name + ".rsp")
        open(rsp, "w").write("\n".join(args))
        run = subprocess.run([os.path.join(SCRIPTING, "NetCoreRuntime/dotnet"), os.path.join(SCRIPTING, "DotNetSdkRoslyn/csc.dll"), "@" + rsp],
                             capture_output=True, text=True)
        errors = sorted({l for l in (run.stdout + run.stderr).splitlines() if ": error " in l})
        for e in errors: print(e)
        if errors or run.returncode != 0:
            failed = True
            if not errors: print(f"{name}: compiler exited {run.returncode}\n{(run.stdout + run.stderr)[-800:]}")
            if not ours: break   # everything else depends on the game assembly
    return not failed, out


def main():
    ok, _ = build()
    print("check: " + ("ok" if ok else "FAILED"))
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
