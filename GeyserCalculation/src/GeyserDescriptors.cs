using System;
using System.Collections.Generic;

namespace GeyserCalculation
{
	/// <summary>
	/// Builds the extra lines for a geyser's information panel.
	///
	/// All figures come from the geyser's live configuration, so geotuners are already
	/// taken into account. Values that depend on the dormancy cycle stay hidden until the
	/// geyser has been analyzed, the same as the game's own dormancy figures.
	/// </summary>
	internal static class GeyserDescriptors
	{
		private const float KELVIN = 273.15f;

		/// <summary>Outputs hotter than this are measured as heat above it (a steam turbine's exhaust temperature).</summary>
		private const float HEAT_REFERENCE_K = 95f + KELVIN;

		/// <summary>Outputs colder than this are measured as cooling up to it (a comfortable base temperature).</summary>
		private const float COOL_REFERENCE_K = 20f + KELVIN;

		// Steam turbine: takes up to 2 kg/s of steam, needs at least 125 °C, runs at full power
		// from 200 °C and returns the water at 95 °C.
		private const float TURBINE_STEAM_KG_S = 2f;
		private const float TURBINE_MIN_K = 125f + KELVIN;
		private const float TURBINE_IDEAL_K = 200f + KELVIN;
		private const float TURBINE_EXHAUST_K = 95f + KELVIN;

		/// <summary>Grams per kilogram: specific heat capacity is in DTU per gram per degree.</summary>
		private const float G_PER_KG = 1000f;

		public static void Append(Geyser geyser, List<Descriptor> descriptors)
		{
			try
			{
				AppendUnsafe(geyser, descriptors);
			}
			catch (Exception e)
			{
				// Never take the info panel down with us.
				Debug.LogWarning("[GeyserCalculation] Could not calculate geyser values: " + e);
			}
		}

		private static void AppendUnsafe(Geyser geyser, List<Descriptor> descriptors)
		{
			var config = geyser.configuration;

			float emitRate = config.GetEmitRate();           // kg/s while erupting
			float iterationPercent = config.GetIterationPercent();
			float yearPercent = config.GetYearPercent();
			float onDuration = config.GetOnDuration();       // s erupting per eruption cycle
			float offDuration = config.GetOffDuration();     // s idle per eruption cycle
			float yearOffDuration = config.GetYearOffDuration(); // s dormant
			float temperature = config.GetTemperature();

			if (emitRate <= 0f)
			{
				return;
			}

			var studyable = geyser.GetComponent<Studyable>();
			bool studied = studyable == null || studyable.Studied;

			float activeFlow = emitRate * iterationPercent;  // average while not dormant
			float totalFlow = activeFlow * yearPercent;      // lifetime average
			float eruptionBuffer = activeFlow * offDuration; // carries active flow through each idle gap
			float dormancyBuffer = totalFlow * yearOffDuration; // carries lifetime flow through dormancy

			// Flow
			Add(descriptors, 0,
				"<b>Flow Information:</b>",
				"Calculated flow rates for this geyser");
			Add(descriptors, 1,
				string.Format("Average Active Flow: {0}", Rate(activeFlow)),
				string.Format("While active (not dormant) this geyser outputs {0} on average", Rate(activeFlow)));
			Add(descriptors, 1,
				string.Format("Eruption Buffer: {0}", Mass(eruptionBuffer)),
				string.Format("Store {0} to keep a constant flow of {1} through the idle gaps between eruptions", Mass(eruptionBuffer), Rate(activeFlow)));
			if (studied)
			{
				Add(descriptors, 1,
					string.Format("Total Average Flow: {0}", Rate(totalFlow)),
					string.Format("Averaged over eruptions and dormancy, this geyser outputs {0}", Rate(totalFlow)));
				Add(descriptors, 1,
					string.Format("Dormancy Buffer: {0}", Mass(dormancyBuffer)),
					string.Format("Store {0} to keep a constant flow of {1} through dormancy", Mass(dormancyBuffer), Rate(totalFlow)));
			}
			else
			{
				Add(descriptors, 1,
					"Total Average Flow: (Requires Analysis)",
					"Analyze this geyser to see its average output including dormancy");
				Add(descriptors, 1,
					"Dormancy Buffer: (Requires Analysis)",
					"Analyze this geyser to see how much output to store for dormancy");
			}

			// Heat or cooling
			Element element = ElementLoader.FindElementByHash(config.GetElement());
			if (element == null || element.specificHeatCapacity <= 0f)
			{
				return;
			}

			bool hot = temperature > HEAT_REFERENCE_K;
			bool cold = temperature < COOL_REFERENCE_K;
			if (!hot && !cold)
			{
				return;
			}

			float reference = hot ? HEAT_REFERENCE_K : COOL_REFERENCE_K;
			// DTU per kg of output, relative to the reference temperature (positive for both heat and cooling).
			float dtuPerKg = G_PER_KG * element.specificHeatCapacity * Math.Abs(temperature - reference);
			float peakDtu = emitRate * dtuPerKg;
			float activeDtu = activeFlow * dtuPerKg;
			float totalDtu = totalFlow * dtuPerKg;
			float eruptionDtu = emitRate * onDuration * dtuPerKg;

			string kind = hot ? "heat" : "cooling";
			Add(descriptors, 0,
				hot
					? string.Format("<b>Heat Production (above {0}):</b>", Temp(reference))
					: string.Format("<b>Cooling Output (to {0}):</b>", Temp(reference)),
				string.Format("Thermal energy carried by this geyser's output relative to {0}. Counts temperature only, not phase changes.", Temp(reference)));
			Add(descriptors, 1,
				string.Format("Erupting: {0}", HeatRate(peakDtu)),
				string.Format("{0} of {1} while erupting", HeatRate(peakDtu), kind));
			Add(descriptors, 1,
				string.Format("Active: {0}", HeatRate(activeDtu)),
				string.Format("{0} of {1} on average while active (not dormant)", HeatRate(activeDtu), kind) + TurbineNote(hot, activeDtu));
			if (studied)
			{
				Add(descriptors, 1,
					string.Format("Total Average: {0}", HeatRate(totalDtu)),
					string.Format("{0} of {1} averaged over eruptions and dormancy", HeatRate(totalDtu), kind) + TurbineNote(hot, totalDtu));
			}
			else
			{
				Add(descriptors, 1,
					"Total Average: (Requires Analysis)",
					string.Format("Analyze this geyser to see its average {0} including dormancy", kind));
			}
			Add(descriptors, 1,
				string.Format("Per Eruption: {0}", Heat(eruptionDtu)),
				string.Format("One eruption carries {0} of {1} in total", Heat(eruptionDtu), kind));

			// Steam turbines
			if (element.id == SimHashes.Steam)
			{
				float turbines = activeFlow / TURBINE_STEAM_KG_S;
				string tooltip = string.Format("While active, this geyser's steam can supply {0:0.##} steam turbines at their full {1}", turbines, Rate(TURBINE_STEAM_KG_S));
				if (temperature < TURBINE_MIN_K)
				{
					tooltip += string.Format("\nThis steam is below {0} and must be heated before a steam turbine will use it", Temp(TURBINE_MIN_K));
				}
				else if (temperature > TURBINE_IDEAL_K)
				{
					tooltip += string.Format("\nThis steam is above {0}, so feeding it straight to turbines wastes some heat", Temp(TURBINE_IDEAL_K));
				}
				Add(descriptors, 1, string.Format("Steam Turbines (direct): {0:0.##}", turbines), tooltip);
			}
		}

		/// <summary>DTU/s removed by one steam turbine running flat out on 200 °C steam.</summary>
		private static float FullTurbineDtu()
		{
			Element steam = ElementLoader.FindElementByHash(SimHashes.Steam);
			float shc = steam != null ? steam.specificHeatCapacity : 4.179f;
			return TURBINE_STEAM_KG_S * G_PER_KG * shc * (TURBINE_IDEAL_K - TURBINE_EXHAUST_K);
		}

		private static string TurbineNote(bool hot, float dtuPerSecond)
		{
			if (!hot)
			{
				return "";
			}
			return string.Format("\nThis much heat could run about {0:0.##} steam turbines at full power, if it all reached them", dtuPerSecond / FullTurbineDtu());
		}

		private static void Add(List<Descriptor> descriptors, int indent, string text, string tooltip)
		{
			var descriptor = new Descriptor(text, tooltip, Descriptor.DescriptorType.Effect, false);
			if (indent > 0)
			{
				descriptor = descriptor.IncreaseIndent(indent);
			}
			descriptors.Add(descriptor);
		}

		private static string Rate(float kgPerSecond) => GameUtil.GetFormattedMass(kgPerSecond, GameUtil.TimeSlice.PerSecond);

		private static string Mass(float kg) => GameUtil.GetFormattedMass(kg);

		private static string Temp(float kelvin) => GameUtil.GetFormattedTemperature(kelvin);

		// The game's own heat formatters print rates with four decimals and never group digits
		// (337.5753 kDTU/s, 109799.8 kDTU), which is hard to read at geyser scale. Same units,
		// rounded and with thousands separators instead.

		/// <summary>e.g. 337.6 kDTU/s, 4,221.7 kDTU/s, 850.5 DTU/s.</summary>
		private static string HeatRate(float dtuPerSecond)
		{
			return Math.Abs(dtuPerSecond) >= 1000f
				? (dtuPerSecond / 1000f).ToString("#,##0.0") + STRINGS.UI.UNITSUFFIXES.HEAT.KDTU_S
				: dtuPerSecond.ToString("#,##0.0") + STRINGS.UI.UNITSUFFIXES.HEAT.DTU_S;
		}

		/// <summary>e.g. 109,800 kDTU, 52.3 kDTU, 850 DTU.</summary>
		private static string Heat(float dtu)
		{
			float kdtu = dtu / 1000f;
			if (Math.Abs(kdtu) >= 100f)
			{
				return kdtu.ToString("#,##0") + STRINGS.UI.UNITSUFFIXES.HEAT.KDTU;
			}
			if (Math.Abs(kdtu) >= 1f)
			{
				return kdtu.ToString("#,##0.0") + STRINGS.UI.UNITSUFFIXES.HEAT.KDTU;
			}
			return dtu.ToString("#,##0") + STRINGS.UI.UNITSUFFIXES.HEAT.DTU;
		}
	}
}
