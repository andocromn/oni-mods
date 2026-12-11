using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;

namespace RelentlessGeysers
{
	public class Mod : UserMod2
	{
		public override void OnLoad(Harmony harmony)
		{
			PUtil.InitLibrary(false);
			new POptions().RegisterOptions(this, typeof(Config));
			// Before anything reads Config.Instance, which loads the file once.
			Config.ImportOldFile(path);
			WorldStrings.Register();
			base.OnLoad(harmony);
			Debug.Log("[RelentlessGeysers] Loaded");
		}
	}

	/// <summary>
	/// Names for the custom start (worldgen/clusters/RelentlessSwamp.yaml and
	/// worldgen/worlds/RelentlessSwamp.yaml refer to these keys).
	/// </summary>
	public static class WorldStrings
	{
		public static void Register()
		{
			Strings.Add("STRINGS.CLUSTER_NAMES.RELENTLESS_SWAMP.NAME", "Relentless Swamp");
			int volcanoes = VolcanoPlacement.CoreVolcanoCount;
			string volcanoText = volcanoes == 1 ? "one volcano" : volcanoes == 2 ? "two volcanoes" : "three volcanoes";
			Strings.Add("STRINGS.CLUSTER_NAMES.RELENTLESS_SWAMP.DESCRIPTION",
				"A Metallic Swampy moonlet cluster built for Relentless Geysers. The starting world is always Geoactive with a Subsurface Ocean and Slime Molds, has extra water geysers, " + volcanoText + " in its core, and an infected polluted water geyser erupting beside the Printing Pod.");
			Strings.Add("STRINGS.WORLDS.RELENTLESS_SWAMP.NAME", "Relentless Swamp");
			Strings.Add("STRINGS.WORLDS.RELENTLESS_SWAMP.DESCRIPTION",
				"A swampy, metal-rich world riddled with geysers that never stop. One of them is already flooding the Printing Pod with infected polluted water.\n\n<smallcaps>Deal with every geyser, or this world will flood and melt.</smallcaps>");
		}
	}

	/// <summary>The game rebuilds its string table when the language loads, so register again afterwards.</summary>
	[HarmonyPatch(typeof(Localization), nameof(Localization.Initialize))]
	public static class Localization_Initialize_Patch
	{
		public static void Postfix()
		{
			WorldStrings.Register();
		}
	}

	/// <summary>
	/// The sim stops a geyser's emitter once the surrounding pressure passes this value.
	/// Reporting an absurdly high limit means that never happens (this also overrides geotuners).
	/// </summary>
	[HarmonyPatch(typeof(GeyserConfigurator.GeyserInstanceConfiguration), nameof(GeyserConfigurator.GeyserInstanceConfiguration.GetMaxPressure))]
	public static class GeyserInstanceConfiguration_GetMaxPressure_Patch
	{
		public const float UNLIMITED = 1e10f;

		public static void Postfix(ref float __result)
		{
			if (Config.Instance.GeysersNeverOverpressure)
			{
				__result = UNLIMITED;
			}
		}
	}

	/// <summary>Lets each geyser smash its way out of whatever is plugging it.</summary>
	[HarmonyPatch(typeof(Geyser), "OnSpawn")]
	public static class Geyser_OnSpawn_Patch
	{
		public static void Postfix(Geyser __instance)
		{
			if (Config.Instance.GeysersBreakEntombment)
			{
				__instance.gameObject.AddOrGet<GeyserBreakout>();
			}
		}
	}

	/// <summary>Starts the world-wide pressure scan and the displaced-fluid keeper whenever a save is loaded.</summary>
	[HarmonyPatch(typeof(Game), "OnSpawn")]
	public static class Game_OnSpawn_Patch
	{
		public static void Postfix(Game __instance)
		{
			if (Config.Instance.PressureDamage)
			{
				__instance.gameObject.AddOrGet<PressureDamageMonitor>();
			}
			if (Config.Instance.DisplacedFluidsKeepMass)
			{
				__instance.gameObject.AddOrGet<DisplacedFluids>();
			}
		}
	}
}
