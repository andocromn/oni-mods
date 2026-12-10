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

		// Buffs (and their prices) from exotic liquids.
		public const string DEEP_LUNGS = "FlexibleWaterCooler_DeepLungs";
		public const string HYDROGEN_FLIGHT = "FlexibleWaterCooler_HydrogenFlight";
		public const string CHLORINATED = "FlexibleWaterCooler_Chlorinated";
		public const string STEEL = "FlexibleWaterCooler_DupeOfSteel";
		public const string MAGMA_WALKER = "FlexibleWaterCooler_MagmaWalker";
		public const string IRON_DUPE = "FlexibleWaterCooler_IronDupe";
		public const string SUPER_CHILL = "FlexibleWaterCooler_SuperChill";
		public const string FROSTPROOF = "FlexibleWaterCooler_SuperFrostproof";
		public const string LEAD_POISONING = "FlexibleWaterCooler_LeadPoisoning";
		public const string LEAD_LINED = "FlexibleWaterCooler_LeadLined";
		public const string GILDED = "FlexibleWaterCooler_Gilded";
		public const string MAD_HATTER = "FlexibleWaterCooler_MadHatter";
		public const string FIZZY = "FlexibleWaterCooler_Fizzy";
		public const string ROTTEN_BREATH = "FlexibleWaterCooler_RottenBreath";
		public const string PHOSPHORESCENT = "FlexibleWaterCooler_Phosphorescent";
		public const string PLUGGED_UP = "FlexibleWaterCooler_PluggedUp";
		public const string GREASED = "FlexibleWaterCooler_GreasedLightning";

		// Sodas made with something other than carbon dioxide (Flexible Soda Fountain, see DrinkApi).
		public const string FLOATY = "FlexibleWaterCooler_Floaty";
		public const string OXYGEN_BAR = "FlexibleWaterCooler_OxygenBar";
		public const string FLAT_SODA = "FlexibleWaterCooler_FlatSoda";
		public const string GASSY = "FlexibleWaterCooler_Gassy";
		public const string DISINFECTED = "FlexibleWaterCooler_Disinfected";
		public const string SOUR_BREATH = "FlexibleWaterCooler_SourBreath";

		/// <summary>Effects that hand over to another when they wear off.</summary>
		public static readonly KeyValuePair<string, string>[] Handovers =
		{
			new KeyValuePair<string, string>(SUPER_CHILL, FROSTPROOF),
			new KeyValuePair<string, string>(PLUGGED_UP, DIARRHEA),
			new KeyValuePair<string, string>(GREASED, DIARRHEA),
		};

		public const float STEEL_PAYBACK_DAMAGE = 90f;
		/// <summary>Iron Dupe: heat doesn't hurt below this, 1000 °C. Vanilla's limit is 345 K.</summary>
		public const float IRON_DUPE_SCALD_K = 1273.15f;
		private const float VANILLA_SCALD_K = 345f;
		public const float GILDED_DECOR = 50f;
		public const float ROTTEN_BREATH_DECOR = -25f;
		/// <summary>Mad Hatter: chance per second of a stress spike, and its size in percent.</summary>
		public const float MAD_HATTER_SPIKE_CHANCE = 1f / 90f;
		public const float MAD_HATTER_SPIKE = 5f;

		/// <summary>
		/// While a duplicant has any of these, they won't use a Water Cooler (see AvoidCooler), so
		/// they can't drink the same thing again and again. Lead Poisoning is left out: it lasts
		/// 10 cycles, and the lead drinker stays away for the cycle Lead-Lined lasts. Steel, magma,
		/// iron and hydrogen are left out too: drinking again keeps the buff going.
		/// </summary>
		public static readonly HashSet<string> AvoidCoolerWhile = new HashSet<string>
		{
			POISONED, DEEP_LUNGS, CHLORINATED, SUPER_CHILL,
			FROSTPROOF, LEAD_LINED, GILDED, MAD_HATTER, FIZZY, ROTTEN_BREATH, PHOSPHORESCENT,
			PLUGGED_UP, GREASED,
		};

		public const string FOOD_GERMS = "FoodPoisoning"; // Disease ids
		public const string SLIME_GERMS = "SlimeLung";
		/// <summary>Germs in each kilogram of vomit.</summary>
		public const int VOMIT_GERMS_PER_KG = 100000;

		private const float CYCLE = 600f;

		// Steel, magma, iron and hydrogen buffs: a cycle and a half, so a duplicant who drinks it
		// again every day stays buffed and never takes the held-back hit, even if they get to the
		// cooler later one day than the last.
		public const float HABIT_BUFF = 1.5f * CYCLE;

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
			{ SimHashes.MoltenSalt, new DrinkOutcome { Effects = new[] { THIRSTY } } }, // Scalds as well, being at least 801 °C
			{ SimHashes.MurkyBrine, new DrinkOutcome { Vomit = true, Sickness = FoodSickness.ID, Effects = new[] { THIRSTY } } },
			{ SimHashes.FishMilk, new DrinkOutcome { Effects = new[] { MILK } } },
			{ SimHashes.SugarWater, new DrinkOutcome { Effects = new[] { SUGAR_RUSH } } }, // Nectar
			{ SimHashes.MoltenSucrose, new DrinkOutcome { Effects = new[] { SUGAR_RUSH } } }, // Liquid sucrose, hot enough to scald as well
			{ SimHashes.Resin, new DrinkOutcome { Effects = new[] { SUGAR_RUSH, STICKY_MOUTH } } }, // Sap, called Resin before Frosty Planet
			{ SimHashes.NaturalResin, new DrinkOutcome { Effects = new[] { STICKY_MOUTH } } }, // Resin
			// Drank Something Awful keeps the drinker away from the cooler while the rads wear off,
			// and for a cycle they glow like a Glow Stick duplicant (see DrinkAftereffects).
			{ SimHashes.NuclearWaste, new DrinkOutcome { Rads = NUCLEAR_WASTE_RADS, Effects = new[] { POISONED, GLOWING } } },
			{ SimHashes.MoltenUranium, new DrinkOutcome { Rads = NUCLEAR_WASTE_RADS, Effects = new[] { POISONED, GLOWING } } }, // Liquid uranium
			{ SimHashes.PhytoOil, new DrinkOutcome { Vomit = true, Sickness = SlimeSickness.ID, Germs = SLIME_GERMS, Effects = new[] { DIARRHEA } } },
			{ SimHashes.CrudeOil, new DrinkOutcome { Vomit = true, Effects = new[] { DIARRHEA, POISONED } } },
			{ SimHashes.Petroleum, new DrinkOutcome { Vomit = true, Effects = new[] { DIARRHEA, POISONED } } },
			{ SimHashes.Ethanol, new DrinkOutcome { Effects = new[] { TIPSY } } },
			{ SimHashes.LiquidOxygen, new DrinkOutcome { Effects = new[] { DEEP_LUNGS } } },
			{ SimHashes.LiquidHydrogen, new DrinkOutcome { Effects = new[] { HYDROGEN_FLIGHT } } },
			{ SimHashes.Chlorine, new DrinkOutcome { Effects = new[] { CHLORINATED } } }, // Liquid chlorine
			{ SimHashes.MoltenSteel, new DrinkOutcome { Effects = new[] { STEEL } } },
			{ SimHashes.Magma, new DrinkOutcome { Effects = new[] { MAGMA_WALKER } } },
			{ SimHashes.MoltenIron, new DrinkOutcome { Effects = new[] { IRON_DUPE } } },
			{ SimHashes.SuperCoolant, new DrinkOutcome { Effects = new[] { SUPER_CHILL } } },
			{ SimHashes.MoltenLead, new DrinkOutcome { Effects = new[] { LEAD_POISONING, LEAD_LINED } } },
			{ SimHashes.MoltenGold, new DrinkOutcome { Effects = new[] { GILDED } } },
			{ SimHashes.Mercury, new DrinkOutcome { Effects = new[] { MAD_HATTER } } },
			{ SimHashes.LiquidCarbonDioxide, new DrinkOutcome { Effects = new[] { FIZZY } } },
			{ SimHashes.LiquidSulfur, new DrinkOutcome { Effects = new[] { ROTTEN_BREATH } } },
			{ SimHashes.LiquidPhosphorus, new DrinkOutcome { Effects = new[] { PHOSPHORESCENT } } },
			{ SimHashes.ViscoGel, new DrinkOutcome { Effects = new[] { PLUGGED_UP } } }, // Diarrhea follows when it ends
			{ SimHashes.RefinedLipid, new DrinkOutcome { Effects = new[] { GREASED } } }, // Biodiesel; Diarrhea follows when it ends
			{ SimHashes.Naphtha, new DrinkOutcome { Vomit = true, Effects = new[] { DIARRHEA, POISONED } } }, // Like petroleum
			{ SimHashes.Mucus, new DrinkOutcome { Vomit = true, Sickness = SlimeSickness.ID, Germs = SLIME_GERMS } },
			{ SimHashes.Latex, new DrinkOutcome { Effects = new[] { STICKY_MOUTH } } },
		};

		/// <summary>
		/// What the gas in a soda adds. Carbon dioxide is the vanilla soda, with nothing extra.
		/// Any other gas never reaches a duplicant: the fountain refuses it (see Flexible Soda Fountain).
		/// </summary>
		public static readonly Dictionary<SimHashes, DrinkOutcome> SodaGases = new Dictionary<SimHashes, DrinkOutcome>
		{
			{ SimHashes.CarbonDioxide, DrinkOutcome.Nothing },
			{ SimHashes.Hydrogen, new DrinkOutcome { Effects = new[] { FLOATY } } },
			{ SimHashes.Oxygen, new DrinkOutcome { Effects = new[] { OXYGEN_BAR } } },
			{ SimHashes.ContaminatedOxygen, new DrinkOutcome { Effects = new[] { FLAT_SODA } } },
			{ SimHashes.Methane, new DrinkOutcome { Effects = new[] { GASSY } } }, // Natural gas
			{ SimHashes.ChlorineGas, new DrinkOutcome { Effects = new[] { DISINFECTED } } },
			{ SimHashes.SourGas, new DrinkOutcome { Vomit = true, Effects = new[] { SOUR_BREATH } } },
		};

		private static readonly DrinkOutcome unfit = new DrinkOutcome { Vomit = true, Effects = new[] { POISONED } };

		public static DrinkOutcome For(SimHashes element)
		{
			return outcomes.TryGetValue(element, out DrinkOutcome outcome) ? outcome : unfit;
		}

		/// <summary>The cooler's Refreshing Touch only comes from a drink cooler than this, 35 °C.</summary>
		public const float REFRESHING_BELOW_K = 308.15f;

		/// <summary>
		/// Whether a drink earns the cooler's heat-resistance buff (vanilla's Refreshing Touch):
		/// it must be cool, and not something that makes them throw up or Drink Something Awful.
		/// </summary>
		public static bool IsRefreshing(SimHashes element, float temperature)
		{
			if (temperature >= REFRESHING_BELOW_K)
			{
				return false;
			}
			DrinkOutcome outcome = For(element);
			return !outcome.Vomit && System.Array.IndexOf(outcome.Effects, POISONED) < 0;
		}

		/// <summary>Whether what <paramref name="cooler"/> would serve next earns Refreshing Touch.</summary>
		public static bool ServesRefreshing(GameObject cooler)
		{
			GameObject drink = WaterCoolerPiping.NextDrink(cooler != null ? cooler.GetComponent<Storage>() : null);
			PrimaryElement pe = drink != null ? drink.GetComponent<PrimaryElement>() : null;
			return pe == null || IsRefreshing(pe.ElementID, pe.Temperature);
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
			// Flatulence trait while it lasts (see DrinkAftereffects).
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
			// component, which DrinkAftereffects attaches while this lasts.
			Add(db, GLOWING, "Glowing", "This Duplicant drank liquid nuclear waste and glows like a Glow Stick, lighting up and irradiating everything around them.",
				CYCLE, true);

			Add(db, DEEP_LUNGS, "Deep Diver's Lungs", "This Duplicant drank liquid oxygen and breathes half as much as usual.",
				CYCLE, false,
				new AttributeModifier("AirConsumptionRate", -0.5f, "Deep Diver's Lungs", true));
			Add(db, HYDROGEN_FLIGHT, "Lighter Than Air", "This Duplicant drank liquid hydrogen and can fly as if wearing a Jet Suit, no fuel needed. When it wears off, the cold catches up with them.",
				HABIT_BUFF, false);
			Add(db, CHLORINATED, "Chlorinated", "This Duplicant drank liquid chlorine. Nothing that comes out of them carries food poisoning germs.",
				3f * CYCLE, false);
			Add(db, STEEL, "Dupe of Steel", "This Duplicant drank molten steel and can't be burned. When it wears off, they take " + STEEL_PAYBACK_DAMAGE + " damage all at once.",
				HABIT_BUFF, false,
				new AttributeModifier("ScaldingThreshold", 10000f, "Dupe of Steel"));
			Add(db, MAGMA_WALKER, "Magma Skin", "This Duplicant drank magma and can stand in it unharmed. Other hot liquids and gases still burn. The magma's own burn catches up with them when this wears off.",
				HABIT_BUFF, false);
			Add(db, IRON_DUPE, "Iron Dupe", "This Duplicant drank molten iron and shrugs off heat up to 1000 °C. The iron's own burn catches up with them when this wears off.",
				HABIT_BUFF, false,
				new AttributeModifier("ScaldingThreshold", IRON_DUPE_SCALD_K - VANILLA_SCALD_K, "Iron Dupe"));
			Add(db, SUPER_CHILL, "Chilled to the Core", "This Duplicant drank super coolant. Once it settles they will be immune to the cold.",
				10f, true);
			Add(db, FROSTPROOF, "Super-Frostproof", "This Duplicant drank super coolant and can't be hurt by cold.",
				CYCLE, false,
				new AttributeModifier("ScoldingThreshold", -10000f, "Super-Frostproof"));
			Add(db, LEAD_POISONING, "Lead Poisoning", "This Duplicant drank molten lead. It's not doing their thinking any good.",
				10f * CYCLE, true,
				new AttributeModifier("Learning", -10f, "Lead Poisoning"));
			Add(db, LEAD_LINED, "Lead-Lined", "This Duplicant drank molten lead and radiation can't get through.",
				CYCLE, false,
				new AttributeModifier("RadiationResistance", 1f, "Lead-Lined"));
			Add(db, GILDED, "Gilded", "This Duplicant drank molten gold and is a delight to look at. +" + GILDED_DECOR + " decor.",
				CYCLE, false);
			Add(db, MAD_HATTER, "Mad Hatter", "This Duplicant drank mercury. They pick errands at random, ignoring priorities, and every so often something sets them off.",
				3f * CYCLE, true,
				new AttributeModifier("Learning", -5f, "Mad Hatter"));
			Add(db, FIZZY, "Fizzy", "This Duplicant drank liquid carbon dioxide. Like a soda, only worse.",
				CYCLE / 2f, false,
				new AttributeModifier("QualityOfLife", 1f, "Fizzy"));
			Add(db, ROTTEN_BREATH, "Rotten Breath", "This Duplicant drank liquid sulfur and nobody wants to stand near them. " + ROTTEN_BREATH_DECOR + " decor.",
				CYCLE, true);
			Add(db, PHOSPHORESCENT, "Phosphorescent", "This Duplicant drank liquid phosphorus and gives off a soft light.",
				CYCLE, false,
				new AttributeModifier("Luminescence", 300f, "Phosphorescent"));
			Add(db, PLUGGED_UP, "Plugged Up", "This Duplicant drank visco-gel and doesn't need the bathroom at all. It won't last, and when it lets go, it all lets go.",
				CYCLE, false,
				new AttributeModifier("BladderDelta", -1f, "Plugged Up", true));
			Add(db, GREASED, "Greased Lightning", "This Duplicant drank biodiesel and is running on it. Their stomach will have something to say about it later.",
				CYCLE / 2f, false,
				new AttributeModifier("Athletics", 3f, "Greased Lightning"));

			Add(db, FLOATY, "Floaty", "This Duplicant drank a hydrogen soda and can fly as if wearing a Jet Suit for a minute, no fuel needed. If it wears off mid-air, down they come.",
				60f, false);
			Add(db, OXYGEN_BAR, "Oxygen Bar", "This Duplicant drank an oxygen soda. Brisk, and they breathe half as much for a while.",
				120f, false,
				new AttributeModifier("Athletics", 2f, "Oxygen Bar"),
				new AttributeModifier("AirConsumptionRate", -0.5f, "Oxygen Bar", true));
			Add(db, FLAT_SODA, "Flat Soda", "This Duplicant drank a soda made with polluted oxygen. It tasted stale.",
				CYCLE / 2f, true,
				new AttributeModifier("QualityOfLife", -1f, "Flat Soda"));
			// The Flatulence trait comes along while it lasts (see DrinkAftereffects).
			Add(db, GASSY, "Gassy", "This Duplicant drank a natural gas soda and is passing it back out. Stand upwind.",
				CYCLE / 2f, true);
			Add(db, DISINFECTED, "Disinfected", "This Duplicant drank a chlorine soda. Nothing that comes out of them carries food poisoning germs, but it tasted like a swimming pool.",
				CYCLE / 2f, false,
				new AttributeModifier("QualityOfLife", -1f, "Disinfected"));
			Add(db, SOUR_BREATH, "Rotten Breath", "This Duplicant drank a sour gas soda and nobody wants to stand near them. " + ROTTEN_BREATH_DECOR + " decor.",
				CYCLE / 2f, true);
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

			if (IsBionic(duplicant))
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
			ApplyOutcome(duplicant, effects, outcome, element, mass);
			duplicant.GetComponent<DrinkAftereffects>()?.Refresh();
			ApplyTemperature(duplicant, effects, element, temperature);
		}

		/// <summary>
		/// A soda from Flexible Soda Fountain: the liquid counts the same as from the cooler, and
		/// the gas adds its own effect from <see cref="SodaGases"/>. Only one vomit per soda.
		/// </summary>
		public static void ApplySoda(GameObject duplicant, SimHashes liquid, float liquidTemperature, float liquidMass, SimHashes gas)
		{
			if (duplicant == null || IsBionic(duplicant))
			{
				return;
			}
			Apply(duplicant, liquid, liquidTemperature, liquidMass);
			if (SodaGases.TryGetValue(gas, out DrinkOutcome outcome) && outcome != DrinkOutcome.Nothing)
			{
				if (outcome.Vomit && For(liquid).Vomit)
				{
					outcome = new DrinkOutcome { Effects = outcome.Effects };
				}
				// The gas itself doesn't come back up: no mass, only the usual polluted water.
				ApplyOutcome(duplicant, duplicant.GetComponent<Effects>(), outcome, gas, 0f);
				duplicant.GetComponent<DrinkAftereffects>()?.Refresh();
			}
		}

		/// <summary>Bionic duplicants neither get sick nor vomit.</summary>
		private static bool IsBionic(GameObject duplicant)
		{
			MinionIdentity identity = duplicant.GetComponent<MinionIdentity>();
			return identity != null && identity.model == BionicMinionConfig.MODEL;
		}

		private static void ApplyOutcome(GameObject duplicant, Effects effects, DrinkOutcome outcome, SimHashes element, float mass)
		{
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
		}

		private static void ApplyTemperature(GameObject duplicant, Effects effects, SimHashes element, float temperature)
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
			// Steel, magma and molten iron burn, and hydrogen chills, only when their buff wears off
			// (see DrinkAftereffects). Super-Frostproof covers any cold.
			if ((effect == SCALDED && effects != null && (effects.HasEffect(STEEL) || effects.HasEffect(MAGMA_WALKER) || effects.HasEffect(IRON_DUPE))) ||
				(effect == BRAIN_FREEZE && effects != null && (effects.HasEffect(FROSTPROOF) || effects.HasEffect(HYDROGEN_FLIGHT))))
			{
				return;
			}

			effects?.Add(effect, true);
			// Molten gold and lead scald the mouth but do no harm beyond that.
			if (element == SimHashes.MoltenGold || element == SimHashes.MoltenLead)
			{
				return;
			}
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
			WaterCoolerPiping piping = __state.Storage.GetComponent<WaterCoolerPiping>();
			if (piping != null)
			{
				piping.LastDrinkValid = true;
				piping.LastDrinkElement = __state.Element;
				piping.LastDrinkTemperature = __state.Temperature;
			}
			DrinkEffects.Apply(__0, __state.Element, __state.Temperature, drunk);
		}
	}
}
