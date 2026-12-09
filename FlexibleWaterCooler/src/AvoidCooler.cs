using System.Reflection;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace FlexibleWaterCooler
{
	/// <summary>
	/// Duplicants with Drank Something Awful stay away from Water Coolers until it wears off,
	/// both for a drink and to cool down when overheated.
	/// </summary>
	public static class AvoidCooler
	{
		public static bool ShouldAvoid(GameObject duplicant)
		{
			if (duplicant == null)
			{
				return false;
			}
			Effects effects = duplicant.GetComponent<Effects>();
			return effects != null && effects.HasEffect(DrinkEffects.POISONED);
		}

		public static readonly Chore.Precondition NotPoisoned = new Chore.Precondition
		{
			id = "FlexibleWaterCooler_NotPoisoned",
			description = "Drank something awful from a Water Cooler",
			fn = (ref Chore.Precondition.Context context, object data) => !ShouldAvoid(context.consumerState.gameObject),
		};
	}

	/// <summary>The drink-and-socialize chore at the cooler.</summary>
	[HarmonyPatch(typeof(WaterCoolerChore), MethodType.Constructor,
		new[] { typeof(IStateMachineTarget), typeof(Workable), typeof(System.Action<Chore>), typeof(System.Action<Chore>), typeof(System.Action<Chore>) })]
	public static class WaterCoolerChore_Constructor_Patch
	{
		public static void Postfix(WaterCoolerChore __instance)
		{
			__instance.AddPrecondition(AvoidCooler.NotPoisoned, null);
		}
	}

	/// <summary>
	/// Overheated duplicants look for the nearest cooling station, which includes the cooler.
	/// Make the cooler unreachable for anyone avoiding it so they pick another.
	/// </summary>
	[HarmonyPatch]
	public static class HeatImmunityProvider_GetBestAvailableCell_Patch
	{
		public static MethodBase TargetMethod()
		{
			return AccessTools.Method(typeof(EffectImmunityProviderStation<HeatImmunityProvider.Instance>.BaseInstance), "GetBestAvailableCell");
		}

		public static bool Prefix(StateMachine.Instance __instance, Navigator __0, ref int __1, ref int __result)
		{
			GameObject station = __instance.GetMaster()?.gameObject;
			if (station == null || station.GetComponent<WaterCooler>() == null || __0 == null || !AvoidCooler.ShouldAvoid(__0.gameObject))
			{
				return true;
			}
			__1 = int.MaxValue;
			__result = Grid.InvalidCell;
			return false;
		}
	}
}
