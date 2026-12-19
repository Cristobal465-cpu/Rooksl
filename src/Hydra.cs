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
	private static readonly Harmony harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
	public static readonly ConfigManager config = new ConfigManager();

	public static MainUI mainUI;
	public static NotificationManager notifications;
	public static ModuleManager modules;
	public static RoutineManager routines;

	public override void Load()
	{
		Log = base.Log;

		mainUI = AddComponent<MainUI>();
		notifications = AddComponent<NotificationManager>();
		modules = AddComponent<ModuleManager>();
		routines = AddComponent<RoutineManager>();

		try
		{
			harmony.PatchAll();
		}
		catch (System.Exception ex)
		{
			Log.LogError($"Error en Harmony: {ex}");
			notifications.Send("Fatal Error", "Harmony patches failed to load.", 9999);
		}

		config.Initialize();

		Log.LogInfo($"Plugin {MyPluginInfo.PLUGIN_GUID} has loaded!");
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
			int broadcastVersion = Constants.GetBroadcastVersion();

			if(!GameAssets.BroadcastVersions.ContainsKey(broadcastVersion))
			{
				Log.LogWarning($"BroadcastVersion list is missing broadcast version {broadcastVersion}");

				GameAssets.BroadcastVersions.Add(broadcastVersion, ReferenceDataManager.Instance.Refdata.userFacingVersion);
			}

			Log.LogInfo("Adding mod stamp");
			ModManager.Instance.ShowModStamp();
		}
	}
}
