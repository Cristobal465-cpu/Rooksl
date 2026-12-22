using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using HydraMenu.assets;
using HydraMenu.modules;
using HydraMenu.routines;
using HydraMenu.ui;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace HydraMenu;

[BepInPlugin("com.mrd.hydramenu", "Hydra", "2.3.0.0")]
// [BepInProcess("Among Us.exe")] // Desactivado para Android
internal class Hydra : BasePlugin
{
	internal static new ManualLogSource Log;
	private static Hydra _instance;
	private static bool _componentsInitialized;
	private static bool _harmonyFailed;

	// Ajusta a 120 si tu pantalla soporta 120 Hz
	internal const int TargetFps = 90;
	private static bool _vsyncAttempted;
	private static bool _qualityApplied;

	private static readonly Harmony harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
	public static readonly ConfigManager config = new ConfigManager();

	public static MainUI mainUI;
	public static NotificationManager notifications;
	public static ModuleManager modules;
	public static RoutineManager routines;

	public override void Load()
	{
		_instance = this;
		Log = base.Log;

		// Aplicar FPS desde el primer instante al cargar el plugin
		ApplyTargetFps();

		Log.LogInfo("CHK 1: Antes de parchear OnGameLoad");
		try
		{
			harmony.CreateClassProcessor(typeof(OnGameLoad)).Patch();
		}
		catch (Exception ex)
		{
			_harmonyFailed = true;
			Log.LogError($"Error al parchear OnGameLoad: {ex}");
		}

		try
		{
			HydraMenu.auth.BrowserAuth.LoadToken();
			HydraMenu.auth.BrowserAuthPatches.Apply(harmony);
		}
		catch (Exception ex)
		{
			Log.LogError($"[BrowserAuth] Fallo al inicializar en Load(): {ex}");
		}

		Log.LogInfo($"Plugin {MyPluginInfo.PLUGIN_GUID} cargado (esperando MainMenuManager.Awake)!");
	}

	internal static void ApplyTargetFps()
	{
		if (!_vsyncAttempted)
		{
			_vsyncAttempted = true;
			try
			{
				// Solo se asigna (sin leerlo, porque get_vSyncCount está recortado en Android)
				UnityEngine.QualitySettings.vSyncCount = 0;
			}
			catch (Exception ex)
			{
				Log?.LogWarning($"[FPS] set_vSyncCount no disponible en esta build: {ex.Message}");
			}
		}

		try
		{
			if (UnityEngine.Application.targetFrameRate != TargetFps)
			{
				UnityEngine.Application.targetFrameRate = TargetFps;
				Log?.LogInfo($"[FPS] targetFrameRate ajustado a {TargetFps}");
			}
		}
		catch (Exception ex)
		{
			Log?.LogWarning($"[FPS] Error ajustando targetFrameRate: {ex.Message}");
		}
	}

	private static void SetQualityProperty(string propName, object value)
	{
		try
		{
			PropertyInfo prop = typeof(QualitySettings).GetProperty(propName, BindingFlags.Public | BindingFlags.Static);
			if (prop == null || !prop.CanWrite)
			{
				Log?.LogInfo($"[Calidad] {propName} no existe en esta build (se omite).");
				return;
			}

			object converted = prop.PropertyType.IsEnum
				? Enum.ToObject(prop.PropertyType, value)
				: Convert.ChangeType(value, prop.PropertyType);

			prop.SetValue(null, converted);
			Log?.LogInfo($"[Calidad] {propName} = {converted}");
		}
		catch (Exception ex)
		{
			Log?.LogWarning($"[Calidad] {propName} recortado en Android: {ex.Message}");
		}
	}

	private static void ApplyQualitySettings()
	{
		if (_qualityApplied) return;
		_qualityApplied = true;

		// Texturas a resolución máxima (sin mipmaps borrosos)
		if (typeof(QualitySettings).GetProperty("globalTextureMipmapLimit", BindingFlags.Public | BindingFlags.Static) != null)
			SetQualityProperty("globalTextureMipmapLimit", 0);
		else
			SetQualityProperty("masterTextureLimit", 0);

		// Antialiasing MSAA: 0 (off), 2 o 4 (si calienta o bajan FPS, bájalo a 2 o 0)
		SetQualityProperty("antiAliasing", 4);

		// Filtrado anisotrópico: 2 = ForceEnable
		SetQualityProperty("anisotropicFiltering", 2);

		// Subir a resolución nativa si Android/Unity arrancó por debajo
		try
		{
			Resolution nativeRes = Screen.currentResolution;
			int curW = Screen.width;
			int curH = Screen.height;
			int natW = nativeRes.width;
			int natH = nativeRes.height;

			if (curW >= curH && natW < natH)
			{
				int tmp = natW;
				natW = natH;
				natH = tmp;
			}

			if (natW > 0 && natH > 0 && (curW < natW || curH < natH))
			{
				Screen.SetResolution(natW, natH, true);
				Log?.LogInfo($"[Calidad] Resolución ajustada a nativa: {natW}x{natH} (antes {curW}x{curH})");
			}
			else
			{
				Log?.LogInfo($"[Calidad] Resolución actual: {curW}x{curH} (nativa: {natW}x{natH})");
			}
		}
		catch (Exception ex)
		{
			Log?.LogWarning($"[Calidad] No se pudo cambiar resolución: {ex.Message}");
		}
	}

	private static void ApplyRemainingPatches(string traceFile)
	{
		System.Text.StringBuilder trace = new System.Text.StringBuilder();
		trace.AppendLine("Inicio de parches diferidos");

		foreach (var type in Assembly.GetExecutingAssembly().GetTypes())
		{
			if (type == typeof(OnGameLoad))
				continue;

			bool hasPatch = type.IsDefined(typeof(HarmonyPatch), true);
			if (!hasPatch)
			{
				foreach (var m in type.GetMethods(
					BindingFlags.Public |
					BindingFlags.NonPublic |
					BindingFlags.Static |
					BindingFlags.Instance |
					BindingFlags.DeclaredOnly))
				{
					if (m.IsDefined(typeof(HarmonyPatch), true))
					{
						hasPatch = true;
						break;
					}
				}
			}

			if (!hasPatch)
				continue;

			trace.AppendLine($"Patching: {type.FullName}");
			try
			{
				harmony.CreateClassProcessor(type).Patch();
			}
			catch (Exception ex)
			{
				_harmonyFailed = true;
				trace.AppendLine($"ERROR C# en {type.FullName}: {ex.Message}");
				Log.LogError($"Error en Harmony ({type.FullName}): {ex}");
			}
		}

		trace.AppendLine("Fin de parches diferidos");
		File.AppendAllText(traceFile, trace.ToString());
	}

	public static void Eject()
	{
		harmony.UnpatchSelf();

		UnityEngine.Object.Destroy(mainUI);
		UnityEngine.Object.Destroy(notifications);
		UnityEngine.Object.Destroy(modules);
		UnityEngine.Object.Destroy(routines);

		ModManager.Instance.ModStamp.enabled = false;
		ModManager.Instance.gameObject.SetActive(false);
	}

	[HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.Awake))]
	class OnGameLoad
	{
		public static void Postfix()
		{
			if (!_componentsInitialized)
			{
				_componentsInitialized = true;
				string traceFile = Path.Combine(Paths.BepInExRootPath, "patch_trace.txt");

				File.WriteAllText(traceFile, "CHK 3: Inicio Postfix MainMenuManager.Awake\n");
				Log.LogInfo("CHK 3: Inicio Postfix MainMenuManager.Awake");

				ApplyRemainingPatches(traceFile);

				// global::Hydra.EOSFlowTrace.Install(harmony, Log);

				Log.LogInfo("CHK 4: Creando componentes");
				mainUI = _instance.AddComponent<MainUI>();
				notifications = _instance.AddComponent<NotificationManager>();
				modules = _instance.AddComponent<ModuleManager>();
				routines = _instance.AddComponent<RoutineManager>();

				try
				{
					config.Initialize();
				}
				catch (Exception ex)
				{
					Log.LogError($"Error en config.Initialize: {ex}");
				}

				if (_harmonyFailed)
				{
					notifications.Send("Fatal Error", "Harmony patches failed to load.", 9999);
				}

				// Desactivado: ya no hace falta volcar 360 tipos en cada arranque
				// HydraMenu.auth.AuthDumper.DumpAuthTypes();
			}

			int broadcastVersion = Constants.GetBroadcastVersion();

			if (!GameAssets.BroadcastVersions.ContainsKey(broadcastVersion))
			{
				Log.LogWarning($"BroadcastVersion list is missing broadcast version {broadcastVersion}");

				GameAssets.BroadcastVersions.Add(broadcastVersion, ReferenceDataManager.Instance.Refdata.userFacingVersion);
			}

			Log.LogInfo("Adding mod stamp");
			ModManager.Instance.ShowModStamp();

			ApplyTargetFps();
			ApplyQualitySettings();
		}
	}
}
