using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace HydraMenu.auth
{
	internal static class BrowserAuthPatches
	{
		private static Type _gameInfoType;
		private static Type _androidClientType;
		private static Type _authStateType;
		private static Type _signInStatusType;
		private const bool SkipKwsPermissions = false; // Cambia a true si sigue cerrándose sin EOSFlowTrace		

		public static void Apply(Harmony harmony)
		{
			if (harmony == null)
			{
				Hydra.Log.LogError("[BrowserAuth] No se pueden aplicar parches: instancia Harmony es null.");
				return;
			}

			Assembly gameAsm = typeof(EOSManager).Assembly;

			_gameInfoType = ResolveType(gameAsm, "GooglePlayGames.GameInfo");
			Type pgpType = ResolveType(gameAsm, "GooglePlayGames.PlayGamesPlatform");
			_androidClientType = ResolveType(gameAsm, "GooglePlayGames.Android.AndroidClient");
			_authStateType = ResolveType(gameAsm, "GooglePlayGames.Android.AndroidClient+AuthState");
			Type tokenClientType = ResolveType(gameAsm, "GooglePlayGames.Android.AndroidTokenClient");
			_signInStatusType = ResolveType(gameAsm, "GooglePlayGames.BasicApi.SignInStatus");

			Hydra.Log.LogInfo(
				$"[BrowserAuth] Tipos GPGS: GameInfo={_gameInfoType != null}, " +
				$"PlayGamesPlatform={pgpType != null}, AndroidClient={_androidClientType != null}, " +
				$"AuthState={_authStateType != null}, AndroidTokenClient={tokenClientType != null}, " +
				$"SignInStatus={_signInStatusType != null}"
			);

			// Parches base (siempre presentes en Steam y Android)
			TryPatchPrefix(
				harmony,
				AccessTools.Method(typeof(EOSManager), nameof(EOSManager.LoginWithCorrectPlatform)),
				nameof(LoginWithCorrectPlatform_Prefix),
				"EOSManager.LoginWithCorrectPlatform"
			);
			TryPatchPrefix(
				harmony,
				AccessTools.Method(typeof(EOSManager), nameof(EOSManager.GetPlatformAuthToken)),
				nameof(GetPlatformAuthToken_Prefix),
				"EOSManager.GetPlatformAuthToken"
			);
				TryPatchPrefix(
				harmony,
				AccessTools.Method(typeof(EOSManager), "OnGoogleAuthenticated"),
				nameof(OnGoogleAuthenticated_Prefix),
				"EOSManager.OnGoogleAuthenticated"
			);			
			TryPatchPrefix(
				harmony,
				AccessTools.Method(typeof(AccountManager), nameof(AccountManager.SignInFail)),
				nameof(SignInFail_Prefix),
				"AccountManager.SignInFail"
			);
            TryPatchPrefix(
                harmony,
                AccessTools.Method(typeof(EOSManager), "QueryKWSPermissions"),
                nameof(QueryKWSPermissions_Prefix),
                "EOSManager.QueryKWSPermissions"
			);

			// Parches de GooglePlayGames (resueltos en ejecucion en Android)
			if (pgpType != null)
			{
				MethodInfo authMethod = pgpType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
					.FirstOrDefault(m =>
					{
						if (m.Name != "Authenticate") return false;
						ParameterInfo[] p = m.GetParameters();
						return p.Length == 2
							&& p[0].ParameterType.Name == "SignInInteractivity"
							&& p[1].ParameterType.Name.StartsWith("Action`1", StringComparison.Ordinal);
					});

				TryPatchPrefix(harmony, authMethod, nameof(Authenticate_Prefix), "PlayGamesPlatform.Authenticate");
				TryPatchPrefix(harmony, AccessTools.Method(pgpType, "IsAuthenticated"), nameof(ReturnTrue_Prefix), "PlayGamesPlatform.IsAuthenticated");
				TryPatchPrefix(harmony, AccessTools.Method(pgpType, "GetIdToken"), nameof(ReturnToken_Prefix), "PlayGamesPlatform.GetIdToken");
				TryPatchPrefix(harmony, AccessTools.Method(pgpType, "GetServerAuthCode"), nameof(ReturnToken_Prefix), "PlayGamesPlatform.GetServerAuthCode");
			}

			if (_androidClientType != null)
			{
				TryPatchPrefix(harmony, AccessTools.Method(_androidClientType, "IsAuthenticated"), nameof(ReturnTrue_Prefix), "AndroidClient.IsAuthenticated");
				TryPatchPrefix(harmony, AccessTools.Method(_androidClientType, "GetIdToken"), nameof(ReturnToken_Prefix), "AndroidClient.GetIdToken");
				TryPatchPrefix(harmony, AccessTools.Method(_androidClientType, "GetServerAuthCode"), nameof(ReturnToken_Prefix), "AndroidClient.GetServerAuthCode");
			}

			if (tokenClientType != null)
			{
				TryPatchPrefix(harmony, AccessTools.Method(tokenClientType, "DoFetchToken"), nameof(DoFetchToken_Prefix), "AndroidTokenClient.DoFetchToken");
				TryPatchPrefix(harmony, AccessTools.Method(tokenClientType, "GetIdToken"), nameof(ReturnToken_Prefix), "AndroidTokenClient.GetIdToken");
				TryPatchPrefix(harmony, AccessTools.Method(tokenClientType, "GetAuthCode"), nameof(ReturnToken_Prefix), "AndroidTokenClient.GetAuthCode");
			}
		}

		private static Type ResolveType(Assembly primaryAsm, string fullName)
		{
			return primaryAsm?.GetType(fullName) ?? AccessTools.TypeByName(fullName);
		}

		private static void TryPatchPrefix(Harmony harmony, MethodInfo target, string prefixName, string label)
		{
			if (target == null)
			{
				Hydra.Log.LogWarning($"[BrowserAuth] Metodo no encontrado (se omite): {label}");
				return;
			}

			try
			{
				HarmonyMethod prefix = new HarmonyMethod(typeof(BrowserAuthPatches), prefixName);
				harmony.Patch(target, prefix: prefix);
				Hydra.Log.LogInfo($"[BrowserAuth] Parche aplicado: {label}");
			}
			catch (Exception ex)
			{
				Hydra.Log.LogError($"[BrowserAuth] Error al parchear {label}: {ex.Message}");
			}
		}

		private static object GetMemberValue(object target, string name)
		{
			if (target == null) return null;
			Type t = target.GetType();
			PropertyInfo prop = AccessTools.Property(t, name);
			if (prop != null) return prop.GetValue(target);
			FieldInfo field = AccessTools.Field(t, name);
			return field?.GetValue(target);
		}

		private static void SetMemberValue(object target, string name, object value)
		{
			if (target == null) return;
			Type t = target.GetType();
			PropertyInfo prop = AccessTools.Property(t, name);
			if (prop != null && prop.CanWrite)
			{
				prop.SetValue(target, value);
				return;
			}
			FieldInfo field = AccessTools.Field(t, name);
			field?.SetValue(target, value);
		}

		private static object TryCastIl2Cpp(object obj, Type targetType)
		{
			if (obj == null || targetType == null) return null;
			if (targetType.IsInstanceOfType(obj)) return obj;

			MethodInfo tryCastDef = obj.GetType()
				.GetMethods(BindingFlags.Public | BindingFlags.Instance)
				.FirstOrDefault(m => m.Name == "TryCast" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);

			return tryCastDef?.MakeGenericMethod(targetType).Invoke(obj, null);
		}

		private static string DescribeToken(string token)
		{
			if (string.IsNullOrWhiteSpace(token)) return "vacio";
			int dots = token.Split('.').Length - 1;
			bool looksLikeJwt = dots == 2 && token.StartsWith("eyJ", StringComparison.Ordinal);
			string prefix = token.Length > 10 ? token.Substring(0, 10) : token;
			return $"len={token.Length}, dots={dots}, jwt={looksLikeJwt}, prefix='{prefix}...'";
		}

		private static string SafeWebClientId()
		{
			if (_gameInfoType == null) return "tipo_no_encontrado";
			try
			{
				MethodInfo initMethod = AccessTools.Method(_gameInfoType, "WebClientIdInitialized");
				bool initialized = initMethod != null && (bool)(initMethod.Invoke(null, null) ?? false);
				if (!initialized) return "no_init";

				PropertyInfo prop = AccessTools.Property(_gameInfoType, "UnescapedWebClientId");
				if (prop != null) return prop.GetValue(null) as string ?? "null";

				FieldInfo field = AccessTools.Field(_gameInfoType, "UnescapedWebClientId");
				return field?.GetValue(null) as string ?? "null";
			}
			catch (Exception ex)
			{
				return $"err:{ex.Message}";
			}
		}

		private static void TryInjectIntoAndroidClient(object instance)
		{
			try
			{
				object rawClient = GetMemberValue(instance, "mClient");
				if (rawClient == null)
				{
					Hydra.Log.LogWarning("[BrowserAuth] PlayGamesPlatform.mClient es null.");
					return;
				}

				object androidClient = TryCastIl2Cpp(rawClient, _androidClientType);
				if (androidClient == null)
				{
					Hydra.Log.LogWarning($"[BrowserAuth] mClient no es AndroidClient (tipo: {rawClient.GetType().Name}).");
					return;
				}

				object prevState = GetMemberValue(androidClient, "mAuthState");
				Hydra.Log.LogInfo($"[BrowserAuth] mAuthState anterior: {prevState}");

				if (_authStateType != null)
				{
					object authenticated = Enum.Parse(_authStateType, "Authenticated");
					SetMemberValue(androidClient, "mAuthState", authenticated);
				}

				object tokenClient = GetMemberValue(androidClient, "mTokenClient");
				if (tokenClient == null)
				{
					Hydra.Log.LogWarning("[BrowserAuth] androidClient.mTokenClient es null.");
					return;
				}

				bool reqIdToken = Convert.ToBoolean(GetMemberValue(tokenClient, "requestIdToken") ?? false);
				bool reqAuthCode = Convert.ToBoolean(GetMemberValue(tokenClient, "requestAuthCode") ?? false);
				bool reqEmail = Convert.ToBoolean(GetMemberValue(tokenClient, "requestEmail") ?? false);
				string webClientId = GetMemberValue(tokenClient, "webClientId") as string ?? "";

				Hydra.Log.LogInfo(
					$"[BrowserAuth] TokenClient flags: reqIdToken={reqIdToken}, " +
					$"reqAuthCode={reqAuthCode}, reqEmail={reqEmail}, " +
					$"webClientId='{webClientId}'"
				);

				if (reqIdToken) SetMemberValue(tokenClient, "idToken", BrowserAuth.CachedToken);
				if (reqAuthCode) SetMemberValue(tokenClient, "authCode", BrowserAuth.CachedToken);

				if (!reqIdToken && !reqAuthCode)
				{
					Hydra.Log.LogWarning("[BrowserAuth] Ningun flag activo; inyectando en idToken y authCode por si acaso.");
					SetMemberValue(tokenClient, "idToken", BrowserAuth.CachedToken);
					SetMemberValue(tokenClient, "authCode", BrowserAuth.CachedToken);
				}
			}
			catch (Exception ex)
			{
				Hydra.Log.LogError($"[BrowserAuth] Error al inyectar en AndroidClient/TokenClient: {ex}");
			}
		}

		private static bool Authenticate_Prefix(object __instance, object[] __args)
		{
			object interactivity = (__args != null && __args.Length > 0) ? __args[0] : "desconocido";
			object callback = (__args != null && __args.Length > 1) ? __args[1] : null;

			Hydra.Log.LogInfo(
				$"[BrowserAuth] Authenticate({interactivity}) | HasToken={BrowserAuth.HasToken} | GameInfo.WebClientId='{SafeWebClientId()}'"
			);

			if (!BrowserAuth.HasToken) return true;

			Hydra.Log.LogInfo($"[BrowserAuth] Token cargado: {DescribeToken(BrowserAuth.CachedToken)}");
			TryInjectIntoAndroidClient(__instance);
			Hydra.Log.LogInfo($"[BrowserAuth] JWT meta: {DescribeJwtMeta(BrowserAuth.CachedToken)}");
			
			try
			{
				if (callback == null || _signInStatusType == null)
				{
					Hydra.Log.LogWarning("[BrowserAuth] Callback o SignInStatus es null.");
					return true;
				}

				MethodInfo invokeMethod = callback.GetType().GetMethod("Invoke", new[] { _signInStatusType })
					?? callback.GetType().GetMethod("Invoke");

				if (invokeMethod == null)
				{
					Hydra.Log.LogError("[BrowserAuth] No se encontro Invoke en el callback de Authenticate.");
					return true;
				}

				object successValue = Enum.Parse(_signInStatusType, "Success");
				invokeMethod.Invoke(callback, new[] { successValue });
			}
			catch (Exception ex)
			{
				Hydra.Log.LogError($"[BrowserAuth] Error al invocar callback de Authenticate: {ex}");
				return true;
			}

			return false;
		}

		private static bool ReturnTrue_Prefix(ref bool __result)
		{
			if (!BrowserAuth.HasToken) return true;
			__result = true;
			return false;
		}

		private static bool ReturnToken_Prefix(MethodBase __originalMethod, ref string __result)
		{
			if (!BrowserAuth.HasToken) return true;
			Hydra.Log.LogInfo($"[BrowserAuth] {__originalMethod.DeclaringType?.Name}.{__originalMethod.Name}() interceptado.");
			__result = BrowserAuth.CachedToken;
			return false;
		}

		private static void DoFetchToken_Prefix(object __instance, bool silent)
		{
			bool reqIdToken = Convert.ToBoolean(GetMemberValue(__instance, "requestIdToken") ?? false);
			bool reqAuthCode = Convert.ToBoolean(GetMemberValue(__instance, "requestAuthCode") ?? false);
			bool reqEmail = Convert.ToBoolean(GetMemberValue(__instance, "requestEmail") ?? false);
			string webClientId = GetMemberValue(__instance, "webClientId") as string ?? "";

			Hydra.Log.LogInfo(
				$"[BrowserAuth] DoFetchToken(silent={silent}) | reqIdToken={reqIdToken}, " +
				$"reqAuthCode={reqAuthCode}, reqEmail={reqEmail}, webClientId='{webClientId}'"
			);
		}

		private static void LoginWithCorrectPlatform_Prefix(EOSManager __instance)
		{
			Hydra.Log.LogInfo($"[BrowserAuth] EOSManager.LoginWithCorrectPlatform() | HasToken={BrowserAuth.HasToken}");
			if (BrowserAuth.HasToken)
			{
				__instance.platformAuthToken = BrowserAuth.CachedToken;
			}
		}

		private static bool GetPlatformAuthToken_Prefix(EOSManager __instance, ref string __result)
		{
			if (!BrowserAuth.HasToken) return true;
			Hydra.Log.LogInfo("[BrowserAuth] EOSManager.GetPlatformAuthToken() interceptado.");
			__instance.platformAuthToken = BrowserAuth.CachedToken;
			__result = BrowserAuth.CachedToken;
			return false;
		}

		private static void OnGoogleAuthenticated_Prefix(object[] __args)
		{
			object result = (__args != null && __args.Length > 0) ? __args[0] : "desconocido";
			Hydra.Log.LogInfo($"[BrowserAuth] EOSManager.OnGoogleAuthenticated({result})");
		}

		private static void SignInFail_Prefix(EOSManager.EOS_ERRORS error)
		{
			Hydra.Log.LogWarning($"[BrowserAuth] AccountManager.SignInFail({error})");
		}

		private static object SafeGetMember(object target, string name)
{
    try { return GetMemberValue(target, name); }
    catch (Exception ex) { return $"err:{ex.GetType().Name}"; }
}

private static string SafeText(string value)
{
    if (string.IsNullOrEmpty(value)) return "empty";
    if (value.StartsWith("err:", StringComparison.Ordinal)) return value;
    return value.Length > 8 ? $"{value.Substring(0, 4)}...{value.Substring(value.Length - 4)} (len={value.Length})" : value;
}

private static string DescribeJwtMeta(string token)
{
    try
    {
        string[] parts = token.Split('.');
        if (parts.Length != 3) return "no_jwt";

        string payload = parts[1].Replace('-', '+').Replace('_', '/');
        switch (payload.Length % 4)
        {
            case 2: payload += "=="; break;
            case 3: payload += "="; break;
        }

        string json = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(payload));
        using (var doc = System.Text.Json.JsonDocument.Parse(json))
        {
            var root = doc.RootElement;
            string iss = root.TryGetProperty("iss", out var issEl) ? issEl.GetString() : "n/a";
            string expInfo = "n/a";
            if (root.TryGetProperty("exp", out var expEl) && expEl.TryGetInt64(out long exp))
            {
                long diff = exp - DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                expInfo = diff >= 0 ? $"vigente (+{diff}s)" : $"EXPIRADO ({diff}s)";
            }
            return $"iss='{iss}', exp={expInfo}";
        }
    }
    catch (Exception ex)
    {
        return $"jwt_meta_err:{ex.Message}";
    }
}

private static bool QueryKWSPermissions_Prefix(EOSManager __instance)
{
    object userIdObj = SafeGetMember(__instance, "userId");
    string puid = SafeGetMember(__instance, "ProductUserId") as string;
    string kwsId = SafeGetMember(__instance, "kwsUserId") as string;
    object isMinor = SafeGetMember(__instance, "isKWSMinor");
    string devPuid = SafeGetMember(__instance, "DeviceIDProductUserId") as string;
    object platformIface = SafeGetMember(__instance, "platformInterface");

    Hydra.Log.LogInfo(
        $"[BrowserAuth] [QueryKWSPermissions] userIdNull={userIdObj == null}, puid='{SafeText(puid)}', " +
        $"kwsId='{SafeText(kwsId)}', isMinor={isMinor}, devPuid='{SafeText(devPuid)}', platformIface={platformIface != null}"
    );

    bool invalidPuid = string.IsNullOrEmpty(puid) || puid.StartsWith("err:", StringComparison.Ordinal);
    if (SkipKwsPermissions || userIdObj == null || invalidPuid)
    {
        Hydra.Log.LogWarning("[BrowserAuth] Saltando QueryKWSPermissions para evitar cierre nativo.");
        return false;
    }

    return true;
    }
  }
}
