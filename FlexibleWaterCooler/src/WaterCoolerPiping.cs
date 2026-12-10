using HarmonyLib;
using UnityEngine;

namespace FlexibleWaterCooler
{
	/// <summary>
	/// Switches the cooler between piped and hand-delivered supply: while a pipe is attached to
	/// its input, deliveries stop and it serves whatever liquid arrives; without one, duplicants
	/// bring the chosen beverage by hand as in vanilla.
	/// </summary>
	public class WaterCoolerPiping : KMonoBehaviour
	{
		private int inputCell = Grid.InvalidCell;
		private ManualDeliveryKG delivery;
		private RequireInputs requireInputs;
		private int connectionChangedHandle = -1;

		public bool IsPiped { get; private set; }

		/// <summary>What was last drunk here, for when that drink emptied the cooler.</summary>
		public bool LastDrinkValid;
		public SimHashes LastDrinkElement;
		public float LastDrinkTemperature;

		protected override void OnSpawn()
		{
			base.OnSpawn();

			inputCell = GetComponent<Building>().GetUtilityInputCell();
			delivery = GetComponent<ManualDeliveryKG>();
			requireInputs = GetComponent<RequireInputs>();
			if (requireInputs != null)
			{
				// Keep serving from the tank while the pipe is momentarily empty.
				requireInputs.requireConduitHasMass = false;
			}

			connectionChangedHandle = Subscribe((int)GameHashes.ConduitConnectionChanged, _ => Refresh());
			Refresh();
		}

		protected override void OnCleanUp()
		{
			if (connectionChangedHandle != -1)
			{
				Unsubscribe(connectionChangedHandle);
			}
			base.OnCleanUp();
		}

		private void Refresh()
		{
			IsPiped = Grid.IsValidCell(inputCell) && Grid.Objects[inputCell, (int)ObjectLayer.LiquidConduit] != null;

			if (requireInputs != null)
			{
				// Without a pipe the cooler must not sit there demanding one.
				requireInputs.SetRequirements(requireInputs.RequiresPower, IsPiped);
			}
			if (delivery != null)
			{
				delivery.Pause(IsPiped, "Liquid is piped in");
			}
		}

		/// <summary>
		/// The liquid with the most mass in the cooler's storage, or null if it holds none.
		/// That is what the next duplicant drinks.
		/// </summary>
		public static GameObject NextDrink(Storage storage)
		{
			GameObject best = null;
			float bestMass = 0f;
			if (storage == null)
			{
				return null;
			}
			foreach (GameObject item in storage.items)
			{
				if (item == null)
				{
					continue;
				}
				PrimaryElement pe = item.GetComponent<PrimaryElement>();
				if (pe != null && pe.Element.IsLiquid && pe.Mass > bestMass)
				{
					best = item;
					bestMass = pe.Mass;
				}
			}
			return best;
		}
	}

	/// <summary>
	/// The cooler decides what to serve, what to make chores for and how to tint its bottle from
	/// <see cref="WaterCooler.ChosenBeverage"/>. Report the liquid actually in storage instead, so
	/// a cooler fed polluted water, brine or anything else serves it.
	/// </summary>
	[HarmonyPatch(typeof(WaterCooler), nameof(WaterCooler.ChosenBeverage), MethodType.Getter)]
	public static class WaterCooler_ChosenBeverage_Patch
	{
		public static void Postfix(WaterCooler __instance, ref Tag __result)
		{
			GameObject drink = WaterCoolerPiping.NextDrink(__instance.GetComponent<Storage>());
			if (drink != null)
			{
				__result = drink.PrefabID();
			}
		}
	}

	/// <summary>
	/// A piped cooler serves whatever the pipe brings, so its beverage picker would do nothing:
	/// hide it while a pipe is attached.
	/// </summary>
	[HarmonyPatch(typeof(FewOptionSideScreen), nameof(FewOptionSideScreen.IsValidForTarget))]
	public static class FewOptionSideScreen_IsValidForTarget_Patch
	{
		public static void Postfix(GameObject target, ref bool __result)
		{
			if (__result && target != null && target.GetComponent<WaterCooler>() != null)
			{
				WaterCoolerPiping piping = target.GetComponent<WaterCoolerPiping>();
				if (piping != null && piping.IsPiped)
				{
					__result = false;
				}
			}
		}
	}

	/// <summary>The beverage picker keeps showing the player's choice for hand delivery.</summary>
	[HarmonyPatch(typeof(WaterCooler), nameof(WaterCooler.GetSelectedOption))]
	public static class WaterCooler_GetSelectedOption_Patch
	{
		private static readonly AccessTools.FieldRef<WaterCooler, Tag> chosenBeverage =
			AccessTools.FieldRefAccess<WaterCooler, Tag>("chosenBeverage");

		public static bool Prefix(WaterCooler __instance, ref Tag __result)
		{
			__result = chosenBeverage(__instance);
			return false;
		}
	}
}
