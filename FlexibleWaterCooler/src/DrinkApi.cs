using UnityEngine;

namespace FlexibleWaterCooler
{
	/// <summary>
	/// What Flexible Soda Fountain calls, by reflection, when both mods are installed. Keep these
	/// names and signatures stable: the soda mod looks them up by name.
	/// </summary>
	public static class DrinkApi
	{
		/// <summary>Whether a soda may be made with this gas.</summary>
		public static bool IsSodaGas(SimHashes gas)
		{
			return DrinkEffects.SodaGases.ContainsKey(gas);
		}

		/// <summary>
		/// Applies a soda's consequences: the liquid's, as if drunk from a Water Cooler, and the gas's.
		/// </summary>
		public static void ApplySoda(GameObject duplicant, SimHashes liquid, float liquidTemperature, float liquidMass, SimHashes gas)
		{
			DrinkEffects.ApplySoda(duplicant, liquid, liquidTemperature, liquidMass, gas);
		}
	}
}
