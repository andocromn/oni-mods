using System;
using System.IO;
using Newtonsoft.Json;

namespace RelentlessGeysers
{
	/// <summary>
	/// Settings, stored as config.json next to the mod DLL. The file is created with
	/// defaults on first launch; edit it and restart the game to apply changes.
	/// </summary>
	public class Config
	{
		public static Config Instance { get; private set; } = new Config();

		/// <summary>Geysers ignore their max pressure and keep emitting no matter what.</summary>
		public bool GeysersNeverOverpressure = true;

		/// <summary>An erupting geyser breaks whatever solid is plugging or entombing it.</summary>
		public bool GeysersBreakEntombment = true;

		/// <summary>Fraction of a tile's health an erupting geyser removes per second from whatever blocks it.</summary>
		public float EntombmentDamagePerSecond = 0.2f;

		/// <summary>
		/// A gas vent whose outlet is under liquid keeps erupting: its gas bubbles up through
		/// the liquid. (Normally a flooded gas vent emits nothing.)
		/// Needs GeysersBreakEntombment.
		/// </summary>
		public bool DrownedGasVentsErupt = true;

		/// <summary>
		/// Liquid or gas in a tile that a door closes on, or that a tile is built in, is never
		/// deleted: it is moved to the nearest open tile, through the walls if it is boxed in.
		/// (Normally a door closing on a boxed-in tile deletes what was in it.)
		/// </summary>
		public bool DisplacedFluidsKeepMass = true;

		/// <summary>Enables the loophole-free pressure damage scan.</summary>
		public bool PressureDamage = true;

		/// <summary>
		/// A liquid starts damaging neighbouring walls once its mass in a cell exceeds
		/// (the liquid's normal full-tile mass) x this x (wall strength factor).
		/// Water is 1000 kg per tile, so 2.0 means a sandstone wall starts failing at 2000 kg.
		/// </summary>
		public float LiquidPressureMultiplier = 2f;

		/// <summary>A gas starts damaging neighbouring walls above this many kg per cell x (wall strength factor).</summary>
		public float GasPressureKg = 100f;

		/// <summary>
		/// Fraction of a wall's health removed per second when the pressure is exactly at the limit.
		/// Scales up with how far over the limit the pressure is (capped at 5x).
		/// </summary>
		public float DamagePerSecond = 0.02f;

		public static void Load(string modDirectory)
		{
			string file = Path.Combine(modDirectory, "config.json");
			try
			{
				if (File.Exists(file))
				{
					Instance = JsonConvert.DeserializeObject<Config>(File.ReadAllText(file)) ?? new Config();
				}
				// Always write back so new options show up in existing files.
				File.WriteAllText(file, JsonConvert.SerializeObject(Instance, Formatting.Indented));
			}
			catch (Exception e)
			{
				Debug.LogWarning("[RelentlessGeysers] Could not read/write " + file + ", using defaults: " + e.Message);
				Instance = Instance ?? new Config();
			}
		}
	}
}
