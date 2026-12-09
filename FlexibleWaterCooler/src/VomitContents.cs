using System.Runtime.CompilerServices;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace FlexibleWaterCooler
{
	/// <summary>
	/// What a duplicant brings back up after a bad drink: the drink itself on top of the usual
	/// polluted water, with germs in both.
	/// </summary>
	public class VomitContents
	{
		public SimHashes Element;
		public float Mass;
		public string Germs;

		private static readonly ConditionalWeakTable<VomitChore.StatesInstance, VomitContents> chores =
			new ConditionalWeakTable<VomitChore.StatesInstance, VomitContents>();

		public static void Attach(VomitChore.StatesInstance smi, VomitContents contents)
		{
			if (smi != null && contents != null)
			{
				chores.Remove(smi);
				chores.Add(smi, contents);
			}
		}

		public static VomitContents For(VomitChore.StatesInstance smi)
		{
			return smi != null && chores.TryGetValue(smi, out VomitContents contents) ? contents : null;
		}
	}

	/// <summary>
	/// Vanilla vomit is germ-free polluted water, spat out a little each frame of the animation.
	/// For a vomit this mod started, spit out the same polluted water plus a matching share of
	/// the drink, both carrying the drink's germs.
	/// </summary>
	[HarmonyPatch(typeof(VomitChore.StatesInstance), nameof(VomitChore.StatesInstance.SpawnVomitLiquid))]
	public static class VomitChore_SpawnVomitLiquid_Patch
	{
		public static bool Prefix(VomitChore.StatesInstance __instance, float dt, SimHashes element)
		{
			VomitContents contents = VomitContents.For(__instance);
			if (contents == null || dt <= 0f)
			{
				return true;
			}

			float animTime = __instance.GetComponent<KBatchedAnimController>()?.CurrentAnim?.totalTime ?? 0f;
			if (animTime <= 0f)
			{
				return true;
			}
			float share = dt / animTime;

			// Chlorinated duplicants bring up no germs.
			Disease disease = BuffChecks.Chlorinated(__instance.gameObject) ? null : Db.Get().Diseases.TryGet(contents.Germs);
			byte germIndex = disease != null ? Db.Get().Diseases.GetIndex(disease.IdHash) : byte.MaxValue;
			float bodyTemperature = Db.Get().Amounts.Temperature.Lookup(__instance.gameObject)?.value ?? 310f;

			Emit(__instance, element, TUNING.STRESS.VOMIT_AMOUNT * share, bodyTemperature, germIndex);
			if (contents.Mass > 0f)
			{
				Emit(__instance, contents.Element, contents.Mass * share, LiquidTemperature(contents.Element, bodyTemperature), germIndex);
			}
			return false;
		}

		/// <summary>
		/// The drink comes back up at body temperature, kept within the range where it is still
		/// a liquid so molten metal or frozen coolant doesn't turn solid in the duplicant's mouth.
		/// </summary>
		private static float LiquidTemperature(SimHashes element, float bodyTemperature)
		{
			Element e = ElementLoader.FindElementByHash(element);
			if (e == null || !e.IsLiquid)
			{
				return bodyTemperature;
			}
			return Mathf.Clamp(bodyTemperature, e.lowTemp + 1f, e.highTemp - 1f);
		}

		/// <summary>Same placement as vanilla: into an airtight suit if worn, else the cell in front.</summary>
		private static void Emit(VomitChore.StatesInstance smi, SimHashes element, float mass, float temperature, byte germIndex)
		{
			if (mass <= 0f)
			{
				return;
			}
			int germs = germIndex == byte.MaxValue ? 0 : Mathf.RoundToInt(mass * DrinkEffects.VOMIT_GERMS_PER_KG);

			Equippable suit = smi.GetComponent<SuitEquipper>()?.IsWearingAirtightSuit();
			if (suit != null)
			{
				suit.GetComponent<Storage>()?.AddLiquid(element, mass, temperature, germIndex, germs, false, true);
				return;
			}

			GameObject vomiter = smi.sm.vomiter.Get(smi);
			if (vomiter == null)
			{
				return;
			}
			int cell = Grid.PosToCell(vomiter.transform.GetPosition());
			int front = vomiter.GetComponent<Facing>()?.GetFrontCell() ?? cell;
			// Vanilla's CanEmitLiquid: not solid and not marked as blocking liquid.
			if (Grid.IsValidCell(front) && !Grid.Solid[front] && (Grid.Properties[front] & 2) == 0)
			{
				cell = front;
			}
			SimMessages.AddRemoveSubstance(cell, element, CellEventLogger.Instance.Vomit, mass, temperature, germIndex, germs, true, -1);
		}
	}
}
