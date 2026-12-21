using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

namespace HydraMenu.modules.debug
{
    [HarmonyPatch]
    public static class EOSFlowTrace
    {
        private static readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("EOSFlowTrace");        
        private static readonly string[] TrackedMethods =
        {
            "StartInitialLoginFlow",
            "InitializePlatformImpl",
            "AuthWithCorrectPlatformImpl",
            "LoginWithCorrectPlatformImpl",
            "LoginSilentlyImpl",
            "RetryAuthAndLoginImpl",
            "OnGoogleAuthenticated",
            "BeginLoginFlowWithPlatform",
            "BeginLoginFlowWithDeviceID",
            "StartTempAccountFlow",
            "LoginWithDeviceID",
            "EOSConnectPlatformLoginCallback",
            "EOSConnectPlatformSilentLoginCallback",
            "EndFinalPartsOfLoginFlowFullAccount",
            "EndFinalPartsOfLoginFlowTempAccount",
            "EndFinalPartsOfLoginFlowOffline",
            "PlayOffline",
            "ContinueInOfflineMode",
            "DumpEGSPluginLogs"
        };

        private static readonly string[] TrackedState =
        {
            "platformInitialized",
            "loginFlowFinished",
            "silentLoginFailed",
            "userId",
            "deviceIDuserID",
            "ProductUserId",
            "friendCode",
            "isKWSMinor"
        };

        static IEnumerable<MethodBase> TargetMethods()
        {
            const BindingFlags flags =
                BindingFlags.Instance | BindingFlags.Static |
                BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.DeclaredOnly;

            foreach (var name in TrackedMethods)
            {
                var matches = typeof(EOSManager).GetMethods(flags)
                    .Where(m => m.Name == name)
                    .ToList();

                if (matches.Count == 0)
                {
                    Log.LogWarning($"[EOS] No encontrado: {name}");
                    continue;
                }

                foreach (var m in matches)
                {
                    var sig = string.Join(", ", m.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"));
                    Log.LogInfo($"[EOS-SIG] {m.ReturnType.Name} {m.Name}({sig}) [static={m.IsStatic}]");
                    yield return m;
                }
            }
        }

        static void Prefix(object __instance, MethodBase __originalMethod)
        {
            Log.LogInfo($"=> {__originalMethod.Name} | {Snapshot(__instance)}");
        }

        static void Postfix(object __instance, MethodBase __originalMethod)
        {
            Log.LogInfo($"<= {__originalMethod.Name} | {Snapshot(__instance)}");
        }

        private static string Snapshot(object instance)
        {
            if (instance == null) return "static";

            var parts = new List<string>(TrackedState.Length);
            foreach (var name in TrackedState)
            {
                parts.Add($"{name}={SafeRead(instance, name)}");
            }
            return string.Join(", ", parts);
        }

        private static string SafeRead(object instance, string memberName)
        {
            const BindingFlags flags =
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            try
            {
                var type = instance.GetType();
                // En Il2CppInterop los campos nativos suelen exponerse como propiedades
                var prop = type.GetProperty(memberName, flags);
                if (prop != null && prop.CanRead)
                    return prop.GetValue(instance)?.ToString() ?? "null";

                var field = type.GetField(memberName, flags);
                if (field != null)
                    return field.GetValue(instance)?.ToString() ?? "null";

                return "?";
            }
            catch (Exception ex)
            {
                return $"err:{ex.GetType().Name}";
            }
        }
    }
}
