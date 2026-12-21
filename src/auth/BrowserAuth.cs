using BepInEx;
using System;
using System.IO;
using UnityEngine;

namespace HydraMenu.auth
{
	internal static class BrowserAuth
	{
		public const string LoginUrl = "https://accounts.innersloth.com";

		private static string TokenFilePath
		{
			get { return Path.Combine(Paths.ConfigPath, "HydraMenu_token.txt"); }
		}

		public static string CachedToken { get; private set; } = string.Empty;

		public static bool HasToken
		{
			get { return !string.IsNullOrWhiteSpace(CachedToken); }
		}

		public static void OpenBrowserLogin()
		{
			try
			{
				Application.OpenURL(LoginUrl);
				Hydra.Log.LogInfo("[BrowserAuth] Abriendo login en el navegador...");
			}
			catch (Exception ex)
			{
				Hydra.Log.LogError($"[BrowserAuth] No se pudo abrir el navegador: {ex.Message}");
			}
		}

		public static string ReadClipboard()
		{
			try
			{
				return GUIUtility.systemCopyBuffer ?? string.Empty;
			}
			catch (Exception ex)
			{
				Hydra.Log.LogError($"[BrowserAuth] No se pudo leer el portapapeles: {ex.Message}");
				return string.Empty;
			}
		}

		public static string ExtractToken(string input)
		{
			if (string.IsNullOrWhiteSpace(input)) return string.Empty;

			string cleaned = input.Trim();

			// URL completa con parámetros (?store=google&token=...)
			int queryStart = cleaned.IndexOf('?');
			if (queryStart >= 0 && queryStart + 1 < cleaned.Length)
			{
				string query = cleaned.Substring(queryStart + 1);
				int hashIndex = query.IndexOf('#');
				if (hashIndex >= 0)
				{
					query = query.Substring(0, hashIndex);
				}

				string[] parts = query.Split('&');
				foreach (string part in parts)
				{
					if (part.StartsWith("token=", StringComparison.OrdinalIgnoreCase))
					{
						string rawValue = part.Substring("token=".Length).Trim();
						try
						{
							return Uri.UnescapeDataString(rawValue);
						}
						catch
						{
							return rawValue;
						}
					}
				}
			}

			// Fragmento pegado directo ("token=...")
			if (cleaned.StartsWith("token=", StringComparison.OrdinalIgnoreCase))
			{
				string rawValue = cleaned.Substring("token=".Length).Trim();
				int ampIndex = rawValue.IndexOf('&');
				if (ampIndex >= 0)
				{
					rawValue = rawValue.Substring(0, ampIndex);
				}

				try
				{
					return Uri.UnescapeDataString(rawValue);
				}
				catch
				{
					return rawValue;
				}
			}

			// Token plano (sin URL ni espacios)
			if (!cleaned.Contains("://") && !cleaned.Contains(" "))
			{
				return cleaned;
			}

			return string.Empty;
		}

		public static bool SaveFromInput(string input)
		{
			string token = ExtractToken(input);
			if (string.IsNullOrWhiteSpace(token))
			{
				Hydra.Log.LogWarning("[BrowserAuth] No se encontró un parámetro token= válido en el texto pegado.");
				return false;
			}

			try
			{
				string dir = Path.GetDirectoryName(TokenFilePath);
				if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
				{
					Directory.CreateDirectory(dir);
				}

				File.WriteAllText(TokenFilePath, token);
				CachedToken = token;
				Hydra.Log.LogInfo($"[BrowserAuth] Token guardado correctamente (longitud: {token.Length}).");
				return true;
			}
			catch (Exception ex)
			{
				Hydra.Log.LogError($"[BrowserAuth] Error al guardar el token: {ex.Message}");
				return false;
			}
		}

		public static bool LoadToken()
		{
			try
			{
				if (!File.Exists(TokenFilePath))
				{
					CachedToken = string.Empty;
					Hydra.Log.LogInfo("[BrowserAuth] No hay token guardado aún.");
					return false;
				}

				string token = File.ReadAllText(TokenFilePath).Trim();
				if (string.IsNullOrWhiteSpace(token))
				{
					CachedToken = string.Empty;
					return false;
				}

				CachedToken = token;
				Hydra.Log.LogInfo($"[BrowserAuth] Token cargado (longitud: {token.Length}).");
				return true;
			}
			catch (Exception ex)
			{
				Hydra.Log.LogError($"[BrowserAuth] Error al cargar el token: {ex.Message}");
				return false;
			}
		}

		public static void ClearToken()
		{
			CachedToken = string.Empty;
			try
			{
				if (File.Exists(TokenFilePath))
				{
					File.Delete(TokenFilePath);
				}

				Hydra.Log.LogInfo("[BrowserAuth] Token eliminado.");
			}
			catch (Exception ex)
			{
				Hydra.Log.LogError($"[BrowserAuth] Error al eliminar el token: {ex.Message}");
			}
		}
	}
}
