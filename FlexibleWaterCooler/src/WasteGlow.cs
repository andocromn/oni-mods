using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace FlexibleWaterCooler
{
	/// <summary>
	/// While a duplicant has <see cref="DrinkEffects.GLOWING"/>, gives them the Glow Stick trait's
	/// component: light, a radiation aura and the trait's radiation resistance. Removes it when the
	/// effect ends. Duplicants who have the trait already are left alone.
	/// </summary>
	public class WasteGlow : KMonoBehaviour, ISim1000ms
	{
		private GlowStick added;

		protected override void OnSpawn()
		{
			base.OnSpawn();
			Refresh(); // Effects are restored on load, so a saved glow resumes.
		}

		protected override void OnCleanUp()
		{
			RemoveGlow();
			base.OnCleanUp();
		}

		public void Sim1000ms(float dt)
		{
			Refresh();
		}

		public void Refresh()
		{
			Effects effects = GetComponent<Effects>();
			bool glowing = effects != null && effects.HasEffect(DrinkEffects.GLOWING);
			if (glowing && added == null && GetComponent<GlowStick>() == null)
			{
				added = gameObject.AddComponent<GlowStick>();
			}
			else if (!glowing)
			{
				RemoveGlow();
			}
		}

		private void RemoveGlow()
		{
			if (added != null)
			{
				Object.Destroy(added);
				added = null;
			}
		}
	}

	[HarmonyPatch(typeof(MinionConfig), nameof(MinionConfig.CreatePrefab))]
	public static class MinionConfig_CreatePrefab_Patch
	{
		public static void Postfix(GameObject __result)
		{
			__result?.AddOrGet<WasteGlow>();
		}
	}
}
