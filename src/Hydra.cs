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

		// --- AGREGA ESTO AQUÍ ---
		try
		{
			HydraMenu.auth.BrowserAuth.LoadToken();
			HydraMenu.auth.BrowserAuthPatches.Apply(harmony);
		}
		catch (Exception ex)
		{
			Log.LogError($"[BrowserAuth] Fallo al inicializar en Load(): {ex}");
		}
		// ------------------------

		Log.LogInfo($"Plugin {MyPluginInfo.PLUGIN_GUID} cargado (esperando MainMenuManager.Awake)!");
	}

	private static void ApplyRemainingPatches(string traceFile)
	{
		File.AppendAllText(traceFile, "Inicio de parches diferidos\n");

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

			File.AppendAllText(traceFile, $"Patching: {type.FullName}\n");
			try
			{
				harmony.CreateClassProcessor(type).Patch();
			}
			catch (Exception ex)
			{
				_harmonyFailed = true;
				File.AppendAllText(traceFile, $"ERROR C# en {type.FullName}: {ex.Message}\n");
				Log.LogError($"Error en Harmony ({type.FullName}): {ex}");
			}
		}

		File.AppendAllText(traceFile, "Fin de parches diferidos\n");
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

				File.AppendAllText(traceFile, "CHK 3.5: Instalando EOSFlowTrace\n");
				try
				{
					// global::Hydra.EOSFlowTrace.Install(harmony, Log);
					File.AppendAllText(traceFile, "CHK 3.6: EOSFlowTrace instalado\n");
				}
				catch (Exception ex)
				{
					File.AppendAllText(traceFile, $"ERROR EOSFlowTrace: {ex.Message}\n");
					Log.LogError($"Error al instalar EOSFlowTrace: {ex}");
				}

				File.AppendAllText(traceFile, "CHK 4: Creando componentes\n");
				Log.LogInfo("CHK 4: Creando componentes");
				mainUI = _instance.AddComponent<MainUI>();
				notifications = _instance.AddComponent<NotificationManager>();
				modules = _instance.AddComponent<ModuleManager>();
				routines = _instance.AddComponent<RoutineManager>();
				File.AppendAllText(traceFile, "CHK 4.1: Componentes creados\n");

				File.AppendAllText(traceFile, "CHK 5: Antes de config.Initialize\n");
				try
				{
					config.Initialize();
					File.AppendAllText(traceFile, "CHK 5.1: config.Initialize completado\n");
				}
				catch (Exception ex)
				{
					File.AppendAllText(traceFile, $"ERROR config.Initialize: {ex.Message}\n");
					Log.LogError($"Error en config.Initialize: {ex}");
				}

				if (_harmonyFailed)
				{
					notifications.Send("Fatal Error", "Harmony patches failed to load.", 9999);
				}

				HydraMenu.auth.AuthDumper.DumpAuthTypes();
			}

			int broadcastVersion = Constants.GetBroadcastVersion();

			if (!GameAssets.BroadcastVersions.ContainsKey(broadcastVersion))
			{
				Log.LogWarning($"BroadcastVersion list is missing broadcast version {broadcastVersion}");

				GameAssets.BroadcastVersions.Add(broadcastVersion, ReferenceDataManager.Instance.Refdata.userFacingVersion);
			}

			Log.LogInfo("Adding mod stamp");
			ModManager.Instance.ShowModStamp();

			string vsyncText = "N/A";
			try
			{
				UnityEngine.QualitySettings.vSyncCount = 0;
				vsyncText = UnityEngine.QualitySettings.vSyncCount.ToString();
			}
			catch (Exception ex)
			{
				Log.LogWarning($"[FPS] QualitySettings.vSyncCount no disponible en esta build: {ex.Message}");
			}

			try
			{
				UnityEngine.Application.targetFrameRate = 90;
				Log.LogInfo($"[FPS] vSync={vsyncText}, target={UnityEngine.Application.targetFrameRate}");
			}
			catch (Exception ex)
			{
				Log.LogWarning($"[FPS] Error ajustando targetFrameRate: {ex.Message}");
			}

			try
			{
				HydraMenu.auth.BrowserAuth.LoadToken();
			}
			catch (Exception ex)
			{
				Log.LogError($"Error en BrowserAuth.LoadToken: {ex}");
			} // cierra catch
		} // cierra Postfix()
	} // cierra class OnGameLoad
} // cierra class Hydra
