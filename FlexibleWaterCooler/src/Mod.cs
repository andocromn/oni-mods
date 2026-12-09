using HarmonyLib;
using KMod;
using UnityEngine;

namespace FlexibleWaterCooler
{
	public class Mod : UserMod2
	{
		public override void OnLoad(Harmony harmony)
		{
			base.OnLoad(harmony);
			Debug.Log("[FlexibleWaterCooler] Loaded");
		}
	}

	public static class Tuning
	{
		/// <summary>
		/// The cooler is 2x2 with cells (0,0)-(1,1). Duplicants stand in the bottom row to drink;
		/// the pipe input goes bottom-left, behind them.
		/// </summary>
		public static readonly CellOffset InputOffset = new CellOffset(0, 0);

		// Vanilla values, see WaterCoolerConfig.
		public const float CAPACITY_KG = 10f;
	}

	/// <summary>Gives the cooler a liquid input port.</summary>
	[HarmonyPatch(typeof(WaterCoolerConfig), nameof(WaterCoolerConfig.CreateBuildingDef))]
	public static class WaterCoolerConfig_CreateBuildingDef_Patch
	{
		public static void Postfix(BuildingDef __result)
		{
			__result.InputConduitType = ConduitType.Liquid;
			__result.UtilityInputOffset = Tuning.InputOffset;
		}
	}

	/// <summary>
	/// Adds a pipe consumer that takes any liquid. Vanilla hand delivery stays;
	/// <see cref="WaterCoolerPiping"/> pauses it while a pipe is connected.
	/// </summary>
	[HarmonyPatch(typeof(WaterCoolerConfig), nameof(WaterCoolerConfig.ConfigureBuildingTemplate))]
	public static class WaterCoolerConfig_ConfigureBuildingTemplate_Patch
	{
		public static void Postfix(GameObject go)
		{
			Storage storage = go.AddOrGet<Storage>();

			ConduitConsumer consumer = go.AddOrGet<ConduitConsumer>();
			consumer.conduitType = ConduitType.Liquid;
			consumer.storage = storage;
			consumer.capacityTag = GameTags.Any;
			consumer.capacityKG = Tuning.CAPACITY_KG;
			consumer.forceAlwaysSatisfied = true;
			consumer.wrongElementResult = ConduitConsumer.WrongElementResult.Store;

			go.AddOrGet<WaterCoolerPiping>();
		}
	}
}
