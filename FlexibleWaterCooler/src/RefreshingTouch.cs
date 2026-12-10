using System.Reflection;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace FlexibleWaterCooler
{
	/// <summary>
	/// The cooler gives vanilla's Refreshing Touch (heat resistance) after any drink, and to
	/// overheated duplicants who use it as a cooling station. Only a cool, wholesome drink should
	/// do that, not molten salt or polluted water: see <see cref="DrinkEffects.IsRefreshing"/>.
	/// Both ways in end here, while the liquid about to be drunk, or just drunk, is still the
	/// cooler's next drink.
	/// </summary>
	[HarmonyPatch]
	public static class HeatImmunityProvider_ApplyImmunityEffect_Patch
	{
		public static MethodBase TargetMethod()
		{
			return AccessTools.Method(typeof(HeatImmunityProvider.Instance), "ApplyImmunityEffect", new[] { typeof(Effects) });
		}

		public static bool Prefix(HeatImmunityProvider.Instance __instance)
		{
			GameObject station = __instance.gameObject;
			if (station == null || station.GetComponent<WaterCooler>() == null)
			{
				return true;
			}
			WaterCoolerPiping piping = station.GetComponent<WaterCoolerPiping>();
			if (piping != null && piping.LastDrinkValid && WaterCoolerPiping.NextDrink(station.GetComponent<Storage>()) == null)
			{
				// The last drink emptied the cooler: judge by what it was.
				return DrinkEffects.IsRefreshing(piping.LastDrinkElement, piping.LastDrinkTemperature);
			}
			return DrinkEffects.ServesRefreshing(station);
		}
	}
}
