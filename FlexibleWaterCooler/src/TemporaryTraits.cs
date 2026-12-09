using System;
using System.Collections.Generic;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace FlexibleWaterCooler
{
	/// <summary>
	/// Lends a duplicant a trait's behaviour while one of this mod's effects lasts, by attaching the
	/// trait's own component and removing it when the effect ends:
	/// Glowing gives Glow Stick (light, radiation aura, radiation resistance), and Diarrhea gives
	/// Flatulence. Duplicants who have the trait already are left alone.
	/// </summary>
	public class TemporaryTraits : KMonoBehaviour, ISim1000ms
	{
		private static readonly KeyValuePair<string, Type>[] lent =
		{
			new KeyValuePair<string, Type>(DrinkEffects.GLOWING, typeof(GlowStick)),
			new KeyValuePair<string, Type>(DrinkEffects.DIARRHEA, typeof(Flatulence)),
		};

		private readonly Dictionary<Type, Component> added = new Dictionary<Type, Component>();

		protected override void OnSpawn()
		{
			base.OnSpawn();
			Refresh(); // Effects are restored on load, so a saved trait resumes.
		}

		protected override void OnCleanUp()
		{
			foreach (Component component in added.Values)
			{
				if (component != null)
				{
					UnityEngine.Object.Destroy(component);
				}
			}
			added.Clear();
			base.OnCleanUp();
		}

		public void Sim1000ms(float dt)
		{
			Refresh();
		}

		public void Refresh()
		{
			Effects effects = GetComponent<Effects>();
			foreach (KeyValuePair<string, Type> pair in lent)
			{
				bool active = effects != null && effects.HasEffect(pair.Key);
				added.TryGetValue(pair.Value, out Component mine);
				if (active && mine == null && GetComponent(pair.Value) == null)
				{
					added[pair.Value] = gameObject.AddComponent(pair.Value);
				}
				else if (!active && mine != null)
				{
					UnityEngine.Object.Destroy(mine);
					added.Remove(pair.Value);
				}
			}
		}
	}

	[HarmonyPatch(typeof(MinionConfig), nameof(MinionConfig.CreatePrefab))]
	public static class MinionConfig_CreatePrefab_Patch
	{
		public static void Postfix(GameObject __result)
		{
			__result?.AddOrGet<TemporaryTraits>();
		}
	}
}
