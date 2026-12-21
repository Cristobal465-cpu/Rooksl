using BepInEx;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace HydraMenu.auth
{
	internal static class AuthDumper
	{
		private static readonly string[] TypeKeywords = new[]
		{
			"AccountManager",
			"EOSManager",
			"AuthManager",
			"AccountLogin",
			"AccountTab",
			"InnerslothAccount",
			"GooglePlay",
			"PlayGames",
			"PlatformSpecific",
			"ExternalAccount",
			"Login",
			"SignIn",
			"AuthToken",
			"IdToken"
		};

		private static readonly string[] IgnoredMethodPrefixes = new[]
		{
			"get_",
			"set_",
			"add_",
			"remove_",
			"NativeMethodInfoPtr_",
			"NativeFieldInfoPtr_"
		};

		public static void DumpAuthTypes()
		{
			try
			{
				string dumpPath = Path.Combine(Paths.BepInExRootPath, "auth_dump.txt");
				StringBuilder sb = new StringBuilder();
				sb.AppendLine($"=== HydraMenu Auth Dump ({DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC) ===");
				sb.AppendLine();

				Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
				sb.AppendLine("--- Assemblies relevantes ---");
				foreach (Assembly asm in assemblies)
				{
					if (asm.IsDynamic) continue;
					string asmName = asm.GetName().Name ?? string.Empty;
					if (ShouldScanAssembly(asmName))
					{
						sb.AppendLine($"  {asmName}");
					}
				}
				sb.AppendLine();

				BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
				int typeCount = 0;

				foreach (Assembly asm in assemblies)
				{
					if (asm.IsDynamic) continue;
					string asmName = asm.GetName().Name ?? string.Empty;
					if (!ShouldScanAssembly(asmName)) continue;

					Type[] types;
					try
					{
						types = asm.GetTypes();
					}
					catch (ReflectionTypeLoadException ex)
					{
						types = ex.Types.Where(t => t != null).ToArray();
					}
					catch
					{
						continue;
					}

					foreach (Type type in types)
					{
						if (type == null || string.IsNullOrEmpty(type.Name)) continue;
						if (type.Name.StartsWith("<") || type.Name.Contains("<>")) continue;

						string fullName = type.FullName ?? type.Name;
						if (!MatchesKeywords(fullName)) continue;

						typeCount++;
						sb.AppendLine($"[ASM: {asmName}] {fullName} : {(type.BaseType != null ? type.BaseType.FullName : "none")}");

						foreach (PropertyInfo prop in SafeGetProperties(type, flags))
						{
							if (prop.Name.StartsWith("Native")) continue;
							sb.AppendLine($"  PROP: {FormatType(prop.PropertyType)} {prop.Name}");
						}

						foreach (FieldInfo field in SafeGetFields(type, flags))
						{
							if (field.Name.StartsWith("Native")) continue;
							string mod = field.IsStatic ? "static " : string.Empty;
							sb.AppendLine($"  FIELD: {mod}{FormatType(field.FieldType)} {field.Name}");
						}

						foreach (MethodInfo method in SafeGetMethods(type, flags))
						{
							if (ShouldIgnoreMethod(method.Name)) continue;
							string mod = method.IsStatic ? "static " : string.Empty;
							string parameters = SafeFormatParameters(method);
							sb.AppendLine($"  METHOD: {mod}{FormatType(method.ReturnType)} {method.Name}({parameters})");
						}

						sb.AppendLine();
					}
				}

				sb.AppendLine($"=== Total tipos encontrados: {typeCount} ===");
				File.WriteAllText(dumpPath, sb.ToString());
				Hydra.Log.LogInfo($"[AuthDumper] Dump guardado en {dumpPath} ({typeCount} tipos).");
			}
			catch (Exception ex)
			{
				Hydra.Log.LogError($"[AuthDumper] Error al generar auth_dump.txt: {ex}");
			}
		}

		private static bool ShouldScanAssembly(string asmName)
		{
			if (string.IsNullOrEmpty(asmName)) return false;

			if (asmName.StartsWith("Assembly-CSharp", StringComparison.OrdinalIgnoreCase)) return true;
			if (asmName.IndexOf("Innersloth", StringComparison.OrdinalIgnoreCase) >= 0) return true;
			if (asmName.IndexOf("AmongUs", StringComparison.OrdinalIgnoreCase) >= 0) return true;
			if (asmName.IndexOf("Epic", StringComparison.OrdinalIgnoreCase) >= 0) return true;
			if (asmName.IndexOf("EOS", StringComparison.OrdinalIgnoreCase) >= 0) return true;
			if (asmName.IndexOf("Google", StringComparison.OrdinalIgnoreCase) >= 0) return true;
			if (asmName.IndexOf("PlayGames", StringComparison.OrdinalIgnoreCase) >= 0) return true;
			if (asmName.IndexOf("Auth", StringComparison.OrdinalIgnoreCase) >= 0) return true;

			return false;
		}

		private static bool MatchesKeywords(string fullName)
		{
			foreach (string keyword in TypeKeywords)
			{
				if (fullName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return true;
				}
			}
			return false;
		}

		private static bool ShouldIgnoreMethod(string name)
		{
			if (string.IsNullOrEmpty(name)) return true;
			foreach (string prefix in IgnoredMethodPrefixes)
			{
				if (name.StartsWith(prefix, StringComparison.Ordinal))
				{
					return true;
				}
			}
			return false;
		}

		private static PropertyInfo[] SafeGetProperties(Type type, BindingFlags flags)
		{
			try { return type.GetProperties(flags); }
			catch { return Array.Empty<PropertyInfo>(); }
		}

		private static FieldInfo[] SafeGetFields(Type type, BindingFlags flags)
		{
			try { return type.GetFields(flags); }
			catch { return Array.Empty<FieldInfo>(); }
		}

		private static MethodInfo[] SafeGetMethods(Type type, BindingFlags flags)
		{
			try { return type.GetMethods(flags); }
			catch { return Array.Empty<MethodInfo>(); }
		}

		private static string SafeFormatParameters(MethodInfo method)
		{
			try
			{
				return string.Join(", ", method.GetParameters().Select(p => $"{FormatType(p.ParameterType)} {p.Name}"));
			}
			catch
			{
				return "...";
			}
		}

		private static string FormatType(Type t)
		{
			if (t == null) return "unknown";
			return t.Name;
		}
	}
}
