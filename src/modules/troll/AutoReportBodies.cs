using HydraMenu.features;

namespace HydraMenu.modules.troll
{
	internal class AutoReportBodies : Module, IPlayerSpecificToggle
	{
		public AutoReportBodies() : base("AutoReportBodies") { }

		// The player that should be framed for reporting the body
		private PlayerControl target;

		private void OnPlayerMurder(PlayerControl murderer, PlayerControl victim, MurderResultFlags flags)
		{
			if (!Enabled || target == null || target.Data == null) return;
			if (!flags.HasFlag(MurderResultFlags.Succeeded)) return;
			if (AmongUsClient.Instance == null || PlayerControl.LocalPlayer == null || PlayerControl.LocalPlayer.Data == null) return;
			if (victim == null || victim.Data == null || murderer == null || murderer.Data == null) return;

			if (AmongUsClient.Instance.AmHost)
			{
				Utilities.OpenMeeting(target, victim.Data);
				return;
			}

			if (PlayerControl.LocalPlayer.Data.IsDead) return;

			Hydra.notifications?.Send(
				"Auto Report Bodies",
				$"{victim.Data.PlayerName} was killed by {murderer.Data.PlayerName} ({Utilities.GetPlayerColor(murderer.Data)}), their body has been automatically reported."
			);
			PlayerControl.LocalPlayer.CmdReportDeadBody(victim.Data);
		}

		public PlayerControl GetTarget()
		{
			return target;
		}

		public void SetTarget(PlayerControl target)
		{
			this.target = target;
			Enabled = target != null;
		}

		protected override void OnEnable()
		{
			EventCoordinator.OnPlayerMurder -= OnPlayerMurder;
			EventCoordinator.OnPlayerMurder += OnPlayerMurder;
		}

		protected override void OnDisable()
		{
			target = null;
			EventCoordinator.OnPlayerMurder -= OnPlayerMurder;
		}
	}
}
