using System;
using System.Collections.Generic;
using HarmonyLib;
using Klei;
using Klei.AI;
using UnityEngine;

namespace FlexibleSodaFountain
{
	/// <summary>
	/// Flexible Water Cooler's drink effects, found by reflection once all mods are loaded. With
	/// that mod installed, sodas can be made from other gases and liquids and carry their effects;
	/// without it, the fountain takes only water and carbon dioxide, as in vanilla.
	/// </summary>
	internal static class DrinkLibrary
	{
		private static Func<SimHashes, bool> isSodaGas;
		private static Action<GameObject, SimHashes, float, float, SimHashes> applySoda;

		public static bool Available => isSodaGas != null && applySoda != null;

		public static void Find()
		{
			isSodaGas = null;
			applySoda = null;
			Type api = AccessTools.TypeByName("FlexibleWaterCooler.DrinkApi");
			if (api == null)
			{
				Debug.Log("[FlexibleSodaFountain] Flexible Water Cooler not installed: water and carbon dioxide only");
				return;
			}
			try
			{
				isSodaGas = AccessTools.MethodDelegate<Func<SimHashes, bool>>(AccessTools.Method(api, "IsSodaGas"));
				applySoda = AccessTools.MethodDelegate<Action<GameObject, SimHashes, float, float, SimHashes>>(AccessTools.Method(api, "ApplySoda"));
				Debug.Log("[FlexibleSodaFountain] Using Flexible Water Cooler's drink effects");
			}
			catch (Exception e)
			{
				isSodaGas = null;
				applySoda = null;
				Debug.LogWarning("[FlexibleSodaFountain] Couldn't use Flexible Water Cooler's drink effects: " + e.Message);
			}
		}

		public static bool IsSodaGas(SimHashes gas) => isSodaGas != null && isSodaGas(gas);

		public static void ApplySoda(GameObject duplicant, SimHashes liquid, float liquidTemperature, float liquidMass, SimHashes gas)
		{
			applySoda?.Invoke(duplicant, liquid, liquidTemperature, liquidMass, gas);
		}
	}

	/// <summary>What the fountain accepts, and which of what it holds goes into the next soda.</summary>
	public static class SodaIngredients
	{
		/// <summary>
		/// 20 °C. A liquid must be liquid here to go into a soda. Sap and resin freeze at exactly
		/// this temperature and count as liquid.
		/// </summary>
		public const float ROOM_TEMPERATURE_K = 293.15f;

		public struct Pick
		{
			public SimHashes Element;
			public float Mass;
			public float Temperature;
		}

		public static bool AcceptsGas(SimHashes element)
		{
			return element == SimHashes.CarbonDioxide || (DrinkLibrary.Available && DrinkLibrary.IsSodaGas(element));
		}

		public static bool AcceptsLiquid(Element element)
		{
			if (element == null)
			{
				return false;
			}
			if (element.id == SimHashes.Water)
			{
				return true;
			}
			if (!DrinkLibrary.Available || !element.IsLiquid)
			{
				return false;
			}
			// Freezes at 27 °C, but close enough.
			if (element.id == SimHashes.NuclearWaste)
			{
				return true;
			}
			return
				element.lowTemp <= ROOM_TEMPERATURE_K && element.highTemp > ROOM_TEMPERATURE_K;
		}

		public static bool PickGas(Storage storage, float minimum, out Pick pick)
		{
			return PickMost(storage, minimum, true, out pick);
		}

		public static bool PickLiquid(Storage storage, float minimum, out Pick pick)
		{
			return PickMost(storage, minimum, false, out pick);
		}

		/// <summary>
		/// The accepted gas (or liquid) the fountain holds the most of, if there's at least
		/// <paramref name="minimum"/> of it.
		/// </summary>
		private static bool PickMost(Storage storage, float minimum, bool gas, out Pick pick)
		{
			pick = default;
			if (storage == null)
			{
				return false;
			}
			Dictionary<SimHashes, Pick> totals = new Dictionary<SimHashes, Pick>();
			foreach (GameObject item in storage.items)
			{
				PrimaryElement pe = item != null ? item.GetComponent<PrimaryElement>() : null;
				if (pe == null || pe.Mass <= 0f)
				{
					continue;
				}
				Element element = pe.Element;
				bool accepted = gas ? element.IsGas && AcceptsGas(element.id) : element.IsLiquid && AcceptsLiquid(element);
				if (!accepted)
				{
					continue;
				}
				totals.TryGetValue(element.id, out Pick total);
				total.Element = element.id;
				total.Temperature = total.Mass > 0f ? total.Temperature : pe.Temperature;
				total.Mass += pe.Mass;
				totals[element.id] = total;
			}
			bool found = false;
			foreach (Pick total in totals.Values)
			{
				if (total.Mass >= minimum && (!found || total.Mass > pick.Mass))
				{
					pick = total;
					found = true;
				}
			}
			return found;
		}

		/// <summary>Mass of gases (or liquids) in storage other than <paramref name="except"/>.</summary>
		public static float StoredOther(Storage storage, bool gas, SimHashes except)
		{
			float mass = 0f;
			if (storage == null)
			{
				return 0f;
			}
			foreach (GameObject item in storage.items)
			{
				PrimaryElement pe = item != null ? item.GetComponent<PrimaryElement>() : null;
				if (pe != null && pe.ElementID != except && (gas ? pe.Element.IsGas : pe.Element.IsLiquid))
				{
					mass += pe.Mass;
				}
			}
			return mass;
		}
	}

	/// <summary>
	/// A pipe consumer only takes in what matches its one tag, and dumps anything else, damaging
	/// the building. Before each pipe update on a soda fountain, point the tag at whatever is
	/// arriving if the fountain accepts it, with room left for it beside what's already stored.
	/// Otherwise leave it at water (or carbon dioxide), so anything else is dumped as before.
	/// </summary>
	[HarmonyPatch(typeof(ConduitConsumer), "Consume")]
	public static class ConduitConsumer_Consume_Patch
	{
		private static readonly AccessTools.FieldRef<ConduitConsumer, int> utilityCell =
			AccessTools.FieldRefAccess<ConduitConsumer, int>("utilityCell");

		public static void Prefix(ConduitConsumer __instance, ConduitFlow __1)
		{
			if (!SodaFountainPiping.Consumers.Contains(__instance))
			{
				return;
			}
			bool gas = __instance.conduitType == ConduitType.Gas;
			float capacity = gas ? Ports.CO2_CAPACITY_KG : Ports.WATER_CAPACITY_KG;
			__instance.capacityTag = gas ? SimHashes.CarbonDioxide.CreateTag() : SimHashes.Water.CreateTag();
			__instance.capacityKG = capacity;

			int cell = utilityCell(__instance);
			if (__1 == null || !Grid.IsValidCell(cell))
			{
				return;
			}
			ConduitFlow.ConduitContents contents = __1.GetContents(cell);
			if (contents.mass <= 0f)
			{
				return;
			}
			Element element = ElementLoader.FindElementByHash(contents.element);
			bool accepted = element != null && (gas ? element.IsGas && SodaIngredients.AcceptsGas(element.id) : SodaIngredients.AcceptsLiquid(element));
			if (accepted)
			{
				__instance.capacityTag = element.tag;
				__instance.capacityKG = Mathf.Max(0f, capacity - SodaIngredients.StoredOther(__instance.storage, gas, element.id));
			}
		}
	}

	/// <summary>Vanilla is ready with 5 kg of water and 1 kg of carbon dioxide; accept any soda ingredients.</summary>
	[HarmonyPatch]
	public static class SodaFountain_IsReady_Patch
	{
		public static System.Reflection.MethodBase TargetMethod()
		{
			return AccessTools.Method(AccessTools.Inner(typeof(SodaFountain), "States"), "IsReady");
		}

		public static bool Prefix(StateMachine.Instance __0, ref bool __result)
		{
			SodaFountain fountain = __0.GetComponent<SodaFountain>();
			Storage storage = __0.GetComponent<Storage>();
			__result = fountain != null &&
				SodaIngredients.PickLiquid(storage, fountain.waterMassPerUse, out _) &&
				SodaIngredients.PickGas(storage, fountain.ingredientMassPerUse, out _);
			return false;
		}
	}

	/// <summary>
	/// Serving a soda: the same as vanilla (germs, the soda's effects, no longer Thirsty), but with
	/// whichever liquid and gas the fountain holds, then that liquid's and gas's own effects.
	/// </summary>
	[HarmonyPatch(typeof(SodaFountainWorkable), "OnCompleteWork")]
	public static class SodaFountainWorkable_OnCompleteWork_Patch
	{
		public static bool Prefix(SodaFountainWorkable __instance, WorkerBase __0)
		{
			SodaFountain fountain = __instance.GetComponent<SodaFountain>();
			Storage storage = __instance.GetComponent<Storage>();
			if (fountain == null || __0 == null ||
				!SodaIngredients.PickLiquid(storage, fountain.waterMassPerUse, out SodaIngredients.Pick liquid) ||
				!SodaIngredients.PickGas(storage, fountain.ingredientMassPerUse, out SodaIngredients.Pick gas))
			{
				return true;
			}

			Tag liquidTag = liquid.Element.CreateTag();
			Tag gasTag = gas.Element.CreateTag();
			storage.ConsumeAndGetDisease(liquidTag, fountain.waterMassPerUse, out float drunk, out SimUtil.DiseaseInfo liquidGerms, out float _);
			storage.ConsumeAndGetDisease(gasTag, fountain.ingredientMassPerUse, out float _, out SimUtil.DiseaseInfo gasGerms, out float _);

			GermExposureMonitor.Instance exposure = __0.GetSMI<GermExposureMonitor.Instance>();
			if (exposure != null)
			{
				exposure.TryInjectDisease(liquidGerms.idx, liquidGerms.count, liquidTag, Sickness.InfectionVector.Digestion);
				exposure.TryInjectDisease(gasGerms.idx, gasGerms.count, gasTag, Sickness.InfectionVector.Digestion);
			}

			Effects effects = __0.GetComponent<Effects>();
			if (effects != null)
			{
				if (!string.IsNullOrEmpty(fountain.specificEffect))
				{
					effects.Add(fountain.specificEffect, true);
				}
				if (!string.IsNullOrEmpty(fountain.trackingEffect))
				{
					effects.Add(fountain.trackingEffect, true);
				}
				effects.Remove("Thirsty");
			}

			if (DrinkLibrary.Available)
			{
				DrinkLibrary.ApplySoda(__0.gameObject, liquid.Element, liquid.Temperature, drunk, gas.Element);
			}
			return false;
		}
	}
}
