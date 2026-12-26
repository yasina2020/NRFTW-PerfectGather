using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MelonLoader;

[assembly: MelonInfo(typeof(WorkBuddy.PerfectGather.Mod), "Perfect Gather and Fishing - Beta HF3.2", "1.0.0", "WorkBuddy")]

namespace WorkBuddy.PerfectGather
{
    /// <summary>
    /// Forces perfect results for chopping / mining / digging and fishing on the
    /// December 2026 Class System Beta (Steam build 27657695, Hotfix 3.2).
    /// Symbols come from the local Cpp2IL output generated on 2026-12-26, so they
    /// match the installed game build exactly. Type lookup is done by simple name
    /// because Il2CppInterop rewrites namespaces to "Il2CppQuantum.*".
    /// </summary>
    public class Mod : MelonMod
    {
        private const string Tag = "[PerfectGather]";

        // bool checks that must answer "yes, this is a perfect hit".
        private static readonly (string Type, string Method)[] TrueTargets =
        {
            ("ResourceGatherAPI", "IsInVisualPerfectGatherZone"),
            ("FishingAPI", "IsFishingPerfectOnTrack"),
            ("FishingAPI", "ContainsPerfectFishingFish"),
            ("PerfectGatherResultExtension", "IsSuccessful"),
        };

        // bool checks that must answer "no, this is not a miss".
        private static readonly (string Type, string Method)[] FalseTargets =
        {
            ("PerfectGatherResultExtension", "IsMissState"),
        };

        private const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic |
                                               BindingFlags.Static | BindingFlags.Instance;

        public override void OnInitializeMelon()
        {
            MelonLogger.Msg(Tag + " initializing (Class System Beta / Hotfix 3.2 build 27657695)");
            EnableBuiltInLosslessFishing();
            ApplyPatches();
            MelonLogger.Msg(Tag + " done. Verify in MelonLoader/Latest.log; search for " + Tag);
        }

        private static void ForceTrue(ref bool __result) => __result = true;
        private static void ForceFalse(ref bool __result) => __result = false;

        private static void ApplyPatches()
        {
            HarmonyLib.Harmony harmony;
            try { harmony = new HarmonyLib.Harmony("com.workbuddy.nrftw.perfectgather"); }
            catch (Exception e) { MelonLogger.Error(Tag + " Harmony setup failed: " + e); return; }

            PatchList(harmony, TrueTargets, nameof(ForceTrue), "ON");
            PatchList(harmony, FalseTargets, nameof(ForceFalse), "OFF");
        }

        private static void PatchList(HarmonyLib.Harmony harmony, (string Type, string Method)[] targets,
                                      string postfixName, string mode)
        {
            var postfix = new HarmonyLib.HarmonyMethod(
                typeof(Mod).GetMethod(postfixName, BindingFlags.Static | BindingFlags.NonPublic));
            int ok = 0, failed = 0;

            foreach (var (typeName, methodName) in targets)
            {
                var type = FindType(typeName);
                if (type == null)
                {
                    MelonLogger.Warning(Tag + " type not found: " + typeName);
                    failed++;
                    continue;
                }

                MethodInfo[] methods;
                try
                {
                    methods = type.GetMethods(AllMembers)
                                   .Where(m => m.Name == methodName && m.ReturnType == typeof(bool))
                                   .ToArray();
                }
                catch (Exception e)
                {
                    MelonLogger.Warning(Tag + " cannot enumerate " + typeName + "." + methodName + ": " + e.Message);
                    failed++;
                    continue;
                }

                if (methods.Length == 0)
                {
                    MelonLogger.Warning(Tag + " no matching bool method: " + typeName + "." + methodName);
                    failed++;
                    continue;
                }

                foreach (var m in methods)
                {
                    try
                    {
                        harmony.Patch(m, postfix: postfix);
                        ok++;
                        MelonLogger.Msg(Tag + " patched " + type.FullName + "." + methodName +
                                        " -> " + mode + " (" + m.GetParameters().Length + " params)");
                    }
                    catch (Exception e)
                    {
                        failed++;
                        MelonLogger.Warning(Tag + " patch failed " + type.FullName + "." + methodName + ": " + e.Message);
                    }
                }
            }

            MelonLogger.Msg(Tag + " " + mode + " patches: " + ok + " applied, " + failed + " failed");
        }

        /// <summary>
        /// The game ships its own debug switch _globals_.ToggleLosslessFishing, which is
        /// what the beta dev tools bind to F10 ("always catch fish with perfect result").
        /// Il2CppInterop exposes it either as a static property or a static field.
        /// </summary>
        private static void EnableBuiltInLosslessFishing()
        {
            var t = FindType("_globals_");
            if (t == null)
            {
                MelonLogger.Warning(Tag + " _globals_ not found; relying on FishingAPI patches only");
                return;
            }

            try
            {
                var prop = t.GetProperty("ToggleLosslessFishing", AllMembers);
                if (prop != null && prop.CanWrite && prop.GetSetMethod(true) != null && prop.GetSetMethod(true).IsStatic)
                {
                    prop.SetValue(null, true);
                    MelonLogger.Msg(Tag + " built-in Lossless Fishing switch ENABLED (property)");
                    return;
                }

                var field = t.GetField("ToggleLosslessFishing", AllMembers);
                if (field != null && field.IsStatic)
                {
                    field.SetValue(null, true);
                    MelonLogger.Msg(Tag + " built-in Lossless Fishing switch ENABLED (field)");
                    return;
                }

                MelonLogger.Warning(Tag + " ToggleLosslessFishing not found on " + t.FullName +
                                    "; relying on FishingAPI patches only");
            }
            catch (Exception e)
            {
                MelonLogger.Warning(Tag + " could not set ToggleLosslessFishing: " + e.Message);
            }
        }

        /// <summary>
        /// Find a Quantum type by simple name across loaded interop assemblies.
        /// Namespaces vary between "Quantum" (dummy dlls) and "Il2CppQuantum" (interop).
        /// </summary>
        private static Type FindType(string simpleName)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                string an = a.FullName ?? "";
                if (!an.ToLowerInvariant().Contains("quantum") &&
                    !an.ToLowerInvariant().Contains("forsaken")) continue;
                Type[] types;
                try { types = a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types.Where(x => x != null).ToArray(); }
                catch { continue; }

                var match = types.FirstOrDefault(x =>
                    x.Name == simpleName &&
                    ((x.Namespace ?? "").ToLowerInvariant().Contains("quantum") || simpleName == "_globals_"));
                if (match != null) return match;
            }
            return null;
        }
    }
}
