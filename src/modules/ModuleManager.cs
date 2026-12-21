using HydraMenu.modules.host;
using HydraMenu.modules.misc;
using HydraMenu.modules.protections;
using HydraMenu.modules.roles;
using HydraMenu.modules.self;
using HydraMenu.modules.spoofer;
using HydraMenu.modules.troll;
using HydraMenu.modules.visuals;
using System;
using System.Collections.Generic;
using System.Text.Json;
using UnityEngine;

namespace HydraMenu.modules
{
	internal class ModuleManager : MonoBehaviour
	{
		// Host
		public static AssignRoles assignRoles;
		public static BanMidGame banMidGame;
		public static BlockLowLevels blockLowLevels;
		public static DisableGameEnd disableGameEnd;
		public static DisableMeetings disableMeetings;
		public static DisableSporeTriggers disableSporeTriggers;
		public static DisableVentClean disableVentClean;
		public static DisableZipline disableZipline;
		public static ExtendLobbyTimer extendLobbyTimer;
		public static FlipSkeld flipSkeld;
		public static TempBanAll tempBanAll;
		public static VoteImmune voteImmune;

		// Misc
		public static AutoRejoinGame autoRejoinGame;
		public static ChatLogger chatLogger;
		public static NPIShim npiShim;
		public static Whisper whisper;

		// Protections
		public static AntiCrash antiCrash;
		public static AntiKick antiKick;
		public static AntiOverload antiOverload;
		public static BlockServerTeleports blockServerTeleports;
		public static BlockUnauthorizedUpdates blockUnauthorizedUpdates;
		public static BypassDisconnectPenalty bypassDisconnectPenalty;
		public static BypassShapeshiftRatelimits bypassShapeshiftRatelimits;
		public static ForceDTLS forceDtls;

		// Roles
		public static FakeShapeshiftBubble fakeShapeshiftBubble;
		public static MoveInVents moveInVents;
		public static NoKillChecks noKillChecks;
		public static NoPhantomAnimation noPhantomAnimation;
		public static NoSabotageCooldown noSabotageCooldown;
		public static NoShapeshiftAnimation noShapeshiftAnimation;
		public static UnlockSabotageButton unlockSabotageButton;
		public static VentAsCrewmate ventAsCrewmate;

		// Self
		public static AlwaysShowTaskAnimations alwaysShowTaskAnimations;
		public static Immortality immortality;
		public static NoLadderCooldown noLadderCooldown;
		public static NoZiplineCooldown noZiplineCooldown;
		public static SpeedModifier speedModifier;
		public static UnlimitedMeetings unlimitedMeetings;
		public static UpdateStatsFreeplay updateStatsFreeplay;

		// Spoofer
		public static SpoofDevice spoofDevice;
		public static SpoofLevel spoofLevel;
		public static SpoofVersion spoofVersion;

		// Troll
		public static AutoExposeImpostors autoExposeImpostors;
		public static AutoReportBodies autoReportBodies;
		public static Blackout blackout;
		public static CrashLobby crashLobby;
		public static DisableCameras disableCameras;
		public static DisableCloseDoors disableCloseDoors;
		public static DisableSabotages disableSabotages;
		public static DisableVents disableVents;

		// Visual
		public static AccurateDisconnectReason accurateDisconnectReason;
		public static AlwaysVisibleChat alwaysVisibleChat;
		public static Fullbright fullbright;
		public static NoSeekerAnimation noSeekerAnimation;
		public static RealtimeVotes realtimeVotes;
		public static ShowAnonymousVotes showAnonymousVotes;
		public static ShowGhostMessages showGhostMessages;
		public static ShowGhosts showGhosts;
		public static ShowProtections showProtections;
		public static SkipShhhAnimation skipShhhAnimation;
		public static SpectatePlayer spectatePlayer;

		public readonly Module[] moduleList;

		static ModuleManager()
		{
			if (Hydra.Log == null)
				Debug.LogError("[HydraMenu][ModuleManager] Hydra.Log es null al iniciar módulos.");

			// Host
			assignRoles = Init(nameof(assignRoles), () => new AssignRoles());
			banMidGame = Init(nameof(banMidGame), () => new BanMidGame());
			blockLowLevels = Init(nameof(blockLowLevels), () => new BlockLowLevels());
			disableGameEnd = Init(nameof(disableGameEnd), () => new DisableGameEnd());
			disableMeetings = Init(nameof(disableMeetings), () => new DisableMeetings());
			disableSporeTriggers = Init(nameof(disableSporeTriggers), () => new DisableSporeTriggers());
			disableVentClean = Init(nameof(disableVentClean), () => new DisableVentClean());
			disableZipline = Init(nameof(disableZipline), () => new DisableZipline());
			extendLobbyTimer = Init(nameof(extendLobbyTimer), () => new ExtendLobbyTimer());
			flipSkeld = Init(nameof(flipSkeld), () => new FlipSkeld());
			tempBanAll = Init(nameof(tempBanAll), () => new TempBanAll());
			voteImmune = Init(nameof(voteImmune), () => new VoteImmune());

			// Misc
			autoRejoinGame = Init(nameof(autoRejoinGame), () => new AutoRejoinGame());
			chatLogger = Init(nameof(chatLogger), () => new ChatLogger());
			npiShim = Init(nameof(npiShim), () => new NPIShim());
			whisper = Init(nameof(whisper), () => new Whisper());

			// Protections
			antiCrash = Init(nameof(antiCrash), () => new AntiCrash());
			antiKick = Init(nameof(antiKick), () => new AntiKick());
			antiOverload = Init(nameof(antiOverload), () => new AntiOverload());
			blockServerTeleports = Init(nameof(blockServerTeleports), () => new BlockServerTeleports());
			blockUnauthorizedUpdates = Init(nameof(blockUnauthorizedUpdates), () => new BlockUnauthorizedUpdates());
			bypassDisconnectPenalty = Init(nameof(bypassDisconnectPenalty), () => new BypassDisconnectPenalty());
			bypassShapeshiftRatelimits = Init(nameof(bypassShapeshiftRatelimits), () => new BypassShapeshiftRatelimits());
			forceDtls = Init(nameof(forceDtls), () => new ForceDTLS());

			// Roles
			fakeShapeshiftBubble = Init(nameof(fakeShapeshiftBubble), () => new FakeShapeshiftBubble());
			moveInVents = Init(nameof(moveInVents), () => new MoveInVents());
			noKillChecks = Init(nameof(noKillChecks), () => new NoKillChecks());
			noPhantomAnimation = Init(nameof(noPhantomAnimation), () => new NoPhantomAnimation());
			noSabotageCooldown = Init(nameof(noSabotageCooldown), () => new NoSabotageCooldown());
			noShapeshiftAnimation = Init(nameof(noShapeshiftAnimation), () => new NoShapeshiftAnimation());
			unlockSabotageButton = Init(nameof(unlockSabotageButton), () => new UnlockSabotageButton());
			ventAsCrewmate = Init(nameof(ventAsCrewmate), () => new VentAsCrewmate());

			// Self
			alwaysShowTaskAnimations = Init(nameof(alwaysShowTaskAnimations), () => new AlwaysShowTaskAnimations());
			immortality = Init(nameof(immortality), () => new Immortality());
			noLadderCooldown = Init(nameof(noLadderCooldown), () => new NoLadderCooldown());
			noZiplineCooldown = Init(nameof(noZiplineCooldown), () => new NoZiplineCooldown());
			speedModifier = Init(nameof(speedModifier), () => new SpeedModifier());
			unlimitedMeetings = Init(nameof(unlimitedMeetings), () => new UnlimitedMeetings());
			updateStatsFreeplay = Init(nameof(updateStatsFreeplay), () => new UpdateStatsFreeplay());

			// Spoofer
			spoofDevice = Init(nameof(spoofDevice), () => new SpoofDevice());
			spoofLevel = Init(nameof(spoofLevel), () => new SpoofLevel());
			spoofVersion = Init(nameof(spoofVersion), () => new SpoofVersion());

			// Troll
			autoExposeImpostors = Init(nameof(autoExposeImpostors), () => new AutoExposeImpostors());
			autoReportBodies = Init(nameof(autoReportBodies), () => new AutoReportBodies());
			blackout = Init(nameof(blackout), () => new Blackout());
			crashLobby = Init(nameof(crashLobby), () => new CrashLobby());
			disableCameras = Init(nameof(disableCameras), () => new DisableCameras());
			disableCloseDoors = Init(nameof(disableCloseDoors), () => new DisableCloseDoors());
			disableSabotages = Init(nameof(disableSabotages), () => new DisableSabotages());
			disableVents = Init(nameof(disableVents), () => new DisableVents());

			// Visual
			accurateDisconnectReason = Init(nameof(accurateDisconnectReason), () => new AccurateDisconnectReason());
			alwaysVisibleChat = Init(nameof(alwaysVisibleChat), () => new AlwaysVisibleChat());
			fullbright = Init(nameof(fullbright), () => new Fullbright());
			noSeekerAnimation = Init(nameof(noSeekerAnimation), () => new NoSeekerAnimation());
			realtimeVotes = Init(nameof(realtimeVotes), () => new RealtimeVotes());
			showAnonymousVotes = Init(nameof(showAnonymousVotes), () => new ShowAnonymousVotes());
			showGhostMessages = Init(nameof(showGhostMessages), () => new ShowGhostMessages());
			showGhosts = Init(nameof(showGhosts), () => new ShowGhosts());
			showProtections = Init(nameof(showProtections), () => new ShowProtections());
			skipShhhAnimation = Init(nameof(skipShhhAnimation), () => new SkipShhhAnimation());
			spectatePlayer = Init(nameof(spectatePlayer), () => new SpectatePlayer());
		}

		private static T Init<T>(string name, Func<T> factory) where T : class
		{
			try
			{
				return factory();
			}
			catch (Exception ex)
			{
				string msg = $"[HydraMenu][ModuleManager] Falló {name}: {ex}";
				if (Hydra.Log != null) Hydra.Log.LogError(msg);
				else Debug.LogError(msg);
				return null;
			}
		}

		private static void AddIfNotNull(List<Module> list, Module module)
		{
			if (module != null) list.Add(module);
		}

		public ModuleManager()
		{
			List<Module> list = new List<Module>();

			AddIfNotNull(list, assignRoles);
			AddIfNotNull(list, banMidGame);
			AddIfNotNull(list, blockLowLevels);
			AddIfNotNull(list, disableGameEnd);
			AddIfNotNull(list, disableMeetings);
			AddIfNotNull(list, disableSporeTriggers);
			AddIfNotNull(list, disableVentClean);
			AddIfNotNull(list, disableZipline);
			AddIfNotNull(list, extendLobbyTimer);
			AddIfNotNull(list, flipSkeld);
			AddIfNotNull(list, tempBanAll);
			AddIfNotNull(list, voteImmune);

			AddIfNotNull(list, autoRejoinGame);
			AddIfNotNull(list, chatLogger);
			// AddIfNotNull(list, npiShim);
			AddIfNotNull(list, whisper);

			AddIfNotNull(list, antiCrash);
			AddIfNotNull(list, antiKick);
			AddIfNotNull(list, antiOverload);
			AddIfNotNull(list, blockServerTeleports);
			AddIfNotNull(list, blockUnauthorizedUpdates);
			AddIfNotNull(list, bypassDisconnectPenalty);
			AddIfNotNull(list, bypassShapeshiftRatelimits);
			AddIfNotNull(list, forceDtls);

			AddIfNotNull(list, fakeShapeshiftBubble);
			AddIfNotNull(list, moveInVents);
			AddIfNotNull(list, noKillChecks);
			AddIfNotNull(list, noPhantomAnimation);
			AddIfNotNull(list, noSabotageCooldown);
			AddIfNotNull(list, noShapeshiftAnimation);
			AddIfNotNull(list, unlockSabotageButton);
			AddIfNotNull(list, ventAsCrewmate);

			AddIfNotNull(list, alwaysShowTaskAnimations);
			AddIfNotNull(list, immortality);
			AddIfNotNull(list, noLadderCooldown);
			AddIfNotNull(list, noZiplineCooldown);
			AddIfNotNull(list, speedModifier);
			AddIfNotNull(list, unlimitedMeetings);
			AddIfNotNull(list, updateStatsFreeplay);

			AddIfNotNull(list, spoofDevice);
			AddIfNotNull(list, spoofLevel);
			AddIfNotNull(list, spoofVersion);

			AddIfNotNull(list, autoExposeImpostors);
			AddIfNotNull(list, autoReportBodies);
			AddIfNotNull(list, blackout);
			AddIfNotNull(list, crashLobby);
			AddIfNotNull(list, disableCameras);
			AddIfNotNull(list, disableCloseDoors);
			AddIfNotNull(list, disableSabotages);
			AddIfNotNull(list, disableVents);

			AddIfNotNull(list, accurateDisconnectReason);
			AddIfNotNull(list, alwaysVisibleChat);
			AddIfNotNull(list, fullbright);
			AddIfNotNull(list, noSeekerAnimation);
			AddIfNotNull(list, realtimeVotes);
			AddIfNotNull(list, showAnonymousVotes);
			AddIfNotNull(list, showGhostMessages);
			AddIfNotNull(list, showGhosts);
			AddIfNotNull(list, showProtections);
			AddIfNotNull(list, skipShhhAnimation);
			AddIfNotNull(list, spectatePlayer);

			moduleList = list.ToArray();
		}

		// Return a dictionary of each module with its name, and another dictionary with names and values of each property
		public Dictionary<string, Dictionary<string, JsonElement>> GetConfigData()
		{
			Dictionary<string, Dictionary<string, JsonElement>> moduleConfig = new Dictionary<string, Dictionary<string, JsonElement>>();

			foreach (Module module in moduleList)
			{
				moduleConfig.Add(module.name, module.GetConfigData());
			}

			return moduleConfig;
		}

		public void LoadConfigData(Dictionary<string, Dictionary<string, JsonElement>> moduleConfig)
		{
			foreach ((string moduleName, Dictionary<string, JsonElement> configData) in moduleConfig)
			{
				int moduleIndex = Array.FindIndex(moduleList, r => r.name == moduleName);
				if (moduleIndex == -1)
				{
					Hydra.Log.LogWarning($"Config has entry for module {moduleName} when there is no such module");
					continue;
				}

				Module module = moduleList[moduleIndex];
				module.LoadConfigData(configData);
			}
		}

		// No idea where else to put this
		public void Update()
		{
			// If PlayerControl::Data isn't null, then we know the player has fully loaded into the game
			if (PlayerControl.LocalPlayer == null || PlayerControl.LocalPlayer.Data == null || HudManager.Instance == null) return;

			if (unlockSabotageButton != null && unlockSabotageButton.SabotageAsCrewmate && HudManager.Instance.SabotageButton != null)
				HudManager.Instance.SabotageButton.gameObject.SetActive(true);
			if (ventAsCrewmate != null && ventAsCrewmate.Enabled && HudManager.Instance.ImpostorVentButton != null)
				HudManager.Instance.ImpostorVentButton.gameObject.SetActive(true);
		}

		public void OnDestroy()
		{
			foreach (Module module in moduleList)
			{
				module.Enabled = false;
			}
		}
	}
}
