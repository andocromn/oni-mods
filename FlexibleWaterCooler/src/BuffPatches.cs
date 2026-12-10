using System;
using System.Reflection;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace FlexibleWaterCooler
{
	internal static class BuffChecks
	{
		public static bool Has(GameObject duplicant, string effect)
		{
			Effects effects = duplicant != null ? duplicant.GetComponent<Effects>() : null;
			return effects != null && effects.HasEffect(effect);
		}

		public static bool Chlorinated(GameObject duplicant) => Has(duplicant, DrinkEffects.CHLORINATED);
	}

	/// <summary>
	/// Magma Skin: standing in magma doesn't scald. The monitor judges heat by a running average
	/// of the surroundings, so while in magma that average is reset to body temperature; once
	/// out, it builds from whatever is around them, and other hot liquids or gases burn as usual.
	/// </summary>
	[HarmonyPatch]
	public static class ScaldingMonitor_IsScalding_Patch
	{
		private static Action<ScaldingMonitor.Instance> resetAverage;

		public static MethodBase TargetMethod()
		{
			return AccessTools.Method(typeof(ScaldingMonitor.Instance), "IsScalding");
		}

		public static bool Prefix(ScaldingMonitor.Instance __instance, ref bool __result)
		{
			GameObject duplicant = __instance.gameObject;
			int cell = Grid.PosToCell(duplicant);
			if (!Grid.IsValidCell(cell) || Grid.Element[cell].id != SimHashes.Magma || !BuffChecks.Has(duplicant, DrinkEffects.MAGMA_WALKER))
			{
				return true;
			}
			if (resetAverage == null)
			{
				resetAverage = AccessTools.MethodDelegate<Action<ScaldingMonitor.Instance>>(
					AccessTools.Method(typeof(ScaldingMonitor.Instance), "ResetExternalTemperatureAverage"));
			}
			resetAverage(__instance);
			__result = false;
			return false;
		}
	}

	/// <summary>
	/// Toasty Surroundings is judged apart from scalding, by how much heat the duplicant takes in.
	/// Dupe of Steel and Iron Dupe shrug it off anywhere; Magma Skin only while standing in magma.
	/// </summary>
	[HarmonyPatch]
	public static class ExternalTemperatureMonitor_IsTooHot_Patch
	{
		public static MethodBase TargetMethod()
		{
			return AccessTools.Method(typeof(ExternalTemperatureMonitor.Instance), "IsTooHot");
		}

		public static void Postfix(ExternalTemperatureMonitor.Instance __instance, ref bool __result)
		{
			if (!__result)
			{
				return;
			}
			GameObject duplicant = __instance.gameObject;
			if (BuffChecks.Has(duplicant, DrinkEffects.STEEL) || BuffChecks.Has(duplicant, DrinkEffects.IRON_DUPE))
			{
				__result = false;
				return;
			}
			int cell = Grid.PosToCell(duplicant);
			if (Grid.IsValidCell(cell) && Grid.Element[cell].id == SimHashes.Magma && BuffChecks.Has(duplicant, DrinkEffects.MAGMA_WALKER))
			{
				__result = false;
			}
		}
	}

	/// <summary>
	/// Chlorinated: toilets add no food poisoning germs to the waste or to the duplicant's hands
	/// after a chlorinated duplicant uses them. Patched by blanking the toilet's germ counts for
	/// the length of the call.
	/// </summary>
	public static class ChlorinatedToilets
	{
		public struct Saved
		{
			public bool Active;
			public int PerFlush;
			public int OnDupe;
		}

		public static Saved Blank(ref int perFlush, ref int onDupe, WorkerBase worker)
		{
			if (worker == null || !BuffChecks.Chlorinated(worker.gameObject))
			{
				return default;
			}
			Saved saved = new Saved { Active = true, PerFlush = perFlush, OnDupe = onDupe };
			perFlush = 0;
			onDupe = 0;
			return saved;
		}

		public static void Restore(ref int perFlush, ref int onDupe, Saved saved)
		{
			if (saved.Active)
			{
				perFlush = saved.PerFlush;
				onDupe = saved.OnDupe;
			}
		}
	}

	[HarmonyPatch(typeof(Toilet), nameof(Toilet.FlushMultiple))]
	public static class Toilet_FlushMultiple_Patch
	{
		public static void Prefix(Toilet __instance, WorkerBase __0, out ChlorinatedToilets.Saved __state)
		{
			__state = ChlorinatedToilets.Blank(ref __instance.diseasePerFlush, ref __instance.diseaseOnDupePerFlush, __0);
		}

		public static void Postfix(Toilet __instance, ChlorinatedToilets.Saved __state)
		{
			ChlorinatedToilets.Restore(ref __instance.diseasePerFlush, ref __instance.diseaseOnDupePerFlush, __state);
		}
	}

	[HarmonyPatch]
	public static class FlushToilet_Patch
	{
		public static System.Collections.Generic.IEnumerable<MethodBase> TargetMethods()
		{
			yield return AccessTools.Method(typeof(FlushToilet), "Flush");
			yield return AccessTools.Method(typeof(FlushToilet), "AddDisseaseToWorker");
		}

		public static void Prefix(FlushToilet __instance, WorkerBase __0, out ChlorinatedToilets.Saved __state)
		{
			__state = ChlorinatedToilets.Blank(ref __instance.diseasePerFlush, ref __instance.diseaseOnDupePerFlush, __0);
		}

		public static void Postfix(FlushToilet __instance, ChlorinatedToilets.Saved __state)
		{
			ChlorinatedToilets.Restore(ref __instance.diseasePerFlush, ref __instance.diseaseOnDupePerFlush, __state);
		}
	}

	/// <summary>Chlorinated: an accident leaves no food poisoning germs either.</summary>
	[HarmonyPatch(typeof(PeeChore.StatesInstance), nameof(PeeChore.StatesInstance.SpawnDirtyWater))]
	public static class PeeChore_SpawnDirtyWater_Patch
	{
		public static void Prefix(PeeChore.StatesInstance __instance, out int? __state)
		{
			__state = null;
			if (BuffChecks.Chlorinated(__instance.gameObject))
			{
				TUNING.DUPLICANTSTATS.SECRETIONS secretions = TUNING.DUPLICANTSTATS.STANDARD.Secretions;
				__state = secretions.DISEASE_PER_PEE;
				secretions.DISEASE_PER_PEE = 0;
			}
		}

		public static void Postfix(int? __state)
		{
			if (__state.HasValue)
			{
				TUNING.DUPLICANTSTATS.STANDARD.Secretions.DISEASE_PER_PEE = __state.Value;
			}
		}
	}
}
