using System;
using System.IO;
using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace RelentlessGeysers
{
	/// <summary>
	/// Settings, shown in the game's Mods screen (the Options button next to the mod) through
	/// PLib Options. They are stored in mods/config/RelentlessGeysers/config.json, which
	/// survives mod updates. Every change needs a game restart.
	/// </summary>
	[Serializable]
	[RestartRequired]
	[ConfigFile(SharedConfigLocation: true)]
	[JsonObject(MemberSerialization.OptIn)]
	public class Config : SingletonOptions<Config>
	{
		private const string GEYSERS = "Geysers";
		private const string PRESSURE = "Pressure damage";
		private const string FLUIDS = "Fluids";
		private const string WORLD = "World generation";

		[Option("Geysers never over-pressurize",
			"Geysers ignore their max pressure and keep erupting no matter how much has built up around them. This also overrides geotuners.",
			GEYSERS)]
		[JsonProperty]
		public bool GeysersNeverOverpressure { get; set; } = true;

		[Option("Geysers break entombment",
			"An erupting geyser breaks whatever solid is plugging its outlet or burying it, including its own cooled lava. While it breaks out, the rock around it takes some damage too.",
			GEYSERS)]
		[JsonProperty]
		public bool GeysersBreakEntombment { get; set; } = true;

		[Option("Breakout speed",
			"Share of a tile's health an erupting geyser removes each second from whatever blocks it. Needs \"Geysers break entombment\".",
			GEYSERS, Format = "P0")]
		[Limit(0.05, 1.0)]
		[JsonProperty]
		public float EntombmentDamagePerSecond { get; set; } = 0.2f;

		[Option("Flooded gas vents keep erupting",
			"A gas vent whose outlet is under liquid keeps erupting, and its gas bubbles up through the liquid. Normally a flooded gas vent emits nothing. Needs \"Geysers break entombment\".",
			GEYSERS)]
		[JsonProperty]
		public bool DrownedGasVentsErupt { get; set; } = true;

		[Option("Pressure damage",
			"Liquids and gases that build up too much pressure damage the natural tiles and buildings around them, with no single-tile or diagonal loopholes. Damage never heals.",
			PRESSURE)]
		[JsonProperty]
		public bool PressureDamage { get; set; } = true;

		[Option("Liquid wall limit",
			"A liquid starts damaging neighbouring walls once a tile holds this many times its normal full-tile mass, scaled up for stronger walls. Water is 1000 kg per tile, so 2x means about 2000 kg against a weak wall. Lower is harder.",
			PRESSURE, Format = "0.0x")]
		[Limit(1.0, 5.0)]
		[JsonProperty]
		public float LiquidPressureMultiplier { get; set; } = 2f;

		[Option("Gas wall limit (100 kg = hard)",
			"A gas starts damaging neighbouring walls above this many kg per tile, scaled up for stronger walls.\n\n100 kg is HARD MODE: steam from boiling water can crack open whole regions of the map. 1000 kg is gentle: only sealed, heavily pressurized pockets break.",
			PRESSURE, Format = "0 kg")]
		[Limit(100, 1000)]
		[JsonProperty]
		public float GasPressureKg { get; set; } = 100f;

		[Option("Wall damage speed",
			"Share of a wall's health removed each second when the pressure is exactly at the limit. It rises with how far over the limit the pressure is, up to 5 times this.",
			PRESSURE, Format = "P1")]
		[Limit(0.005, 0.1)]
		[JsonProperty]
		public float DamagePerSecond { get; set; } = 0.02f;

		[Option("Doors and new tiles keep fluids",
			"Liquid or gas in a tile that a door closes on, or that a tile is built in, is moved to the nearest open tile instead of being deleted, through the walls if it is boxed in.",
			FLUIDS)]
		[JsonProperty]
		public bool DisplacedFluidsKeepMass { get; set; } = true;

		[Option("Core volcanoes (3 = hard)",
			"How many volcanoes go in the magma core: always in the Relentless Swamp start, and in other starts when \"Core volcanoes on every start\" is on.\n\n3 is HARD MODE. Only affects worlds generated after the change; existing saves keep theirs.",
			WORLD)]
		[Limit(1, 3)]
		[JsonProperty]
		public int CoreVolcanoes { get; set; } = 3;

		[Option("Core volcanoes on every start",
			"Adds the core volcanoes to the magma core of the starting asteroid in any other cluster, in the base game and Spaced Out. A start without a magma core gets none, and a small core gets as many as fit.\n\nOnly affects worlds generated after the change.",
			WORLD)]
		[JsonProperty]
		public bool CoreVolcanoesOnEveryStart { get; set; } = true;

		/// <summary>
		/// Settings used to live in config.json next to the DLL. Copy that file to PLib's
		/// shared location the first time, so edited values carry over (the names match).
		/// </summary>
		public static void ImportOldFile(string modDirectory)
		{
			try
			{
				string old = Path.Combine(modDirectory, "config.json");
				string shared = POptions.GetConfigFilePath(typeof(Config));
				if (string.IsNullOrEmpty(shared) || !File.Exists(old) || File.Exists(shared)
					|| string.Equals(Path.GetFullPath(old), Path.GetFullPath(shared), StringComparison.OrdinalIgnoreCase))
				{
					return;
				}
				Directory.CreateDirectory(Path.GetDirectoryName(shared));
				File.Copy(old, shared);
				Debug.Log("[RelentlessGeysers] Moved settings from " + old + " to " + shared);
			}
			catch (Exception e)
			{
				Debug.LogWarning("[RelentlessGeysers] Could not move the old config.json, using defaults: " + e.Message);
			}
		}
	}
}
