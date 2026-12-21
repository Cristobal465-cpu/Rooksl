using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using HydraMenu.assets;
using HydraMenu.modules;
using HydraMenu.routines;
using HydraMenu.ui;
using System.Collections.Generic;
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

		Log.LogInfo("CHK 1: Antes de PatchAll");
		try
		{
			var tracePath = "/storage/emulated/0/Android/data/com.innersloth.spacemafia/files/BepInEx/patch_trace.txt";
System.IO.File.WriteAllText(tracePath, "CHK 1: Inicio\n");

// Sustituye "harmony" por el nombre real de tu campo Harmony en Hydra.cs
foreach (var type in System.Reflection.Assembly.GetExecutingAssembly().GetTypes())
{
    System.IO.File.AppendAllText(tracePath, $"CHK PATCH: {type.FullName}\n");
    harmony.CreateClassProcessor(type).Patch();
}

System.IO.File.AppendAllText(tracePath, "CHK 2: Despues de PatchAll\n");
Log.LogInfo("CHK 2: Despues de PatchAll");

		}
		catch (System.Exception ex)
		{
			_harmonyFailed = true;
			Log.LogError($"Error en Harmony: {ex}");
		}

		Log.LogInfo($"Plugin {MyPluginInfo.PLUGIN_GUID} has loaded (esperando MainMenuManager.Awake)!");
	}

	public static void Eject()
	{
		harmony.UnpatchSelf();

		Object.Destroy(mainUI);
		Object.Destroy(notifications);
		Object.Destroy(modules);
		Object.Destroy(routines);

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
				Log.LogInfo("CHK 3: Creando componentes en MainMenuManager.Awake");

				try { mainUI = _instance.AddComponent<MainUI>(); }
				catch (System.Exception ex) { Log.LogError($"Falló MainUI: {ex}"); }

				try { notifications = _instance.AddComponent<NotificationManager>(); }
				catch (System.Exception ex) { Log.LogError($"Falló NotificationManager: {ex}"); }

				try { routines = _instance.AddComponent<RoutineManager>(); }
				catch (System.Exception ex) { Log.LogError($"Falló RoutineManager: {ex}"); }

				try { modules = _instance.AddComponent<ModuleManager>(); }
				catch (System.Exception ex) { Log.LogError($"Falló ModuleManager: {ex}"); }

				Log.LogInfo("CHK 4: Antes de config.Initialize");
				config.Initialize();

				if (_harmonyFailed && notifications != null)
				{
					notifications.Send("Fatal Error", "Harmony patches failed to load.", 9999);
				}
			}

			int broadcastVersion = Constants.GetBroadcastVersion();

			if (!GameAssets.BroadcastVersions.ContainsKey(broadcastVersion))
			{
				Log.LogWarning($"BroadcastVersion list is missing broadcast version {broadcastVersion}");

				GameAssets.BroadcastVersions.Add(broadcastVersion, ReferenceDataManager.Instance.Refdata.userFacingVersion);
			}

			Log.LogInfo("Adding mod stamp");
			ModManager.Instance.ShowModStamp();
		}
	}
}
