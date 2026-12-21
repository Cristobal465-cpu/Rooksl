using BepInEx;
using HydraMenu.anticheat;
using HydraMenu.ui;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace HydraMenu.modules
{
	internal class ConfigManager
	{
		public readonly string CONFIG_PATH = Path.Combine(Paths.ConfigPath, "Hydra");

		public readonly List<string> configList = new List<string>();
		public string currentConfig = "Hydra";

		public class ConfigData
		{
			public MainUI.MainUIConfig Menu { get; set; }
			public Dictionary<string, Dictionary<string, JsonElement>> Modules { get; set; }
			public Dictionary<string, Dictionary<string, JsonElement>> Routines { get; set; }
			public Anticheat.AnticheatConfigData Anticheat { get; set; }
		}

		public void Initialize()
		{
			try
			{
				if (!Directory.Exists(CONFIG_PATH))
				{
					Hydra.Log.LogInfo("No config folder was found, creating...");
					Directory.CreateDirectory(CONFIG_PATH);

					if (!configList.Contains(currentConfig)) configList.Add(currentConfig);
					SaveConfig(currentConfig);
					return;
				}

				string[] configFiles = Directory.GetFiles(CONFIG_PATH, "*.json");
				Hydra.Log.LogInfo($"Discovered {configFiles.Length} config files");

				configList.Clear();
				foreach (string file in configFiles)
				{
					configList.Add(Path.GetFileNameWithoutExtension(file));
				}

				// There should always be a config named "Hydra" present
				if (!configList.Contains(currentConfig))
				{
					configList.Add(currentConfig);
					SaveConfig(currentConfig);
					return;
				}

				// Load the default config
				LoadConfig(currentConfig);
			}
			catch (Exception ex)
			{
				Hydra.Log.LogError($"ConfigManager.Initialize failed: {ex}");
			}
		}

		public string GetConfigPath(string configName)
		{
			return Path.Combine(CONFIG_PATH, configName + ".json");
		}

		public void LoadConfig(string configName)
		{
			string configLocation = GetConfigPath(configName);
			if (!File.Exists(configLocation))
			{
				Hydra.Log.LogWarning($"Tried to load config {configName} when no such config exists");
				return;
			}

			ConfigData configData;
			try
			{
				string configString = File.ReadAllText(configLocation);
				configData = JsonSerializer.Deserialize<ConfigData>(configString);
			}
			catch (Exception ex)
			{
				Hydra.Log.LogError($"Failed to load config at {configLocation}: {ex}");
				return;
			}

			if (configData == null)
			{
				Hydra.Log.LogError($"Config at {configLocation} deserialized as null");
				return;
			}

			if (Hydra.mainUI != null && configData.Menu != null)
				Hydra.mainUI.LoadConfigData(configData.Menu);
			if (Hydra.modules != null && configData.Modules != null)
				Hydra.modules.LoadConfigData(configData.Modules);
			if (Hydra.routines != null && configData.Routines != null)
				Hydra.routines.LoadConfigData(configData.Routines);
			if (configData.Anticheat != null)
				Anticheat.LoadConfigData(configData.Anticheat);

			currentConfig = configName;
			Hydra.Log.LogInfo($"Loaded config {configName}");
		}

		public void SaveConfig(string configName)
		{
			if (Hydra.mainUI == null || Hydra.modules == null || Hydra.routines == null)
			{
				Hydra.Log.LogWarning($"Skipped saving config {configName}: components are not initialized yet");
				return;
			}

			try
			{
				string configLocation = GetConfigPath(configName);

				ConfigData configData = new ConfigData
				{
					Menu = Hydra.mainUI.GetConfigData(),
					Modules = Hydra.modules.GetConfigData(),
					Routines = Hydra.routines.GetConfigData(),
					Anticheat = Anticheat.GetConfigData()
				};

				JsonSerializerOptions serializerOptions = new JsonSerializerOptions
				{
					WriteIndented = true
				};

				string configString = JsonSerializer.Serialize(configData, serializerOptions);
				File.WriteAllText(configLocation, configString);

				Hydra.Log.LogInfo($"Config {configName} has been saved to {configLocation}");
			}
			catch (Exception ex)
			{
				Hydra.Log.LogError($"Failed to save config {configName}: {ex}");
			}
		}

		public string GetUnusedConfigName()
		{
			HashSet<string> configHashList = configList.ToHashSet();
			string match = null;

			char[] digits = { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' };
			string baseConfigName = currentConfig.TrimEnd(digits).Trim();

			for (int i = 1; i < 255; i++)
			{
				string configName = baseConfigName + " " + i;
				if (configHashList.Contains(configName)) continue;

				match = configName;
				break;
			}

			return match;
		}

		public void CreateNewConfig(string configName)
		{
			SaveConfig(currentConfig);

			configList.Add(configName);
			SaveConfig(configName);
			currentConfig = configName;
		}
	}
}
