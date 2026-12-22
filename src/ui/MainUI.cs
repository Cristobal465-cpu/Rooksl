using HydraMenu.ui.sections;
using System;
using UnityEngine;

namespace HydraMenu.ui
{
	public class MainUI : MonoBehaviour
	{
		// Current window
		public KeyCode menuKey = KeyCode.Insert;
		public bool visible = true; // Empieza abierto para verificar que el menú cargó
		public static float scale = 1.4f;

		// Variables para arrastrar la ventana principal
		private bool isDragging = false;
		private Vector2 mouseDelta;

		// Botón flotante táctil para Android (más grande para tablet)
		private Rect toggleButtonRect = new Rect(20, 120, 155, 60);
		private bool isDraggingButton = false;
		private bool buttonWasDragged = false;
		private Vector2 buttonDragOffset;
		private Vector2 buttonMouseDownPos;

		public static Vector2 windowPosition = new Vector2(220, 90);
		public static Vector2 WindowSize
		{
			get { return new Vector2(520, 470) * scale; }
		}

		// UI Header
		public static Vector2 HeaderSize
		{
			get { return new Vector2(WindowSize.x, 26 * scale); }
		}

		public static Vector2 HeaderPosition
		{
			get { return new Vector2(windowPosition.x, windowPosition.y); }
		}

		// UI Section Pane
		private readonly Section[] sections = { new GeneralSection(), new SelfSection(), new TrollSection(), new SabotageSection(), new HostSection(), new RolesSection(), new PlayersSection(), new MovementSection(), new VisualSection(), new ProtectionsSection(), new AnticheatSection(), new SpooferSection(), new MenuSection() };
		public byte activeTab = 0;

		public static Vector2 SectionListSize
		{
			get { return new Vector2(105 * scale, WindowSize.y - HeaderSize.y); }
		}

		public static Vector2 SectionListPosition
		{
			get { return new Vector2(windowPosition.x, windowPosition.y + HeaderSize.y); }
		}

		public static Vector2 SectionButtonSize
		{
			get { return new Vector2(SectionListSize.x, 28 * scale); }
		}

		// Feature Pane
		public static Vector2 FeaturePaneSize
		{
			get { return new Vector2(WindowSize.x - SectionListSize.x, WindowSize.y - HeaderSize.y); }
		}

		public static Vector2 FeaturePanePosition
		{
			get { return new Vector2(SectionListPosition.x + SectionListSize.x, HeaderPosition.y + HeaderSize.y); }
		}

		public void Update()
		{
			// Atajo táctil de respaldo: tocar con 3 dedos abre/cierra el menú
			if (Input.touchCount == 3 && Input.GetTouch(0).phase == TouchPhase.Began)
			{
				visible = !visible;
			}

			if (Input.GetKeyDown(menuKey))
			{
				visible = !visible;
			}

			if (!visible) return;

			if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow))
			{
				int offset = Input.GetKeyDown(KeyCode.UpArrow) ? -1 : 1;
				activeTab = (byte)Math.Clamp(activeTab + offset, 0, sections.Length - 1);
			}

			if (Input.GetKeyDown(KeyCode.PageUp) || Input.GetKeyDown(KeyCode.PageDown))
			{
				int offset = Input.GetKeyDown(KeyCode.PageUp) ? -1 : 1;
				sections[activeTab].HandleSubsectionMove(offset);
			}
		}

		public void OnGUI()
		{
			// Botón táctil flotante siempre visible (se puede arrastrar o tocar para abrir/cerrar)
			GUI.skin.button.fontSize = Math.Clamp((int)(14 * scale), 14, 22);
			Event e = Event.current;

			if (e.type == EventType.MouseDown && toggleButtonRect.Contains(e.mousePosition))
			{
				isDraggingButton = true;
				buttonWasDragged = false;
				buttonMouseDownPos = e.mousePosition;
				buttonDragOffset = e.mousePosition - new Vector2(toggleButtonRect.x, toggleButtonRect.y);
			}
			else if (e.type == EventType.MouseDrag && isDraggingButton)
			{
				if (Vector2.Distance(e.mousePosition, buttonMouseDownPos) > 8f)
				{
					buttonWasDragged = true;
				}
				toggleButtonRect.x = Mathf.Clamp(e.mousePosition.x - buttonDragOffset.x, 0f, Mathf.Max(0f, Screen.width - toggleButtonRect.width));
				toggleButtonRect.y = Mathf.Clamp(e.mousePosition.y - buttonDragOffset.y, 0f, Mathf.Max(0f, Screen.height - toggleButtonRect.height));
			}
			else if (e.type == EventType.MouseUp)
			{
				isDraggingButton = false;
			}

			if (GUI.Button(toggleButtonRect, visible ? "Cerrar Hydra" : "Abrir Hydra") && !buttonWasDragged)
			{
				visible = !visible;
			}

			if (!visible) return;

			HandleBoxMovement();

			// Mantener la ventana dentro de los límites de la pantalla
			windowPosition.x = Mathf.Clamp(windowPosition.x, 0f, Mathf.Max(0f, Screen.width - WindowSize.x));
			windowPosition.y = Mathf.Clamp(windowPosition.y, 0f, Mathf.Max(0f, Screen.height - WindowSize.y));

			int scaledTextSize = Math.Max(12, (int)(13 * scale));
			GUI.skin.label.fontSize = scaledTextSize;
			GUI.skin.toggle.fontSize = scaledTextSize;
			GUI.skin.button.fontSize = Math.Max(12, (int)(13 * scale));

			// Render UI box
			GUI.Box(new Rect(windowPosition.x, windowPosition.y, WindowSize.x, WindowSize.y), $"{MyPluginInfo.PLUGIN_NAME} - {MyPluginInfo.PLUGIN_VERSION}", Styles.MainBox);

			// Renderizar pestañas laterales
			for (byte i = 0; i < sections.Length; i++)
			{
				RenderTab(i, sections[i]);
			}

			// Encerrar el contenido de la sección activa dentro del panel derecho con scroll
			float padding = 8f * scale;
			Rect featureAreaRect = new Rect(
				FeaturePanePosition.x + padding,
				FeaturePanePosition.y + padding,
				Mathf.Max(10f, FeaturePaneSize.x - (padding * 2f)),
				Mathf.Max(10f, FeaturePaneSize.y - (padding * 2f))
			);

			Section currentSection = sections[activeTab];
			GUILayout.BeginArea(featureAreaRect);
			try
			{
bool useOuterScroll = !(currentSection is PlayersSection);
if (useOuterScroll)
{
	currentSection.scrollVector = GUILayout.BeginScrollView(currentSection.scrollVector);
}
				
				try
				{
					try
{
    currentSection.Render();
}
catch (System.Exception ex)
{
    GUILayout.Label($"Error en {currentSection.GetType().Name}: {ex.Message}");
    GUILayout.Label(ex.StackTrace ?? "");
}
					
					if (currentSection is MenuSection)
					{
						GUILayout.Space(10f * scale);
						GUILayout.Label(
							HydraMenu.auth.BrowserAuth.HasToken
								? $"Token guardado (len: {HydraMenu.auth.BrowserAuth.CachedToken.Length})"
								: "Sin token guardado"
						);

						if (GUILayout.Button("1. Abrir login en navegador"))
						{
							HydraMenu.auth.BrowserAuth.OpenBrowserLogin();
						}

						if (GUILayout.Button("2. Pegar y guardar token"))
						{
							string clip = HydraMenu.auth.BrowserAuth.ReadClipboard();
							HydraMenu.auth.BrowserAuth.SaveFromInput(clip);
						}

						if (GUILayout.Button("Borrar token"))
			{
				HydraMenu.auth.BrowserAuth.ClearToken();
			}

			if (HydraMenu.auth.BrowserAuth.HasToken && GUILayout.Button("3. Reintentar login"))
			{
				try
				{
					if (EOSManager.Instance != null)
					{
						EOSManager.Instance.LoginFromAccountTab();
					}
					else
					{
						Hydra.Log.LogWarning("[BrowserAuth] EOSManager.Instance es null.");
					}
				}
				catch (System.Exception ex)
				{
					Hydra.Log.LogError($"[BrowserAuth] Error al reintentar login: {ex}");
				}
			} // 1. Cierra if (HasToken && Button "3. Reintentar login")
		}     // 2. Cierra if (currentSection is MenuSection)
	}         // 3. Cierra el try de las líneas 168-169
	finally

				{
if (useOuterScroll)
{
	GUILayout.EndScrollView();
					}
		
				}
			}
			finally
			{
				GUILayout.EndArea();
			}
		}

		private void HandleBoxMovement()
		{
			Event currentEvent = Event.current;
			Vector2 mousePos = currentEvent.mousePosition;

			switch (currentEvent.type)
			{
				case EventType.MouseDown:
					if (!IsInHeader(mousePos)) break;

					isDragging = true;
					mouseDelta = currentEvent.mousePosition - windowPosition;
					break;

				case EventType.MouseDrag:
					if (!isDragging) break;

					windowPosition.x = mousePos.x - mouseDelta.x;
					windowPosition.y = mousePos.y - mouseDelta.y;
					break;

				case EventType.MouseUp:
					isDragging = false;
					break;
			}
		}

		private bool IsInHeader(Vector2 mousePos)
		{
			return
				mousePos.x >= HeaderPosition.x &&
				mousePos.x <= (HeaderPosition.x + HeaderSize.x) &&
				mousePos.y >= HeaderPosition.y &&
				mousePos.y <= (HeaderPosition.y + HeaderSize.y);
		}

		private void RenderTab(byte position, Section section)
		{
			Rect rect = new Rect(
				SectionListPosition.x,
				SectionListPosition.y + (position * SectionButtonSize.y),
				SectionButtonSize.x,
				SectionButtonSize.y
			);

			GUIStyle style = activeTab == position ? Styles.SectionBoxActive : Styles.SectionBox;
			if (GUI.Button(rect, section.name, style))
			{
				activeTab = position;
			}
		}

		public void OnDestroy()
		{
			Styles.ClearCache();
		}

		public class MainUIConfig
		{
			public KeyCode MenuKey { get; set; }
			public Styles.UIColors PrimaryColor { get; set; }
			public float MenuOpacity { get; set; }
			public float UiScale { get; set; }
			public bool DisableNotifications { get; set; }
		}

		public MainUIConfig GetConfigData()
		{
			return new MainUIConfig
			{
				MenuKey = menuKey,
				PrimaryColor = Styles.primaryColor,
				MenuOpacity = Styles.menuOpacity,
				UiScale = scale,
				DisableNotifications = Hydra.notifications.DisableNotifications
			};
		}

		public void LoadConfigData(MainUIConfig configData)
		{
			if (configData == null) return;

			if (configData.MenuKey != KeyCode.None)
			{
				Hydra.mainUI.menuKey = configData.MenuKey;
			}

			Styles.primaryColor = (Styles.UIColors)Math.Clamp((int)configData.PrimaryColor, 0, Styles.ColorValues.Count - 1);
			Styles.menuOpacity = Mathf.Clamp(configData.MenuOpacity, 0.0f, 1.0f);
			scale = Mathf.Clamp(configData.UiScale, 0.5f, 2.5f);
			Hydra.notifications.DisableNotifications = configData.DisableNotifications;
		}
	}
}
