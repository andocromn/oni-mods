using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace FlexibleWaterCooler
{
	/// <summary>
	/// Mad Hatter: when a duplicant is free to pick a new errand, they pick one at random instead
	/// of going by priority. Anything above ordinary errands (needs, emergencies, compulsory
	/// chores) still comes first, and once started they see the errand through, since vanilla
	/// only lets more urgent chores interrupt.
	/// </summary>
	[HarmonyPatch(typeof(ChoreConsumer), "ChooseChore")]
	public static class ChoreConsumer_ChooseChore_Patch
	{
		private static readonly List<int> candidates = new List<int>();
		private static readonly HashSet<ChoreType> seenTypes = new HashSet<ChoreType>();

		public static bool Prefix(ChoreConsumer __instance, ref Chore.Precondition.Context out_context,
			List<Chore.Precondition.Context> succeeded_contexts, ref bool __result)
		{
			if (succeeded_contexts == null || succeeded_contexts.Count == 0 ||
				__instance.choreDriver == null || __instance.choreDriver.GetCurrentChore() != null ||
				!BuffChecks.Has(__instance.gameObject, DrinkEffects.MAD_HATTER))
			{
				return true;
			}

			// The list is sorted with the most pressing chore last; vanilla takes the last success.
			// If that is anything above an ordinary errand, let vanilla have it.
			int best = -1;
			for (int i = succeeded_contexts.Count - 1; i >= 0; i--)
			{
				if (succeeded_contexts[i].IsSuccess())
				{
					best = i;
					break;
				}
			}
			if (best < 0 || succeeded_contexts[best].masterPriority.priority_class != PriorityScreen.PriorityClass.basic)
			{
				return true;
			}

			// One candidate per kind of errand, the best of each, so a hundred sweeping errands
			// don't drown out the one thing worth doing.
			candidates.Clear();
			seenTypes.Clear();
			for (int i = succeeded_contexts.Count - 1; i >= 0; i--)
			{
				Chore.Precondition.Context context = succeeded_contexts[i];
				if (!context.IsSuccess() || context.masterPriority.priority_class != PriorityScreen.PriorityClass.basic ||
					context.chore == null || !seenTypes.Add(context.chore.choreType))
				{
					continue;
				}
				candidates.Add(i);
			}
			if (candidates.Count == 0)
			{
				return true;
			}

			out_context = succeeded_contexts[candidates[Random.Range(0, candidates.Count)]];
			__result = true;
			return false;
		}
	}
}
