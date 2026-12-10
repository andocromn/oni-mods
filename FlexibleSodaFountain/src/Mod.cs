using HarmonyLib;
using KMod;
using UnityEngine;

namespace FlexibleSodaFountain
{
	public class Mod : UserMod2
	{
		public override void OnLoad(Harmony harmony)
		{
			base.OnLoad(harmony);
			Debug.Log("[FlexibleSodaFountain] Loaded");
		}

		public override void OnAllModsLoaded(Harmony harmony, System.Collections.Generic.IReadOnlyList<KMod.Mod> mods)
		{
			base.OnAllModsLoaded(harmony, mods);
			DrinkLibrary.Find();
		}
	}

	public static class Ports
	{
		/// <summary>
		/// The soda fountain is 2x2 with cells (0,0)-(1,1). Vanilla puts the water input at (1,1)
		/// and power at (1,0); the new carbon dioxide input goes top-left.
		/// </summary>
		public static readonly ConduitPortInfo CO2Input = new ConduitPortInfo(ConduitType.Gas, new CellOffset(0, 1));

		// Vanilla values, see SodaFountainConfig.
		public const float CO2_CAPACITY_KG = 4f;
		public const float WATER_CAPACITY_KG = 20f;
		public const float WATER_PER_USE_KG = 5f;
	}

	/// <summary>
	/// Vanilla gives the fountain a liquid pipe consumer for water and a manual delivery for CO2.
	/// Add the missing halves: a gas pipe consumer for CO2 and a manual delivery for water.
	/// <see cref="SodaFountainPiping"/> decides at runtime which of each pair is in use.
	/// </summary>
	[HarmonyPatch(typeof(SodaFountainConfig), nameof(SodaFountainConfig.ConfigureBuildingTemplate))]
	public static class SodaFountainConfig_ConfigureBuildingTemplate_Patch
	{
		public static void Postfix(GameObject go)
		{
			Storage storage = go.AddOrGet<Storage>();

			// Must be added after the vanilla water consumer: RequireInputs and friends pick up
			// the first ConduitConsumer on the building, which has to stay the water one.
			ConduitConsumer co2Consumer = go.AddComponent<ConduitConsumer>();
			co2Consumer.conduitType = ConduitType.Gas;
			co2Consumer.capacityTag = ElementLoader.FindElementByHash(SimHashes.CarbonDioxide).tag;
			co2Consumer.capacityKG = Ports.CO2_CAPACITY_KG;
			co2Consumer.wrongElementResult = ConduitConsumer.WrongElementResult.Dump;
			co2Consumer.forceAlwaysSatisfied = true;
			co2Consumer.useSecondaryInput = true;

			ManualDeliveryKG waterDelivery = go.AddComponent<ManualDeliveryKG>();
			waterDelivery.SetStorage(storage);
			waterDelivery.RequestedItemTag = SimHashes.Water.CreateTag();
			waterDelivery.capacity = Ports.WATER_CAPACITY_KG;
			waterDelivery.refillMass = Ports.WATER_PER_USE_KG;
			waterDelivery.MinimumMass = Ports.WATER_PER_USE_KG;
			waterDelivery.choreTypeIDHash = Db.Get().ChoreTypes.MachineFetch.IdHash;

			go.AddOrGet<SodaFountainPiping>();
		}
	}

	/// <summary>Shows the CO2 port on the placement preview.</summary>
	[HarmonyPatch(typeof(IBuildingConfig), nameof(IBuildingConfig.DoPostConfigurePreview))]
	public static class IBuildingConfig_DoPostConfigurePreview_Patch
	{
		public static void Postfix(IBuildingConfig __instance, GameObject go)
		{
			if (__instance is SodaFountainConfig)
			{
				go.AddComponent<ConduitSecondaryInput>().portInfo = Ports.CO2Input;
			}
		}
	}

	/// <summary>Shows the CO2 port while the fountain is still under construction.</summary>
	[HarmonyPatch(typeof(IBuildingConfig), nameof(IBuildingConfig.DoPostConfigureUnderConstruction))]
	public static class IBuildingConfig_DoPostConfigureUnderConstruction_Patch
	{
		public static void Postfix(IBuildingConfig __instance, GameObject go)
		{
			if (__instance is SodaFountainConfig)
			{
				go.AddComponent<ConduitSecondaryInput>().portInfo = Ports.CO2Input;
			}
		}
	}
}
