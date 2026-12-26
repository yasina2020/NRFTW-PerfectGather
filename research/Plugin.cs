using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MelonLoader;

[assembly: MelonInfo(typeof(WorkBuddy.WickedSupport.Plugin),
    "Wicked Support - Class System Beta Compatibility", "1.0.0-research", "WorkBuddy")]

namespace WorkBuddy.WickedSupport
{
    /// <summary>
    /// RESEARCH ONLY - DO NOT INSTALL INTO THE GAME.
    /// Diagnostic plugin that documents (and experimentally works around) a
    /// MelonLoader 0.7.5 / Il2CppInterop 1.6.0-ci.1191 defect on the December
    /// 2026 Class System Beta. Installing this alongside the official
    /// WickedSupport.dll causes a name clash; use the official plugin instead.
    /// </summary>
    public class Plugin : MelonPlugin
    {
        private const string Tag = "[WickedSupport]";
        private static readonly string DiagFile =
            Path.Combine(Path.GetTempPath(), "nrftw-hook-diag.txt");

        private static void D(string line)
        {
            MelonLogger.Msg(Tag + " " + line);
            try { File.AppendAllText(DiagFile, line + Environment.NewLine); } catch { }
        }

        public override void OnPreSupportModule()
        {
            MelonLogger.Msg(Tag + " initializing (diagnostic build)");
            try { GuardMissingHooks(); } catch (Exception e) { MelonLogger.Error(Tag + " guard failed: " + e); }
            try { DiagnoseHook(); } catch (Exception e) { MelonLogger.Error(Tag + " diag failed: " + e); }
        }

        private static bool SkipMissingHook(object __instance)
        {
            string name = "unknown";
            try
            {
                var t = __instance?.GetType();
                var owner = t?.BaseType ?? t;
                var prop = owner?.GetProperty("TargetMethodName",
                    BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);
                name = prop?.GetValue(__instance)?.ToString() ?? t?.Name ?? "unknown";
            }
            catch { }
            MelonLogger.Warning(Tag + " optional hook not available in this build, skipping: " + name);
            return false;
        }

        private static Exception SwallowHookException(Exception __exception)
        {
            if (__exception != null)
                MelonLogger.Warning(Tag + " optional hook setup error skipped: " +
                                    __exception.GetType().Name + ": " + __exception.Message);
            return null;
        }

        private static void GuardMissingHooks()
        {
            Assembly asm = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => string.Equals(a.GetName().Name, "Il2CppInterop.Runtime",
                                                   StringComparison.OrdinalIgnoreCase));
            if (asm == null) { MelonLogger.Error(Tag + " Il2CppInterop.Runtime not loaded"); return; }

            Type hookGeneric = asm.GetType("Il2CppInterop.Runtime.Injection.Hook`1", false);
            if (hookGeneric == null) { MelonLogger.Error(Tag + " Hook<T> not found"); return; }

            var prefix = new HarmonyMethod(typeof(Plugin).GetMethod(nameof(SkipMissingHook),
                BindingFlags.Static | BindingFlags.NonPublic));
            var finalizer = new HarmonyMethod(typeof(Plugin).GetMethod(nameof(SwallowHookException),
                BindingFlags.Static | BindingFlags.NonPublic));
            var harmony = new HarmonyLib.Harmony("com.workbuddy.nrftw.wickedsupport");

            Type[] types;
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException e) { types = e.Types.Where(x => x != null).ToArray(); }

            foreach (var t in types)
            {
                Type b = t.BaseType;
                if (b == null || !b.IsGenericType) continue;
                if (b.GetGenericTypeDefinition() != hookGeneric) continue;
                MethodInfo m = b.GetMethod("TargetMethodNotFound", BindingFlags.Public | BindingFlags.Instance);
                MethodInfo apply = b.GetMethod("ApplyHook", BindingFlags.Public | BindingFlags.Instance);
                if (m == null && apply == null) continue;
                try
                {
                    if (m != null) harmony.Patch(m, prefix: prefix);
                    if (apply != null) harmony.Patch(apply, finalizer: finalizer);
                }
                catch { }
            }
        }

        // ---- diagnostic xref helpers ----
        private static Assembly s_runtime, s_common;
        private static MethodInfo s_jumpTargets;
        private static MethodInfo s_getExport;
        private static IntPtr s_base;
        private static long s_size;

        private static string A(IntPtr p)
        {
            long rva = p.ToInt64() - s_base.ToInt64();
            string inside = (rva >= 0 && rva < s_size) ? (" rva=0x" + rva.ToString("X")) : " (out of module)";
            return "0x" + p.ToInt64().ToString("X") + inside;
        }

        private static List<IntPtr> JT(IntPtr p, bool ignoreRetn = false)
        {
            var res = new List<IntPtr>();
            try
            {
                var e = (IEnumerable)s_jumpTargets.Invoke(null, new object[] { p, ignoreRetn });
                foreach (object o in e) res.Add((IntPtr)o);
            }
            catch (Exception ex) { D("  JumpTargets threw: " + ex.GetType().Name + ": " + ex.Message); }
            return res;
        }

        private static void Dump(string label, List<IntPtr> xs)
        {
            D("  " + label + " count=" + xs.Count);
            for (int i = 0; i < xs.Count && i < 40; i++)
                D("    [" + i + "] " + A(xs[i]));
        }

        /// <summary>
        /// Harmony prefix on GenericMethod_GetMethod_Unity6_Hook.FindTargetMethod.
        /// The stock Unity 6 scanner takes xrefs.Last() at level 2, which on the
        /// Class System Beta points at a small thunk with no jumps -> zero result.
        /// The correct GetGenericVirtualMethod is xrefs.First(); its first jump
        /// target is GenericMethod::GetMethod (verified by its function prologue).
        /// </summary>
        private static bool FixFindTargetMethod(object __instance, ref IntPtr __result)
        {
            try
            {
                D("==== FindTargetMethod fix ====");
                s_runtime = s_runtime ?? AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Il2CppInterop.Runtime");
                s_common = s_common ?? AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Il2CppInterop.Common");
                var xref = s_common.GetType("Il2CppInterop.Common.XrefScans.XrefScannerLowLevel", true);
                s_jumpTargets = xref.GetMethod("JumpTargets", BindingFlags.Public | BindingFlags.Static,
                    null, new[] { typeof(IntPtr), typeof(bool) }, null);
                var ih = s_runtime.GetType("Il2CppInterop.Runtime.Injection.InjectorHelpers", true);
                s_getExport = ih.GetMethod("GetIl2CppExport", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                var modField = ih.GetField("Il2CppModule", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                var mod = (ProcessModule)modField.GetValue(null);
                s_base = mod.BaseAddress;
                s_size = mod.ModuleMemorySize;

                IntPtr api = (IntPtr)s_getExport.Invoke(null, new object[] { "il2cpp_object_get_virtual_method" });
                IntPtr vm = JT(api).FirstOrDefault();
                D("  api=" + A(api) + " vm=" + A(vm));
                var lvl2 = JT(vm);
                Dump("level2", lvl2);

                foreach (var cand in lvl2)
                {
                    var lvl3 = JT(cand);
                    if (lvl3.Count == 0) continue;
                    foreach (var target in lvl3.Take(3))
                    {
                        if (!LooksLikeGetMethod(target)) continue;
                        D("  SELECTED GenericMethod::GetMethod = " + A(target));
                        __result = target;
                        D("==== fix end (resolved) ====");
                        return false; // skip the broken original
                    }
                }
                D("  no prologue match; falling through to original scanner");
            }
            catch (Exception e) { D("FIX EXCEPTION: " + e); }
            return true;
        }

        /// <summary>
        /// GenericMethod::GetMethod (3-arg Unity 6 build) starts with the same
        /// prologue as the official signature for the 2021 build:
        /// 48 89 5C 24 08 48 89 6C 24 10  (mov [rsp+8],rbx; mov [rsp+10h],rbp)
        /// </summary>
        private static bool LooksLikeGetMethod(IntPtr p)
        {
            if (p == IntPtr.Zero) return false;
            long rva = p.ToInt64() - s_base.ToInt64();
            if (rva < 0 || rva >= s_size - 32) return false;
            try
            {
                var buf = new byte[16];
                System.Runtime.InteropServices.Marshal.Copy(p, buf, 0, buf.Length);
                return buf[0] == 0x48 && buf[1] == 0x89 && buf[2] == 0x5C &&
                       buf[3] == 0x24 && buf[4] == 0x08 &&
                       buf[5] == 0x48 && buf[6] == 0x89 && buf[7] == 0x6C &&
                       buf[8] == 0x24 && buf[9] == 0x10;
            }
            catch { return false; }
        }

        private static void DiagnoseHook()
        {
            Type[] types;
            try { types = s_runtime == null ? null : s_runtime.GetTypes(); } catch { types = null; }
            s_runtime = s_runtime ?? AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "Il2CppInterop.Runtime");
            if (s_runtime == null) { MelonLogger.Error(Tag + " runtime asm missing"); return; }
            Type t = s_runtime.GetType("Il2CppInterop.Runtime.Injection.Hooks.GenericMethod_GetMethod_Unity6_Hook", false);
            if (t == null)
            {
                MelonLogger.Warning(Tag + " Unity6 hook type not present; listing hook types:");
                foreach (var x in s_runtime.GetTypes().Where(x => x.Name.Contains("GenericMethod")))
                    MelonLogger.Msg("  " + x.FullName);
                return;
            }
            MethodInfo m = t.GetMethod("FindTargetMethod", BindingFlags.Public | BindingFlags.Instance);
            if (m == null) { MelonLogger.Error(Tag + " FindTargetMethod missing"); return; }
            new HarmonyLib.Harmony("com.workbuddy.nrftw.wickedsupport.fix").Patch(m,
                prefix: new HarmonyMethod(typeof(Plugin).GetMethod(nameof(FixFindTargetMethod),
                    BindingFlags.Static | BindingFlags.NonPublic)));
            MelonLogger.Msg(Tag + " fix patch installed on " + t.Name);
        }
    }
}
