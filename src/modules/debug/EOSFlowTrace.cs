using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx.Logging;
using HarmonyLib;

namespace Hydra
{
    public static class EOSFlowTrace
    {
        // Si lo activas en true, también imprimirá mensajes Verbose/VeryVerbose del SDK de EOS.
        public static bool LogVerboseEosSdk = false;

        // En Il2CppInterop (Android ARM64), parchear métodos con parámetros `ref` (&) de EOS
        // rompe el trampoline y lanza NullReferenceException.
        public static bool PatchByRefMethods = false;        

        private const BindingFlags AllDeclared =
            BindingFlags.Public |
            BindingFlags.NonPublic |
            BindingFlags.Instance |
            BindingFlags.Static |
            BindingFlags.DeclaredOnly;

        private static ManualLogSource _log;
        private static Action<string> _extraSink;
        private static Type _eosManagerType;
        private static bool _eosStatusScanned;
        private static MemberInfo[] _eosStatusMembers = Array.Empty<MemberInfo>();

        private static readonly HashSet<string> _patchedKeys = new HashSet<string>();
        private static readonly Dictionary<Type, MemberInfo[]> _memberCache = new Dictionary<Type, MemberInfo[]>();

        [ThreadStatic]
        private static int _depth;

        private static readonly Regex JwtRegex =
            new Regex(@"eyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+", RegexOptions.Compiled);

        private static readonly Regex BearerRegex =
            new Regex(@"(?i)bearer\s+[A-Za-z0-9\-_\.=]+", RegexOptions.Compiled);

        private static readonly Regex KeyValTokenRegex =
            new Regex(@"(?i)\b(id_token|access_token|refresh_token|exchange_token|auth_token|token)\s*[:=]\s*[^\s,;""']+", RegexOptions.Compiled);

        // Métodos base confirmados de EOSManager
        private static readonly string[] CoreEosMethods =
        {
            "BeginLoginFlowWithDeviceID",
            "StartTempAccountFlow",
            "LoginWithDeviceID",
            "DeleteDeviceID",
            "EndFinalPartsOfLoginFlowTempAccount",
            "GetPlatformAuthToken",
            "ClearAuthToken"
        };

        // Pega aquí cualquier otro método que estuviera en tus 19 hooks originales de [EOS-SIG].
        private static readonly string[] ExtraCoreEosMethods =
        {
        };

        // Flujo de plataforma y errores de EOSManager (HandleEosLogging va en un hook dedicado)
        private static readonly string[] PlatformAndErrorEosMethods =
        {
            "PlatformAuthReturn",
            "LoginWithCorrectPlatform",
            "EndLoginFlowWithPlatform",
            "CreateAccountWithPlatformAuth",
            "EOSConnectCreateUserCallback",
            "AbortToMainMenuThrowError"
        };

        // Callbacks de DeviceID / cuenta temporal (exactos de esta build; abajo hay fallback por patrón)
        private static readonly string[] DeviceIdCallbackExactNames =
        {
            "LogInToDeviceIDOnStartupCallback",
            "_StartTempAccountFlow_b__173_0",
            "_LoginWithDeviceID_b__174_0",
            "_LoginWithDeviceID_b__174_1"
        };

        // Permisos KWS y cierre final
        private static readonly string[] KwsAndFinishEosMethods =
        {
            "BeginKWSPermissionsFlow",
            "QueryKWSPermissions",
            "KWSQueryPermissionsOnPlatformLoginCallback",
            "AdultPermissionsFlow",
            "FinishInitialLoginFlowAndDisplayLoginSuccess"
        };

        // Capa UI / cuenta
        private static readonly string[] AccountManagerMethods =
        {
            "SignInSuccess",
            "SignInFail",
            "PlatformSignInFail",
            "CanPlayOnline"
        };

        // Miembros de instancia de EOSManager para snapshot compacto
        private static readonly string[] EosSnapshotNames =
        {
            "platformAuthToken",
            "exchangeToken",
            "continuanceToken",
            "deviceIDuserID",
            "DeviceIDProductUserId"
        };

        private static readonly string[] SensitiveKeywords =
        {
            "token", "secret", "password", "authcode", "jwt", "credential", "ticket", "session"
        };

        private static readonly string[] IdKeywords =
        {
            "userid", "productuserid", "accountid", "deviceid", "kwsuserid"
        };

        private static readonly HashSet<string> SkippedIl2CppMembers = new HashSet<string>
        {
            "Pointer", "ObjectClass", "WasCollected", "Il2CppType"
        };

        private static readonly HashSet<string> HighlightMethods = new HashSet<string>
        {
            "AbortToMainMenuThrowError", "SignInFail", "PlatformSignInFail"
        };

        // Punto de entrada para tu fase de parches diferidos.
        // extraSink es opcional (por ejemplo, para espejar líneas hacia tu archivo patch_trace).
        public static void Install(Harmony harmony, ManualLogSource log, Action<string> extraSink = null)
        {
            _log = log;
            _extraSink = extraSink;

            if (harmony == null)
            {
                Emit(LogLevel.Error, "[EOS-SIG] Harmony es null; abortando instalación de EOSFlowTrace.");
                return;
            }

            int ok = 0;
            int fail = 0;

            _eosManagerType = AccessTools.TypeByName("EOSManager");
            if (_eosManagerType != null)
            {
                if (PatchByRefMethods)
                {
                    PatchEosSdkLogger(harmony, _eosManagerType, ref ok, ref fail);
                }
                else
                {
                    Emit(LogLevel.Info, "[EOS-SIG] SKIP (ByRef) EOSManager.HandleEosLogging");
                }

                PatchByNames(harmony, _eosManagerType, CoreEosMethods, ref ok, ref fail);
                PatchByNames(harmony, _eosManagerType, ExtraCoreEosMethods, ref ok, ref fail);
                PatchByNames(harmony, _eosManagerType, PlatformAndErrorEosMethods, ref ok, ref fail);
                PatchByNames(harmony, _eosManagerType, DeviceIdCallbackExactNames, ref ok, ref fail);
                PatchByNames(harmony, _eosManagerType, KwsAndFinishEosMethods, ref ok, ref fail);

                // Fallback por patrón si el compilador cambió los sufijos _b__173_0 / _b__174_*
                PatchClosuresByPattern(harmony, _eosManagerType, new[] { "StartTempAccountFlow", "LoginWithDeviceID" }, ref ok, ref fail);
            }
            else
            {
                Emit(LogLevel.Warning, "[EOS-SIG] Tipo no encontrado: EOSManager");
            }

            Type accountManagerType = AccessTools.TypeByName("AccountManager");
            if (accountManagerType != null)
            {
                PatchByNames(harmony, accountManagerType, AccountManagerMethods, ref ok, ref fail);
            }
            else
            {
                Emit(LogLevel.Warning, "[EOS-SIG] Tipo no encontrado: AccountManager");
            }

            Type tokenClientType = AccessTools.TypeByName("GooglePlayGames.Android.AndroidTokenClient");
            if (tokenClientType != null)
            {
                PatchByNames(harmony, tokenClientType, new[] { "DoFetchToken" }, ref ok, ref fail);
            }
            else
            {
                Emit(LogLevel.Info, "[EOS-SIG] Tipo omitido (no cargado): GooglePlayGames.Android.AndroidTokenClient");
            }

            Type playGamesType = AccessTools.TypeByName("GooglePlayGames.PlayGamesPlatform");
            if (playGamesType != null)
            {
                PatchByNames(harmony, playGamesType, new[] { "Authenticate" }, ref ok, ref fail);
            }
            else
            {
                Emit(LogLevel.Info, "[EOS-SIG] Tipo omitido (no cargado): GooglePlayGames.PlayGamesPlatform");
            }

            Emit(LogLevel.Info, "[EOS-SIG] EOSFlowTrace ampliado listo -> OK=" + ok + ", FAIL=" + fail + ", TOTAL=" + _patchedKeys.Count);
        }

        private static void PatchByNames(Harmony harmony, Type type, IEnumerable<string> names, ref int ok, ref int fail)
        {
            if (type == null || names == null) return;

            var nameSet = new HashSet<string>(names.Where(n => !string.IsNullOrWhiteSpace(n)));
            if (nameSet.Count == 0) return;

            MethodInfo[] methods;
            try
            {
                methods = type.GetMethods(AllDeclared);
            }
            catch (Exception ex)
            {
                Emit(LogLevel.Warning, "[EOS-SIG] No se pudieron listar métodos de " + type.FullName + ": " + ex.Message);
                fail++;
                return;
            }

            var foundNames = new HashSet<string>();
            foreach (MethodInfo mi in methods)
            {
                if (!nameSet.Contains(mi.Name)) continue;
                foundNames.Add(mi.Name);
                TryPatchTraceMethod(harmony, mi, ref ok, ref fail);
            }

            foreach (string missing in nameSet)
            {
                if (!foundNames.Contains(missing))
                {
                    Emit(LogLevel.Warning, "[EOS-SIG] Método no encontrado: " + type.FullName + "." + missing);
                }
            }
        }

        private static void PatchClosuresByPattern(Harmony harmony, Type ownerType, string[] parentMethodNames, ref int ok, ref int fail)
        {
            var scanTypes = new List<Type> { ownerType };
            try
            {
                scanTypes.AddRange(ownerType.GetNestedTypes(AllDeclared));
            }
            catch
            {
                // Ignorar si la inspección de tipos anidados falla en interop
            }

            foreach (Type t in scanTypes)
            {
                MethodInfo[] methods;
                try
                {
                    methods = t.GetMethods(AllDeclared);
                }
                catch
                {
                    continue;
                }

                foreach (MethodInfo mi in methods)
                {
                    if (mi.IsSpecialName || mi.IsAbstract) continue;
                    if (mi.Name.IndexOf("b__", StringComparison.Ordinal) < 0) continue;

                    bool matchesParent = parentMethodNames.Any(p =>
                        mi.Name.IndexOf(p, StringComparison.Ordinal) >= 0 ||
                        (t != ownerType && t.Name.IndexOf(p, StringComparison.Ordinal) >= 0));

                    if (!matchesParent) continue;
                    TryPatchTraceMethod(harmony, mi, ref ok, ref fail);
                }
            }
        }

        private static void PatchEosSdkLogger(Harmony harmony, Type eosType, ref int ok, ref int fail)
        {
            MethodInfo[] methods;
            try
            {
                methods = eosType.GetMethods(AllDeclared).Where(m => m.Name == "HandleEosLogging").ToArray();
            }
            catch (Exception ex)
            {
                Emit(LogLevel.Warning, "[EOS-SIG] Error buscando HandleEosLogging: " + ex.Message);
                fail++;
                return;
            }

            if (methods.Length == 0)
            {
                Emit(LogLevel.Warning, "[EOS-SIG] Método no encontrado: EOSManager.HandleEosLogging");
                return;
            }

            var prefix = new HarmonyMethod(typeof(EOSFlowTrace), nameof(EosSdkLogPrefix));
            var fallbackPostfix = new HarmonyMethod(typeof(EOSFlowTrace), nameof(EosSdkLogPostfixFallback));

            foreach (MethodInfo mi in methods)
            {
                string key = BuildMethodKey(mi);
                if (_patchedKeys.Contains(key)) continue;

                try
                {
                    harmony.Patch(mi, prefix: prefix);
                    _patchedKeys.Add(key);
                    ok++;
                    Emit(LogLevel.Info, "[EOS-SIG] OK (EOS-SDK) " + key);
                }
                catch (Exception ex1)
                {
                    try
                    {
                        harmony.Patch(mi, postfix: fallbackPostfix);
                        _patchedKeys.Add(key);
                        ok++;
                        Emit(LogLevel.Warning, "[EOS-SIG] OK fallback Postfix (EOS-SDK) " + key + " (" + ex1.Message + ")");
                    }
                    catch (Exception ex2)
                    {
                        fail++;
                        Emit(LogLevel.Error, "[EOS-SIG] FAIL (EOS-SDK) " + key + " -> " + ex2.Message);
                    }
                }
            }
        }

        private static void TryPatchTraceMethod(Harmony harmony, MethodInfo mi, ref int ok, ref int fail)
        {
            if (mi == null || mi.IsAbstract || mi.IsGenericMethodDefinition || mi.ContainsGenericParameters)
                return;

            string key = BuildMethodKey(mi);
            if (_patchedKeys.Contains(key))
                return;

            ParameterInfo[] parameters = mi.GetParameters();
            bool hasUnsupported = parameters.Any(p => p.ParameterType.IsPointer || p.ParameterType.IsByRefLike);
            bool hasOut = parameters.Any(p => p.IsOut);
            bool hasByRef = parameters.Any(p => p.ParameterType.IsByRef);

            if (hasByRef && !PatchByRefMethods)
            {
                Emit(LogLevel.Info, "[EOS-SIG] SKIP (ByRef) " + key);
                return;
            }
            
            bool canCaptureReturn =
                mi.ReturnType != typeof(void) &&
                !mi.ReturnType.IsByRef &&
                !mi.ReturnType.IsByRefLike &&
                !mi.ReturnType.IsPointer;

            var prefixNoArgs = new HarmonyMethod(typeof(EOSFlowTrace), nameof(Prefix_NoArgs));
            var prefixArg0 = new HarmonyMethod(typeof(EOSFlowTrace), nameof(Prefix_Arg0));
            var prefixArgs = new HarmonyMethod(typeof(EOSFlowTrace), nameof(Prefix_Args));
            var postfix = new HarmonyMethod(typeof(EOSFlowTrace), canCaptureReturn ? nameof(Postfix_Ret) : nameof(Postfix_Void));
            var finalizer = new HarmonyMethod(typeof(EOSFlowTrace), nameof(Finalizer_Trace));

            HarmonyMethod preferredPrefix;
            if (hasUnsupported || hasOut || parameters.Length == 0)
            {
                preferredPrefix = prefixNoArgs;
            }
            else if (parameters.Length == 1 || hasByRef)
            {
                // __0 por valor evita escribir de vuelta sobre parámetros ref en Il2CppInterop
                preferredPrefix = prefixArg0;
            }
            else
            {
                preferredPrefix = prefixArgs;
            }

            try
            {
                harmony.Patch(mi, prefix: preferredPrefix, postfix: postfix, finalizer: finalizer);
                _patchedKeys.Add(key);
                ok++;
                Emit(LogLevel.Info, "[EOS-SIG] OK " + key + " [" + preferredPrefix.method.Name + "]");
            }
            catch (Exception ex1)
            {
                if (preferredPrefix == prefixNoArgs)
                {
                    fail++;
                    Emit(LogLevel.Error, "[EOS-SIG] FAIL " + key + " -> " + ex1.Message);
                    return;
                }

                // Fallback seguro sin captura de argumentos (evita perder la traza si ARM64/HarmonyX rechaza la firma)
                try
                {
                    harmony.Patch(mi, prefix: prefixNoArgs, postfix: postfix, finalizer: finalizer);
                    _patchedKeys.Add(key);
                    ok++;
                    Emit(LogLevel.Warning, "[EOS-SIG] OK fallback sin args " + key + " (" + ex1.Message + ")");
                }
                catch (Exception ex2)
                {
                    fail++;
                    Emit(LogLevel.Error, "[EOS-SIG] FAIL " + key + " -> " + ex2.Message);
                }
            }
        }

        // -------------------- Hooks de runtime --------------------

        private static void EosSdkLogPrefix(object __0)
        {
            LogEosSdkMessage(__0);
        }

        private static void EosSdkLogPostfixFallback(object[] __args)
        {
            if (__args != null && __args.Length > 0)
                LogEosSdkMessage(__args[0]);
        }

        private static void LogEosSdkMessage(object logMsg)
        {
            try
            {
                if (logMsg == null) return;

                string levelStr = SafeToString(TryGetMemberValue(logMsg, "Level")) ?? "Unknown";
                if (!LogVerboseEosSdk && levelStr.IndexOf("Verbose", StringComparison.OrdinalIgnoreCase) >= 0)
                    return;

                string categoryStr = SafeToString(TryGetMemberValue(logMsg, "Category")) ?? "?";
                string messageStr = SafeToString(TryGetMemberValue(logMsg, "Message")) ?? "<null>";
                messageStr = Truncate(RedactText(messageStr), 400);

                LogLevel lvl = LogLevel.Info;
                if (levelStr.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    levelStr.IndexOf("Fatal", StringComparison.OrdinalIgnoreCase) >= 0)
                    lvl = LogLevel.Error;
                else if (levelStr.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0)
                    lvl = LogLevel.Warning;

                Emit(lvl, "[EOS-SDK][" + levelStr + "][" + categoryStr + "] " + messageStr);
            }
            catch (Exception ex)
            {
                Emit(LogLevel.Warning, "[EOS-SDK] Error leyendo LogMessage: " + ex.Message);
            }
        }

        private static void Prefix_NoArgs(MethodBase __originalMethod, object __instance)
        {
            LogEnter(__originalMethod, __instance, null);
        }

        private static void Prefix_Arg0(MethodBase __originalMethod, object __instance, object __0)
        {
            LogEnter(__originalMethod, __instance, new[] { __0 });
        }

        private static void Prefix_Args(MethodBase __originalMethod, object __instance, object[] __args)
        {
            LogEnter(__originalMethod, __instance, __args);
        }

        private static void Postfix_Void(MethodBase __originalMethod, object __instance)
        {
            LogExit(__originalMethod, __instance, false, null);
        }

        private static void Postfix_Ret(MethodBase __originalMethod, object __instance, object __result)
        {
            LogExit(__originalMethod, __instance, true, __result);
        }

        private static void Finalizer_Trace(MethodBase __originalMethod, Exception __exception)
        {
            try
            {
                if (__exception != null)
                {
                    string indent = new string(' ', Math.Min(_depth, 8) * 2);
                    Emit(LogLevel.Error,
                        indent + "[EOS-TRACE] !! EX " + ShortMethodName(__originalMethod) +
                        " -> " + __exception.GetType().Name + ": " + RedactText(__exception.Message));
                }
            }
            finally
            {
                _depth = Math.Max(0, _depth - 1);
            }
        }

        private static void LogEnter(MethodBase method, object instance, object[] args)
        {
            int currentDepth = _depth;
            _depth++;

            try
            {
                string indent = new string(' ', Math.Min(currentDepth, 8) * 2);
                var sb = new StringBuilder();
                sb.Append(indent).Append("[EOS-TRACE] >> ").Append(ShortMethodName(method));

                if (args != null && args.Length > 0)
                {
                    ParameterInfo[] pInfos = method.GetParameters();
                    sb.Append(" (");
                    for (int i = 0; i < args.Length; i++)
                    {
                        if (i > 0) sb.Append(", ");
                        string pName = i < pInfos.Length ? pInfos[i].Name : ("arg" + i);
                        sb.Append(pName).Append('=').Append(FormatMemberValue(pName, args[i], 0));
                    }
                    sb.Append(')');
                }

                string state = BuildEosSnapshot(instance);
                if (!string.IsNullOrEmpty(state))
                    sb.Append(" | ").Append(state);

                LogLevel lvl = HighlightMethods.Contains(method.Name) ? LogLevel.Warning : LogLevel.Info;
                        Emit(lvl, sb.ToString());
            }
            catch (Exception ex)
            {
                Emit(LogLevel.Warning, "[EOS-TRACE] Error en LogEnter(" + method.Name + "): " + ex.Message);
            }
        }

        private static void LogExit(MethodBase method, object instance, bool hasReturn, object returnValue)
        {
            try
            {
                int indentDepth = Math.Max(0, _depth - 1);
                string indent = new string(' ', Math.Min(indentDepth, 8) * 2);
                var sb = new StringBuilder();
                sb.Append(indent).Append("[EOS-TRACE] << ").Append(ShortMethodName(method));

                if (hasReturn)
                {
                    sb.Append(" ret=").Append(FormatMemberValue(method.Name, returnValue, 0));
                }

                string state = BuildEosSnapshot(instance);
                if (!string.IsNullOrEmpty(state))
                    sb.Append(" | ").Append(state);

                Emit(LogLevel.Info, sb.ToString());
            }
            catch (Exception ex)
            {
                Emit(LogLevel.Warning, "[EOS-TRACE] Error en LogExit(" + method.Name + "): " + ex.Message);
            }
        }

        // -------------------- Inspección segura y redacción --------------------

        private static string BuildEosSnapshot(object instance)
        {
            if (instance == null || _eosManagerType == null || !_eosManagerType.IsInstanceOfType(instance))
                return null;

            var parts = new List<string>();

            if (!_eosStatusScanned)
            {
                _eosStatusScanned = true;
                try
                {
                    _eosStatusMembers = GetInspectableMembers(_eosManagerType)
                        .Where(m =>
                        {
                            Type mt = GetMemberType(m);
                            return mt != null && mt.Name == "AccountLoginStatus";
                        })
                        .ToArray();
                }
                catch
                {
                    _eosStatusMembers = Array.Empty<MemberInfo>();
                }
            }

            foreach (MemberInfo m in _eosStatusMembers)
            {
                object val = ReadMember(instance, m);
                parts.Add(m.Name + "=" + SafeToString(val));
            }

            foreach (string name in EosSnapshotNames)
            {
                object val = TryGetMemberValue(instance, name);
                if (val == null)
                {
                    parts.Add(name + "=null");
                }
                else
                {
                    parts.Add(name + "=" + FormatMemberValue(name, val, 1));
                }
            }

            return parts.Count > 0 ? "state[" + string.Join(", ", parts) + "]" : null;
        }

        private static string FormatMemberValue(string memberName, object val, int depth)
        {
            if (val == null) return "null";

            if (IsSensitiveName(memberName))
                return FormatRedacted(val);

            Type t = val.GetType();

            if (t.Name == "ContinuanceToken")
                return FormatRedacted(val);

            if (val is bool || val is Enum || t.IsPrimitive)
                return SafeToString(val);

            if (IsIdName(memberName) || t.Name == "ProductUserId" || t.Name == "EpicAccountId")
                return FormatShortId(SafeToString(val));

            if (val is Delegate del)
                return "Delegate(" + SafeDelegateName(del) + ")";

            if (t.FullName != null && t.FullName.StartsWith("Il2CppSystem.Action", StringComparison.Ordinal))
                return "Il2CppAction";

            if (val is string str)
                return "\"" + Truncate(RedactText(str), 240) + "\"";

            if (t.FullName == "Epic.OnlineServices.Utf8String")
                return "\"" + Truncate(RedactText(SafeToString(val)), 240) + "\"";

            if (depth == 0 && t.Namespace != null && t.Namespace.StartsWith("Epic.OnlineServices", StringComparison.Ordinal))
            {
                MemberInfo[] members = GetInspectableMembers(t);
                if (members.Length > 0)
                {
                    var fields = new List<string>();
                    foreach (MemberInfo m in members.Take(12))
                    {
                        object mv = ReadMember(val, m);
                        fields.Add(m.Name + "=" + FormatMemberValue(m.Name, mv, depth + 1));
                    }
                    return t.Name + "{" + string.Join(", ", fields) + "}";
                }
            }

            return Truncate(RedactText(SafeToString(val)), 180);
        }

        private static MemberInfo[] GetInspectableMembers(Type t)
        {
            MemberInfo[] cached;
            if (_memberCache.TryGetValue(t, out cached))
                return cached;

            var list = new List<MemberInfo>();
            var seenNames = new HashSet<string>();

            try
            {
                foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (p.GetIndexParameters().Length > 0) continue;
                    if (!p.CanRead) continue;
                    if (SkippedIl2CppMembers.Contains(p.Name)) continue;
                    if (seenNames.Add(p.Name))
                        list.Add(p);
                }

                foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    if (f.Name.Contains("k__BackingField")) continue;
                    if (f.Name.StartsWith("NativeFieldInfoPtr_", StringComparison.Ordinal)) continue;
                    if (SkippedIl2CppMembers.Contains(f.Name)) continue;
                    if (seenNames.Add(f.Name))
                        list.Add(f);
                }
            }
            catch
            {
                // Ignorar tipos con errores de reflexión en interop
            }

            cached = list.ToArray();
            _memberCache[t] = cached;
            return cached;
        }

        private static object TryGetMemberValue(object target, string memberName)
        {
            if (target == null) return null;
            Type t = target.GetType();

            try
            {
                PropertyInfo p = t.GetProperty(memberName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (p != null && p.CanRead && p.GetIndexParameters().Length == 0)
                    return p.GetValue(target, null);

                FieldInfo f = t.GetField(memberName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null)
                    return f.GetValue(target);
            }
            catch
            {
                // Evitar romper el flujo del juego si el wrapper nativo fue liberado
            }

            return null;
        }

        private static object ReadMember(object target, MemberInfo m)
        {
            try
            {
                if (m is PropertyInfo p) return p.GetValue(target, null);
                if (m is FieldInfo f) return f.GetValue(target);
            }
            catch
            {
                return "<err>";
            }
            return null;
        }

        private static Type GetMemberType(MemberInfo m)
        {
            if (m is PropertyInfo p) return p.PropertyType;
            if (m is FieldInfo f) return f.FieldType;
            return null;
        }

        private static string FormatRedacted(object val)
        {
            if (val == null) return "null";
            string s = SafeToString(val);
            if (string.IsNullOrEmpty(s)) return "empty";
            return "<set len=" + s.Length + ">";
        }

        private static string FormatShortId(string s)
        {
            if (string.IsNullOrEmpty(s)) return "empty";
            if (s.Length <= 10) return s + " (len=" + s.Length + ")";
            return s.Substring(0, 4) + "..." + s.Substring(s.Length - 4) + " (len=" + s.Length + ")";
        }

        private static string RedactText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string r = JwtRegex.Replace(text, "[JWT-REDACTED]");
            r = BearerRegex.Replace(r, "Bearer [REDACTED]");
            r = KeyValTokenRegex.Replace(r, "$1=[REDACTED]");
            return r;
        }

        private static bool IsSensitiveName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string lower = name.ToLowerInvariant();
            return SensitiveKeywords.Any(k => lower.Contains(k));
        }

        private static bool IsIdName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string lower = name.ToLowerInvariant();
            return IdKeywords.Any(k => lower.Contains(k));
        }

        private static string SafeDelegateName(Delegate del)
        {
            try
            {
                return del.Method != null ? del.Method.Name : "<no-method>";
            }
            catch
            {
                return "<unknown>";
            }
        }

        private static string SafeToString(object val)
        {
            if (val == null) return null;
            try
            {
                return val.ToString();
            }
            catch
            {
                return "<toString-err:" + val.GetType().Name + ">";
            }
        }

        private static string Truncate(string s, int max)
        {
            if (s == null) return "null";
            return s.Length <= max ? s : s.Substring(0, max) + "...(+" + (s.Length - max) + ")";
        }

        private static string ShortMethodName(MethodBase m)
        {
            return (m.DeclaringType != null ? m.DeclaringType.Name : "?") + "." + m.Name;
        }

        private static string BuildMethodKey(MethodBase m)
        {
            string typeName = m.DeclaringType != null ? m.DeclaringType.FullName : "?";
            string ps = string.Join(",", m.GetParameters().Select(p => p.ParameterType.FullName ?? p.ParameterType.Name));
            return typeName + "::" + m.Name + "(" + ps + ")";
        }

        private static void Emit(LogLevel level, string message)
        {
            if (_log != null)
                _log.Log(level, message);

            if (_extraSink != null)
            {
                try
                {
                    _extraSink(message);
                }
                catch
                {
                    // No interrumpir el plugin si el sink externo falla
                }
            }
        }
    }
}
