using System.Collections.Generic;
using HarmonyLib;
using KMod;

namespace GeyserCalculation
{
	public class Mod : UserMod2
	{
		public override void OnLoad(Harmony harmony)
		{
			base.OnLoad(harmony);
			Debug.Log("[GeyserCalculation] Loaded");
		}
	}

	/// <summary>
	/// The Quality of Life update replaced Geyser.GetDescriptors(GameObject) with
	/// CollectDescriptors(GameObject, List&lt;Descriptor&gt;), which is why the old
	/// Automatic Geyser Calculation mod no longer applies. The info panel and the
	/// codex both go through CollectDescriptors now, so appending here covers both.
	/// </summary>
	[HarmonyPatch(typeof(Geyser), "CollectDescriptors")]
	public static class Geyser_CollectDescriptors_Patch
	{
		public static void Postfix(Geyser __instance, List<Descriptor> descriptors)
		{
			if (__instance == null || __instance.configuration == null || descriptors == null)
			{
				return;
			}
			GeyserDescriptors.Append(__instance, descriptors);
		}
	}
}
