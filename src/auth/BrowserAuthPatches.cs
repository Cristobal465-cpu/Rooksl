using System;
using GooglePlayGames;
using GooglePlayGames.Android;
using GooglePlayGames.BasicApi;
using HarmonyLib;

namespace HydraMenu.auth
{
	internal static class BrowserAuthPatches
	{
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
			try
			{
				return GameInfo.WebClientIdInitialized() ? GameInfo.UnescapedWebClientId : "no_init";
			}
			catch (Exception ex)
			{
				return $"err:{ex.Message}";
			}
		}

		private static void TryInjectIntoAndroidClient(PlayGamesPlatform instance)
		{
			if (instance == null || instance.mClient == null)
			{
				Hydra.Log.LogWarning("[BrowserAuth] PlayGamesPlatform.mClient es null.");
				return;
			}

			AndroidClient androidClient = instance.mClient.TryCast<AndroidClient>();
			if (androidClient == null)
			{
				Hydra.Log.LogWarning($"[BrowserAuth] mClient no es AndroidClient (tipo: {instance.mClient.GetIl2CppType().Name}).");
				return;
			}

			Hydra.Log.LogInfo($"[BrowserAuth] mAuthState anterior: {androidClient.mAuthState}");
			androidClient.mAuthState = AndroidClient.AuthState.Authenticated;

			AndroidTokenClient tokenClient = androidClient.mTokenClient;
			if (tokenClient == null)
			{
				Hydra.Log.LogWarning("[BrowserAuth] androidClient.mTokenClient es null.");
				return;
			}

			Hydra.Log.LogInfo(
				$"[BrowserAuth] TokenClient flags: reqIdToken={tokenClient.requestIdToken}, " +
				$"reqAuthCode={tokenClient.requestAuthCode}, reqEmail={tokenClient.requestEmail}, " +
				$"webClientId='{tokenClient.webClientId}'"
			);

			if (tokenClient.requestIdToken) tokenClient.idToken = BrowserAuth.CachedToken;
			if (tokenClient.requestAuthCode) tokenClient.authCode = BrowserAuth.CachedToken;

			if (!tokenClient.requestIdToken && !tokenClient.requestAuthCode)
			{
				Hydra.Log.LogWarning("[BrowserAuth] Ningun flag activo; inyectando en idToken y authCode por si acaso.");
				tokenClient.idToken = BrowserAuth.CachedToken;
				tokenClient.authCode = BrowserAuth.CachedToken;
			}
		}

		[HarmonyPatch(
			typeof(PlayGamesPlatform),
			nameof(PlayGamesPlatform.Authenticate),
			new[] { typeof(SignInInteractivity), typeof(Il2CppSystem.Action<SignInStatus>) }
		)]
		private static class PlayGamesPlatform_Authenticate_Patch
		{
			private static bool Prefix(
				PlayGamesPlatform __instance,
				SignInInteractivity signInInteractivity,
				Il2CppSystem.Action<SignInStatus> callback)
			{
				Hydra.Log.LogInfo(
					$"[BrowserAuth] Authenticate({signInInteractivity}) | HasToken={BrowserAuth.HasToken} | GameInfo.WebClientId='{SafeWebClientId()}'"
				);

				if (!BrowserAuth.HasToken) return true;

				Hydra.Log.LogInfo($"[BrowserAuth] Token cargado: {DescribeToken(BrowserAuth.CachedToken)}");
				TryInjectIntoAndroidClient(__instance);

				try
				{
					callback?.Invoke(SignInStatus.Success);
				}
				catch (Exception ex)
				{
					Hydra.Log.LogError($"[BrowserAuth] Error al invocar callback de Authenticate: {ex}");
					return true;
				}

				return false;
			}
		}

		[HarmonyPatch(typeof(PlayGamesPlatform), nameof(PlayGamesPlatform.IsAuthenticated))]
		private static class PlayGamesPlatform_IsAuthenticated_Patch
		{
			private static bool Prefix(ref bool __result)
			{
				if (!BrowserAuth.HasToken) return true;
				__result = true;
				return false;
			}
		}

		[HarmonyPatch(typeof(PlayGamesPlatform), nameof(PlayGamesPlatform.GetIdToken))]
		private static class PlayGamesPlatform_GetIdToken_Patch
		{
			private static bool Prefix(ref string __result)
			{
				if (!BrowserAuth.HasToken) return true;
				Hydra.Log.LogInfo("[BrowserAuth] PlayGamesPlatform.GetIdToken() interceptado.");
				__result = BrowserAuth.CachedToken;
				return false;
			}
		}

		[HarmonyPatch(typeof(PlayGamesPlatform), nameof(PlayGamesPlatform.GetServerAuthCode))]
		private static class PlayGamesPlatform_GetServerAuthCode_Patch
		{
			private static bool Prefix(ref string __result)
			{
				if (!BrowserAuth.HasToken) return true;
				Hydra.Log.LogInfo("[BrowserAuth] PlayGamesPlatform.GetServerAuthCode() interceptado.");
				__result = BrowserAuth.CachedToken;
				return false;
			}
		}

		[HarmonyPatch(typeof(AndroidClient), nameof(AndroidClient.IsAuthenticated))]
		private static class AndroidClient_IsAuthenticated_Patch
		{
			private static bool Prefix(ref bool __result)
			{
				if (!BrowserAuth.HasToken) return true;
				__result = true;
				return false;
			}
		}

		[HarmonyPatch(typeof(AndroidClient), nameof(AndroidClient.GetIdToken))]
		private static class AndroidClient_GetIdToken_Patch
		{
			private static bool Prefix(ref string __result)
			{
				if (!BrowserAuth.HasToken) return true;
				Hydra.Log.LogInfo("[BrowserAuth] AndroidClient.GetIdToken() interceptado.");
				__result = BrowserAuth.CachedToken;
				return false;
			}
		}

		[HarmonyPatch(typeof(AndroidClient), nameof(AndroidClient.GetServerAuthCode))]
		private static class AndroidClient_GetServerAuthCode_Patch
		{
			private static bool Prefix(ref string __result)
			{
				if (!BrowserAuth.HasToken) return true;
				Hydra.Log.LogInfo("[BrowserAuth] AndroidClient.GetServerAuthCode() interceptado.");
				__result = BrowserAuth.CachedToken;
				return false;
			}
		}

		[HarmonyPatch(typeof(AndroidTokenClient), nameof(AndroidTokenClient.DoFetchToken))]
		private static class AndroidTokenClient_DoFetchToken_Patch
		{
			private static void Prefix(AndroidTokenClient __instance, bool silent)
			{
				Hydra.Log.LogInfo(
					$"[BrowserAuth] DoFetchToken(silent={silent}) | reqIdToken={__instance.requestIdToken}, " +
					$"reqAuthCode={__instance.requestAuthCode}, reqEmail={__instance.requestEmail}, " +
					$"webClientId='{__instance.webClientId}'"
				);
			}
		}

		[HarmonyPatch(typeof(AndroidTokenClient), nameof(AndroidTokenClient.GetIdToken))]
		private static class AndroidTokenClient_GetIdToken_Patch
		{
			private static bool Prefix(ref string __result)
			{
				if (!BrowserAuth.HasToken) return true;
				Hydra.Log.LogInfo("[BrowserAuth] AndroidTokenClient.GetIdToken() interceptado.");
				__result = BrowserAuth.CachedToken;
				return false;
			}
		}

		[HarmonyPatch(typeof(AndroidTokenClient), nameof(AndroidTokenClient.GetAuthCode))]
		private static class AndroidTokenClient_GetAuthCode_Patch
		{
			private static bool Prefix(ref string __result)
			{
				if (!BrowserAuth.HasToken) return true;
				Hydra.Log.LogInfo("[BrowserAuth] AndroidTokenClient.GetAuthCode() interceptado.");
				__result = BrowserAuth.CachedToken;
				return false;
			}
		}

		[HarmonyPatch(typeof(EOSManager), nameof(EOSManager.LoginWithCorrectPlatform))]
		private static class EOSManager_LoginWithCorrectPlatform_Patch
		{
			private static void Prefix(EOSManager __instance)
			{
				Hydra.Log.LogInfo($"[BrowserAuth] EOSManager.LoginWithCorrectPlatform() | HasToken={BrowserAuth.HasToken}");
				if (BrowserAuth.HasToken)
				{
					__instance.platformAuthToken = BrowserAuth.CachedToken;
				}
			}
		}

		[HarmonyPatch(typeof(EOSManager), nameof(EOSManager.GetPlatformAuthToken))]
		private static class EOSManager_GetPlatformAuthToken_Patch
		{
			private static bool Prefix(EOSManager __instance, ref string __result)
			{
				if (!BrowserAuth.HasToken) return true;
				Hydra.Log.LogInfo("[BrowserAuth] EOSManager.GetPlatformAuthToken() interceptado.");
				__instance.platformAuthToken = BrowserAuth.CachedToken;
				__result = BrowserAuth.CachedToken;
				return false;
			}
		}

		[HarmonyPatch(typeof(EOSManager), nameof(EOSManager.OnGoogleAuthenticated))]
		private static class EOSManager_OnGoogleAuthenticated_Patch
		{
			private static void Prefix(SignInStatus result)
			{
				Hydra.Log.LogInfo($"[BrowserAuth] EOSManager.OnGoogleAuthenticated({result})");
			}
		}

		[HarmonyPatch(typeof(AccountManager), nameof(AccountManager.SignInFail))]
		private static class AccountManager_SignInFail_Patch
		{
			private static void Prefix(EOSManager.EOS_ERRORS error)
			{
				Hydra.Log.LogWarning($"[BrowserAuth] AccountManager.SignInFail({error})");
			}
		}
	}
}
