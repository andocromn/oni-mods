using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace FlexibleWaterCooler
{
	/// <summary>What happens to a duplicant who drinks a given liquid.</summary>
	public class DrinkOutcome
	{
		/// <summary>Throws up polluted water and the drink itself, both carrying <see cref="Germs"/>.</summary>
		public bool Vomit;
		/// <summary>Sickness caught from the drink, or null.</summary>
		public string Sickness;
		/// <summary>Germs in the vomit: food poisoning unless the drink brings something else.</summary>
		public string Germs = DrinkEffects.FOOD_GERMS;
		/// <summary>Radiation absorbed, in rads. Radiation sickness and its vomiting follow on their own.</summary>
		public float Rads;
		public string[] Effects = new string[0];

		public static readonly DrinkOutcome Nothing = new DrinkOutcome();
	}

	public static class DrinkEffects
	{
		public const string THIRSTY = "Thirsty"; // Vanilla, from salty snacks. The cooler normally cures it.
		public const string MILK = "DuplicantGotMilk"; // Vanilla milk effect.
		public const string TIPSY = "FlexibleWaterCooler_Tipsy";
		public const string SUGAR_RUSH = "FlexibleWaterCooler_SugarRush";
		public const string STICKY_MOUTH = "FlexibleWaterCooler_StickyMouth";
		public const string DIARRHEA = "FlexibleWaterCooler_Diarrhea";
		public const string POISONED = "FlexibleWaterCooler_Poisoned";
		public const string SCALDED = "FlexibleWaterCooler_Scalded";
		public const string BRAIN_FREEZE = "FlexibleWaterCooler_BrainFreeze";
		public const string GLOWING = "FlexibleWaterCooler_Glowing";

		public const string FOOD_GERMS = "FoodPoisoning"; // Disease ids
		public const string SLIME_GERMS = "SlimeLung";
		/// <summary>Germs in each kilogram of vomit.</summary>
		public const int VOMIT_GERMS_PER_KG = 100000;

		private const float CYCLE = 600f;

		// Drinks hotter or colder than this hurt; damage grows with the difference.
		public const float SCALD_ABOVE_K = 333.15f; // 60 °C
		public const float FREEZE_BELOW_K = 263.15f; // -10 °C
		public const float KELVIN_PER_HP = 10f;
		public const float MAX_TEMPERATURE_DAMAGE = 50f;

		// Radiation sickness is major (vomiting) from 300 rads, extreme from 600, deadly at 900.
		// One drink of waste brings a healthy duplicant to major sickness; three can kill.
		public const float NUCLEAR_WASTE_RADS = 350f;

		/// <summary>
		/// Liquids with their own outcome. Anything not listed is treated as unfit to drink:
		/// the duplicant vomits and is poisoned for a while. Water, milk and ink keep their
		/// vanilla behaviour, which the cooler applies itself.
		/// </summary>
		private static readonly Dictionary<SimHashes, DrinkOutcome> outcomes = new Dictionary<SimHashes, DrinkOutcome>
		{
			{ SimHashes.Water, DrinkOutcome.Nothing },
			{ SimHashes.Milk, DrinkOutcome.Nothing },
			{ SimHashes.Ink, DrinkOutcome.Nothing },
			{ SimHashes.DirtyWater, new DrinkOutcome { Vomit = true, Sickness = FoodSickness.ID } },
			{ SimHashes.SaltWater, new DrinkOutcome { Effects = new[] { THIRSTY } } },
			{ SimHashes.Brine, new DrinkOutcome { Effects = new[] { THIRSTY } } },
			{ SimHashes.MurkyBrine, new DrinkOutcome { Vomit = true, Sickness = FoodSickness.ID, Effects = new[] { THIRSTY } } },
			{ SimHashes.FishMilk, new DrinkOutcome { Effects = new[] { MILK } } },
			{ SimHashes.SugarWater, new DrinkOutcome { Effects = new[] { SUGAR_RUSH } } }, // Nectar
			{ SimHashes.Resin, new DrinkOutcome { Effects = new[] { SUGAR_RUSH, STICKY_MOUTH } } }, // Sap, called Resin before Frosty Planet
			{ SimHashes.NaturalResin, new DrinkOutcome { Effects = new[] { STICKY_MOUTH } } }, // Resin
			// Drank Something Awful keeps the drinker away from the cooler while the rads wear off,
			// and for a cycle they glow like a Glow Stick duplicant (see TemporaryTraits).
			{ SimHashes.NuclearWaste, new DrinkOutcome { Rads = NUCLEAR_WASTE_RADS, Effects = new[] { POISONED, GLOWING } } },
			{ SimHashes.MoltenUranium, new DrinkOutcome { Rads = NUCLEAR_WASTE_RADS, Effects = new[] { POISONED, GLOWING } } }, // Liquid uranium
			{ SimHashes.PhytoOil, new DrinkOutcome { Vomit = true, Sickness = SlimeSickness.ID, Germs = SLIME_GERMS, Effects = new[] { DIARRHEA } } },
			{ SimHashes.CrudeOil, new DrinkOutcome { Vomit = true, Effects = new[] { DIARRHEA, POISONED } } },
			{ SimHashes.Petroleum, new DrinkOutcome { Vomit = true, Effects = new[] { DIARRHEA, POISONED } } },
			{ SimHashes.Ethanol, new DrinkOutcome { Effects = new[] { TIPSY } } },
		};

		private static readonly DrinkOutcome unfit = new DrinkOutcome { Vomit = true, Effects = new[] { POISONED } };

		public static DrinkOutcome For(SimHashes element)
		{
			return outcomes.TryGetValue(element, out DrinkOutcome outcome) ? outcome : unfit;
		}

		/// <summary>Registers this mod's effects, plus Thirsty if the game didn't define it.</summary>
		public static void Register(ModifierSet db)
		{
			Add(db, TIPSY, "Tipsy", "This Duplicant drank ethanol from the Water Cooler. Everything is great, except their balance.",
				CYCLE / 2f, false,
				new AttributeModifier("QualityOfLife", 2f, "Tipsy"),
				new AttributeModifier("Athletics", -3f, "Tipsy"));
			Add(db, SUGAR_RUSH, "Sugar Rush", "This Duplicant drank nectar from the Water Cooler and can't sit still.",
				CYCLE / 2f, false,
				new AttributeModifier("Athletics", 2f, "Sugar Rush"));
			Add(db, STICKY_MOUTH, "Sticky Mouth", "This Duplicant drank something gummy from the Water Cooler and can't get the taste out.",
				CYCLE / 2f, true,
				new AttributeModifier("QualityOfLife", -2f, "Sticky Mouth"));
			// Food poisoning's own bladder and toilet modifiers, without the sickness, plus the
			// Flatulence trait while it lasts (see TemporaryTraits).
			Add(db, DIARRHEA, "Diarrhea", "This Duplicant drank oil from the Water Cooler and needs the bathroom. Often. Stand upwind.",
				CYCLE / 2f, true,
				new AttributeModifier("BladderDelta", 0.33333334f, "Diarrhea"),
				new AttributeModifier("ToiletEfficiency", -0.2f, "Diarrhea"));
			// Lasts three cycles so the duplicant can recover, and keeps them away from coolers
			// meanwhile (see AvoidCooler). The stress adds up to about 20% over the three cycles.
			Add(db, POISONED, "Drank Something Awful", "This Duplicant drank a liquid that was never meant to be drunk, and won't go near a Water Cooler until it passes.",
				3f * CYCLE, true,
				new AttributeModifier("StressDelta", 0.0111f, "Drank Something Awful"),
				new AttributeModifier("Athletics", -3f, "Drank Something Awful"));
			Add(db, SCALDED, "Scalded Mouth", "This Duplicant drank something far too hot.",
				CYCLE / 2f, true,
				new AttributeModifier("QualityOfLife", -2f, "Scalded Mouth"));
			Add(db, BRAIN_FREEZE, "Brain Freeze", "This Duplicant drank something far too cold.",
				CYCLE / 4f, true,
				new AttributeModifier("QualityOfLife", -1f, "Brain Freeze"));
			// The light, radiation and radiation resistance come from the Glow Stick trait's own
			// component, which TemporaryTraits attaches while this lasts.
			Add(db, GLOWING, "Glowing", "This Duplicant drank liquid nuclear waste and glows like a Glow Stick, lighting up and irradiating everything around them.",
				CYCLE, true);
		}

		/// <summary>
		/// Thirsty comes from salty snacks, which belong to a DLC. If the game hasn't defined it
		/// by the time someone drinks brine, define a stand-in. Done lazily so it never clashes
		/// with the game's own copy, whenever that is loaded.
		/// </summary>
		private static void EnsureThirsty()
		{
			ModifierSet db = Db.Get();
			if (db.effects.TryGet(THIRSTY) == null)
			{
				Add(db, THIRSTY, "Thirsty", "This Duplicant drank salty water and is feeling parched.",
					CYCLE, true,
					new AttributeModifier("StaminaDelta", -0.05f, "Thirsty"));
			}
		}

		private static void Add(ModifierSet db, string id, string name, string description, float duration, bool isBad, params AttributeModifier[] modifiers)
		{
			Effect effect = new Effect(id, name, description, duration, true, true, isBad);
			foreach (AttributeModifier modifier in modifiers)
			{
				effect.Add(modifier);
			}
			db.effects.Add(effect);
		}

		/// <summary>Applies the consequences of drinking <paramref name="element"/> at <paramref name="temperature"/>.</summary>
		public static void Apply(GameObject duplicant, SimHashes element, float temperature, float mass)
		{
			if (duplicant == null)
			{
				return;
			}

			// Bionic duplicants neither get sick nor vomit.
			MinionIdentity identity = duplicant.GetComponent<MinionIdentity>();
			if (identity != null && identity.model == BionicMinionConfig.MODEL)
			{
				return;
			}

			DrinkOutcome outcome = For(element);
			if (outcome.Rads > 0f && !Irradiate(duplicant, outcome.Rads))
			{
				// Radiation is off in this game, so the waste is just awful.
				outcome = unfit;
			}
			Effects effects = duplicant.GetComponent<Effects>();

			if (effects != null)
			{
				foreach (string id in outcome.Effects)
				{
					if (id == THIRSTY)
					{
						EnsureThirsty();
					}
					if (Db.Get().effects.TryGet(id) != null)
					{
						effects.Add(id, true);
					}
				}
			}

			if (outcome.Sickness != null)
			{
				Sicknesses sicknesses = duplicant.GetSicknesses();
				Sickness sickness = Db.Get().Sicknesses.TryGet(outcome.Sickness);
				if (sicknesses != null && sickness != null && !sicknesses.Has(sickness))
				{
					sicknesses.Infect(new SicknessExposureInfo(sickness.Id, Strings.Get("STRINGS.BUILDINGS.PREFABS.WATERCOOLER.NAME")));
				}
			}

			if (outcome.Vomit)
			{
				Vomit(duplicant, new VomitContents { Element = element, Mass = mass, Germs = outcome.Germs });
			}

			duplicant.GetComponent<TemporaryTraits>()?.Refresh();
			ApplyTemperature(duplicant, effects, temperature);
		}

		private static void ApplyTemperature(GameObject duplicant, Effects effects, float temperature)
		{
			float excess = 0f;
			string effect = null;
			if (temperature > SCALD_ABOVE_K)
			{
				excess = temperature - SCALD_ABOVE_K;
				effect = SCALDED;
			}
			else if (temperature < FREEZE_BELOW_K)
			{
				excess = FREEZE_BELOW_K - temperature;
				effect = BRAIN_FREEZE;
			}
			if (effect == null)
			{
				return;
			}

			effects?.Add(effect, true);
			float damage = Mathf.Min(MAX_TEMPERATURE_DAMAGE, Mathf.Ceil(excess / KELVIN_PER_HP));
			Health health = duplicant.GetComponent<Health>();
			if (health != null && damage > 0f)
			{
				health.Damage(damage);
			}
		}

		/// <summary>Adds absorbed radiation. False if this game has no radiation.</summary>
		private static bool Irradiate(GameObject duplicant, float rads)
		{
			if (duplicant.GetSMI<RadiationMonitor.Instance>() == null)
			{
				return false;
			}
			AmountInstance balance = Db.Get().Amounts.RadiationBalance.Lookup(duplicant);
			if (balance == null)
			{
				return false;
			}
			balance.ApplyDelta(rads);
			return true;
		}

		/// <summary>
		/// Makes the duplicant throw up, the same way radiation sickness does, bringing up
		/// <paramref name="contents"/> along with the usual polluted water.
		/// </summary>
		private static void Vomit(GameObject duplicant, VomitContents contents)
		{
			KPrefabID target = duplicant.GetComponent<KPrefabID>();
			if (target == null)
			{
				return;
			}
			Notification notification = new Notification("Drank something nasty", NotificationType.Bad,
				(list, _) => "A Duplicant drank something from a Water Cooler that disagreed with them.");
			VomitChore chore = new VomitChore(Db.Get().ChoreTypes.Vomit, target, Db.Get().DuplicantStatusItems.Vomiting, notification, null);
			VomitContents.Attach(chore.smi, contents);
		}
	}

	[HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
	public static class Db_Initialize_Patch
	{
		public static void Postfix(Db __instance)
		{
			DrinkEffects.Register(__instance);
		}
	}

	/// <summary>
	/// Wraps the cooler's drink: makes sure the duplicant drinks the same liquid the cooler is
	/// serving, notes what it was, and applies its consequences afterwards.
	/// </summary>
	[HarmonyPatch]
	public static class WaterCooler_Drink_Patch
	{
		public struct Sip
		{
			public bool Valid;
			public Storage Storage;
			public float MassBefore;
			public SimHashes Element;
			public float Temperature;
		}

		public static MethodBase TargetMethod()
		{
			return AccessTools.Method(typeof(WaterCooler.StatesInstance), "Drink");
		}

		public static void Prefix(WaterCooler.StatesInstance __instance, out Sip __state)
		{
			__state = default;
			Storage storage = __instance.master.GetComponent<Storage>();
			GameObject drink = WaterCoolerPiping.NextDrink(storage);
			if (drink == null)
			{
				return;
			}

			// Vanilla drinks whatever sits first in storage; put the served liquid there.
			int index = storage.items.IndexOf(drink);
			if (index > 0)
			{
				storage.items[index] = storage.items[0];
				storage.items[0] = drink;
			}

			PrimaryElement pe = drink.GetComponent<PrimaryElement>();
			__state = new Sip
			{
				Valid = true,
				Storage = storage,
				MassBefore = storage.MassStored(),
				Element = pe.ElementID,
				Temperature = pe.Temperature,
			};
		}

		public static void Postfix(GameObject __0, Sip __state)
		{
			if (!__state.Valid || __state.Storage == null || __state.Storage.MassStored() >= __state.MassBefore)
			{
				return; // Nothing was drunk.
			}
			float drunk = __state.MassBefore - __state.Storage.MassStored();
			DrinkEffects.Apply(__0, __state.Element, __state.Temperature, drunk);
		}
	}
}
