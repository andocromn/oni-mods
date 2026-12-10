using System;
using System.Collections.Generic;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace FlexibleWaterCooler
{
	/// <summary>
	/// Keeps up the parts of drink effects that a plain effect can't do on its own, checking once
	/// a second and again right after each drink:
	/// <list type="bullet">
	/// <item>Lends a trait's component while an effect lasts: Glowing gives Glow Stick, Diarrhea
	/// and Gassy give Flatulence. Duplicants who have the trait already are left alone.</item>
	/// <item>Lighter Than Air and Floaty: flight, granted the way a Jet Suit grants it.</item>
	/// <item>Gilded and Rotten Breath: the duplicant's own decor.</item>
	/// <item>Dupe of Steel, Magma Skin and Iron Dupe: the burn held back at drinking time lands
	/// when the buff ends.</item>
	/// <item>Effects that hand over when they end (<see cref="DrinkEffects.Handovers"/>):
	/// Chilled to the Core to Super-Frostproof, Plugged Up and Greased Lightning to Diarrhea.</item>
	/// <item>Mad Hatter: random stress spikes.</item>
	/// </list>
	/// Effects are saved with the duplicant, so all of this resumes after loading.
	/// </summary>
	public class DrinkAftereffects : KMonoBehaviour, ISim1000ms
	{
		/// <summary>Trait components lent while any of the listed effects lasts.</summary>
		private static readonly KeyValuePair<Type, string[]>[] lentTraits =
		{
			new KeyValuePair<Type, string[]>(typeof(GlowStick), new[] { DrinkEffects.GLOWING }),
			new KeyValuePair<Type, string[]>(typeof(Flatulence), new[] { DrinkEffects.DIARRHEA, DrinkEffects.GASSY }),
		};

		private static readonly AttributeModifier gildedDecor =
			new AttributeModifier("Decor", DrinkEffects.GILDED_DECOR, "Gilded");
		private static readonly AttributeModifier rottenBreathDecor =
			new AttributeModifier("Decor", DrinkEffects.ROTTEN_BREATH_DECOR, "Rotten Breath");

		/// <summary>
		/// Buffs whose burn (or chill) is held back until they end, and how much it is. Magma,
		/// molten iron and liquid hydrogen are always far past the limit, so theirs is the maximum;
		/// steel's is its bigger payback.
		/// </summary>
		private static readonly DelayedHit[] delayedHits =
		{
			new DelayedHit(DrinkEffects.STEEL, DrinkEffects.SCALDED, DrinkEffects.STEEL_PAYBACK_DAMAGE),
			new DelayedHit(DrinkEffects.MAGMA_WALKER, DrinkEffects.SCALDED, DrinkEffects.MAX_TEMPERATURE_DAMAGE),
			new DelayedHit(DrinkEffects.IRON_DUPE, DrinkEffects.SCALDED, DrinkEffects.MAX_TEMPERATURE_DAMAGE),
			new DelayedHit(DrinkEffects.HYDROGEN_FLIGHT, DrinkEffects.BRAIN_FREEZE, DrinkEffects.MAX_TEMPERATURE_DAMAGE),
		};

		private struct DelayedHit
		{
			public readonly string Buff;
			public readonly string Debuff;
			public readonly float Damage;

			public DelayedHit(string buff, string debuff, float damage)
			{
				Buff = buff;
				Debuff = debuff;
				Damage = damage;
			}
		}

		private const string HOVER_ANIM = "anim_loco_hover_kanim";

		private readonly Dictionary<Type, Component> lent = new Dictionary<Type, Component>();
		private bool gildedApplied;
		private bool rottenBreathApplied;
		private bool flightGranted;
		private bool hoverAnimAdded;
		private readonly HashSet<string> hitsPending = new HashSet<string>();
		private readonly HashSet<string> handoversPending = new HashSet<string>();
		private bool started;

		protected override void OnSpawn()
		{
			base.OnSpawn();
			Refresh();
		}

		protected override void OnCleanUp()
		{
			foreach (Component component in lent.Values)
			{
				if (component != null)
				{
					UnityEngine.Object.Destroy(component);
				}
			}
			lent.Clear();
			base.OnCleanUp();
		}

		public void Sim1000ms(float dt)
		{
			Refresh();
			MadHatter();
		}

		public void Refresh()
		{
			Effects effects = GetComponent<Effects>();
			if (effects == null)
			{
				return;
			}

			foreach (KeyValuePair<Type, string[]> pair in lentTraits)
			{
				bool any = false;
				foreach (string effect in pair.Value)
				{
					any |= effects.HasEffect(effect);
				}
				LendTrait(pair.Key, any);
			}

			SetDecor(ref gildedApplied, gildedDecor, effects.HasEffect(DrinkEffects.GILDED));
			SetDecor(ref rottenBreathApplied, rottenBreathDecor,
				effects.HasEffect(DrinkEffects.ROTTEN_BREATH) || effects.HasEffect(DrinkEffects.SOUR_BREATH));
			Flight(effects.HasEffect(DrinkEffects.HYDROGEN_FLIGHT) || effects.HasEffect(DrinkEffects.FLOATY));

			// Effects that hand over to something else when they end. On the first check after
			// spawning there is no "before", so nothing is handed over.
			foreach (DelayedHit hit in delayedHits)
			{
				bool active = effects.HasEffect(hit.Buff);
				if (active)
				{
					hitsPending.Add(hit.Buff);
				}
				else if (hitsPending.Remove(hit.Buff) && started)
				{
					// Super-Frostproof covers the cold, as it does for any cold drink.
					if (hit.Debuff == DrinkEffects.BRAIN_FREEZE && effects.HasEffect(DrinkEffects.FROSTPROOF))
					{
						continue;
					}
					effects.Add(hit.Debuff, true);
					GetComponent<Health>()?.Damage(hit.Damage);
				}
			}

			// Chilled to the Core turns into Super-Frostproof; Plugged Up and Greased Lightning into
			// Diarrhea. Not if the next effect is already running.
			foreach (KeyValuePair<string, string> handover in DrinkEffects.Handovers)
			{
				if (effects.HasEffect(handover.Key))
				{
					handoversPending.Add(handover.Key);
				}
				else if (handoversPending.Remove(handover.Key) && started && !effects.HasEffect(handover.Value))
				{
					effects.Add(handover.Value, true);
				}
			}

			started = true;
		}

		private void LendTrait(Type type, bool active)
		{
			lent.TryGetValue(type, out Component mine);
			if (active && mine == null && GetComponent(type) == null)
			{
				lent[type] = gameObject.AddComponent(type);
			}
			else if (!active && mine != null)
			{
				UnityEngine.Object.Destroy(mine);
				lent.Remove(type);
			}
		}

		private void SetDecor(ref bool applied, AttributeModifier modifier, bool active)
		{
			AttributeInstance decor = GetComponent<DecorProvider>()?.decor;
			if (decor == null || applied == active)
			{
				return;
			}
			if (active)
			{
				decor.Add(modifier);
			}
			else
			{
				decor.Remove(modifier);
			}
			applied = active;
		}

		/// <summary>
		/// Grants flight the way equipping a Jet Suit does: the navigator's jet pack flag and the
		/// hovering animations. With no suit there is no fuel to run out of, and no jets to see.
		/// When it ends mid-air the duplicant drops, as when a Jet Suit comes off.
		/// A duplicant already wearing a Jet Suit is left to the suit.
		/// </summary>
		private void Flight(bool active)
		{
			Navigator navigator = GetComponent<Navigator>();
			KAnimControllerBase anim = GetComponent<KAnimControllerBase>();
			if (navigator == null)
			{
				return;
			}
			bool suit = WearingJetSuit();
			bool want = active && !suit;

			if (want)
			{
				if ((navigator.flags & PathFinder.PotentialPath.Flags.HasJetPack) == 0)
				{
					navigator.SetFlags(PathFinder.PotentialPath.Flags.HasJetPack);
				}
				flightGranted = true;
				if (!hoverAnimAdded && anim != null)
				{
					anim.AddAnimOverrides(Assets.GetAnim(HOVER_ANIM), 0f);
					hoverAnimAdded = true;
				}
				return;
			}

			if (hoverAnimAdded)
			{
				anim?.RemoveAnimOverrides(Assets.GetAnim(HOVER_ANIM));
				hoverAnimAdded = false;
			}
			if (flightGranted)
			{
				flightGranted = false;
				if (!suit)
				{
					navigator.ClearFlags(PathFinder.PotentialPath.Flags.HasJetPack);
					if (navigator.CurrentNavType == NavType.Hover)
					{
						navigator.SetCurrentNavType(NavType.Floor);
					}
				}
			}
		}

		private bool WearingJetSuit()
		{
			Equipment equipment = GetComponent<MinionIdentity>()?.GetEquipment();
			AssignableSlotInstance slot = equipment?.GetSlot(Db.Get().AssignableSlots.Suit);
			Assignable suit = slot?.assignable;
			return suit != null && suit.GetComponent<JetSuitTank>() != null;
		}

		private void MadHatter()
		{
			Effects effects = GetComponent<Effects>();
			if (effects == null || !effects.HasEffect(DrinkEffects.MAD_HATTER) ||
				UnityEngine.Random.value >= DrinkEffects.MAD_HATTER_SPIKE_CHANCE)
			{
				return;
			}
			Db.Get().Amounts.Stress.Lookup(gameObject)?.ApplyDelta(DrinkEffects.MAD_HATTER_SPIKE);
			PopFXManager.Instance?.SpawnFX(PopFXManager.Instance.sprite_Negative, "Mad Hatter", transform);
		}
	}

	[HarmonyPatch(typeof(MinionConfig), nameof(MinionConfig.CreatePrefab))]
	public static class MinionConfig_CreatePrefab_Patch
	{
		public static void Postfix(GameObject __result)
		{
			__result?.AddOrGet<DrinkAftereffects>();
		}
	}
}
