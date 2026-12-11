using System;
using System.Collections.Generic;
using HarmonyLib;
using ProcGen;
using ProcGenGame;
using UnityEngine;

namespace RelentlessGeysers
{
	/// <summary>
	/// Core volcanoes in the magma biome.
	///
	/// The Relentless Swamp pins up to three in its world file; the CoreVolcanoes setting
	/// leaves some out. With CoreVolcanoesOnEveryStart, the starting asteroid of any other
	/// cluster (base game or Spaced Out) that has a magma core gets the same number added.
	///
	/// The game drops a template wherever its rule says and never checks that it fits inside
	/// the biome, so a volcano could overwrite the abyssalite around the magma where the core
	/// is shallow. By the time templates are placed the terrain has already been rendered, so
	/// this looks at the real map: every tile that is inside a magma-core cell and is not
	/// abyssalite counts as "inside", and each volcano is moved to the closest spot that keeps
	/// <see cref="WANTED_CLEARANCE"/> tiles of magma biome on every side.
	/// </summary>
	public static class VolcanoPlacement
	{
		private const string WORLD_FILE = "RelentlessSwamp";

		/// <summary>Tiles of magma biome wanted between the template and the nearest abyssalite.</summary>
		private const int WANTED_CLEARANCE = 6;

		/// <summary>
		/// Rendered terrain of the worlds this class may place volcanoes in, kept from
		/// RenderToMap until the template step. Only starting worlds and the Relentless Swamp
		/// are kept, and each entry is dropped once its templates are placed.
		/// </summary>
		private static readonly Dictionary<WorldGenSettings, Sim.Cell[]> renderedCells = new Dictionary<WorldGenSettings, Sim.Cell[]>();

		private static bool IsOurWorld(WorldGenSettings settings)
		{
			string file = settings?.world?.filePath;
			return file != null && file.Contains(WORLD_FILE);
		}

		/// <summary>True for the starting asteroid of any other cluster (its terrain was kept above).</summary>
		private static bool IsOtherStartingWorld(WorldGenSettings settings)
		{
			if (settings == null || IsOurWorld(settings))
			{
				return false;
			}
			lock (renderedCells)
			{
				return renderedCells.ContainsKey(settings);
			}
		}

		/// <summary>Remembers the rendered terrain so the placement step can read it.</summary>
		[HarmonyPatch(typeof(WorldGen), nameof(WorldGen.RenderToMap))]
		public static class WorldGen_RenderToMap_Patch
		{
			public static void Postfix(WorldGen __instance, ref WorldgenSimData simData)
			{
				try
				{
					if (simData.cells == null)
					{
						return;
					}
					bool ours = IsOurWorld(__instance.Settings);
					bool otherStart = !ours && __instance.isStartingWorld && Config.Instance.CoreVolcanoesOnEveryStart;
					if (!ours && !otherStart)
					{
						return;
					}
					lock (renderedCells)
					{
						renderedCells[__instance.Settings] = simData.cells;
					}
				}
				catch (Exception e)
				{
					Debug.LogWarning("[RelentlessGeysers] Could not capture rendered terrain: " + e);
				}
			}
		}

		private const string CORE_VOLCANO = "geysers/big_volcano";

		/// <summary>The world file pins this many volcanoes in the core.</summary>
		private const int PINNED_CORE_VOLCANOES = 3;

		/// <summary>How many of the pinned core volcanoes to keep (the CoreVolcanoes setting, clamped).</summary>
		public static int CoreVolcanoCount => Mathf.Clamp(Config.Instance.CoreVolcanoes, 1, PINNED_CORE_VOLCANOES);

		/// <summary>Rules taken out of a world's list for this generation, with where they were, to put back afterwards.</summary>
		private static readonly Dictionary<List<ProcGen.World.TemplateSpawnRules>, List<KeyValuePair<int, ProcGen.World.TemplateSpawnRules>>> removedRules =
			new Dictionary<List<ProcGen.World.TemplateSpawnRules>, List<KeyValuePair<int, ProcGen.World.TemplateSpawnRules>>>();

		private static bool IsCoreVolcanoRule(ProcGen.World.TemplateSpawnRules rule)
		{
			return rule != null && rule.overridePlacement != Vector2I.minusone
				&& rule.names != null && rule.names.Count == 1 && rule.names[0] == CORE_VOLCANO;
		}

		/// <summary>
		/// Takes the unwanted core volcano rules out of the world's rule list before templates
		/// are chosen. One volcano keeps the middle one; two keep the outer pair. The list is
		/// shared by every generation of this world, so <see cref="RestoreCoreVolcanoes"/> puts
		/// the rules back once the step is done.
		/// </summary>
		private static void DropCoreVolcanoes(WorldGenSettings settings)
		{
			List<ProcGen.World.TemplateSpawnRules> rules = settings.world.worldTemplateRules;
			int keep = CoreVolcanoCount;
			if (rules == null)
			{
				return;
			}
			List<int> core = new List<int>();
			for (int i = 0; i < rules.Count; i++)
			{
				if (IsCoreVolcanoRule(rules[i]))
				{
					core.Add(i);
				}
			}
			if (keep >= core.Count)
			{
				return;
			}
			core.Sort((a, b) => rules[a].overridePlacement.x.CompareTo(rules[b].overridePlacement.x));
			HashSet<int> kept = new HashSet<int>();
			for (int k = 0; k < keep; k++)
			{
				int pick = keep == 1 ? (core.Count - 1) / 2 : Mathf.RoundToInt(k * (core.Count - 1) / (float)(keep - 1));
				kept.Add(core[pick]);
			}
			List<KeyValuePair<int, ProcGen.World.TemplateSpawnRules>> removed = new List<KeyValuePair<int, ProcGen.World.TemplateSpawnRules>>();
			for (int i = rules.Count - 1; i >= 0; i--)
			{
				if (core.Contains(i) && !kept.Contains(i))
				{
					removed.Insert(0, new KeyValuePair<int, ProcGen.World.TemplateSpawnRules>(i, rules[i]));
					rules.RemoveAt(i);
				}
			}
			lock (removedRules)
			{
				removedRules[rules] = removed;
			}
			Debug.Log($"[RelentlessGeysers] Core volcanoes set to {keep}: leaving out {removed.Count} of the {core.Count} pinned in the world file.");
		}

		/// <summary>Rules added to another start's list for this generation, to take out afterwards.</summary>
		private static readonly Dictionary<List<ProcGen.World.TemplateSpawnRules>, List<ProcGen.World.TemplateSpawnRules>> addedRules =
			new Dictionary<List<ProcGen.World.TemplateSpawnRules>, List<ProcGen.World.TemplateSpawnRules>>();

		private static bool HasMagmaCore(List<TerrainCell> terrainCells)
		{
			string magma = SubWorld.ZoneType.MagmaCore.ToString();
			return terrainCells != null && terrainCells.Exists(tc => tc.node.tags.Contains(magma));
		}

		private static bool InMagmaCore(TemplateSpawning.TemplateSpawner spawner)
		{
			return spawner?.terrainCell != null && spawner.terrainCell.node.tags.Contains(SubWorld.ZoneType.MagmaCore.ToString());
		}

		/// <summary>
		/// Adds CoreVolcanoCount "try one volcano in the magma core" rules to another cluster's
		/// starting world. They are TryOne, so a core too small to hold them never fails world
		/// generation: the volcano is just left out. <see cref="RestoreCoreVolcanoes"/> takes
		/// them out of the shared list again.
		/// </summary>
		private static void AddCoreVolcanoes(WorldGenSettings settings)
		{
			List<ProcGen.World.TemplateSpawnRules> rules = settings.world.worldTemplateRules;
			if (rules == null)
			{
				return;
			}
			List<ProcGen.World.TemplateSpawnRules> added = new List<ProcGen.World.TemplateSpawnRules>();
			for (int i = 0; i < CoreVolcanoCount; i++)
			{
				// The game only fills these from yaml, so its setters are private.
				ProcGen.World.AllowedCellsFilter filter = new ProcGen.World.AllowedCellsFilter();
				Traverse f = Traverse.Create(filter);
				f.Property("command").SetValue(ProcGen.World.AllowedCellsFilter.Command.Replace);
				f.Property("zoneTypes").SetValue(new List<SubWorld.ZoneType> { SubWorld.ZoneType.MagmaCore });

				ProcGen.World.TemplateSpawnRules rule = new ProcGen.World.TemplateSpawnRules();
				Traverse r = Traverse.Create(rule);
				r.Property("ruleId").SetValue("RelentlessGeysers_CoreVolcano_" + i);
				r.Property("names").SetValue(new List<string> { CORE_VOLCANO });
				r.Property("listRule").SetValue(ProcGen.World.TemplateSpawnRules.ListRule.TryOne);
				r.Property("times").SetValue(1);
				r.Property("priority").SetValue(150f);
				r.Property("allowDuplicates").SetValue(true);
				// Like the game's own Fossil Hunt rule for the magma core: the core is too hot
				// and too full of features for the strict checks.
				r.Property("useRelaxedFiltering").SetValue(true);
				r.Property("allowExtremeTemperatureOverlap").SetValue(true);
				r.Property("overridePlacement").SetValue(Vector2I.minusone);
				r.Property("allowedCellsFilter").SetValue(new List<ProcGen.World.AllowedCellsFilter> { filter });
				if (rule.names == null || rule.allowedCellsFilter == null || rule.listRule != ProcGen.World.TemplateSpawnRules.ListRule.TryOne)
				{
					throw new InvalidOperationException("could not fill in the volcano rule");
				}
				added.Add(rule);
				rules.Add(rule);
			}
			lock (addedRules)
			{
				addedRules[rules] = added;
			}
		}

		private static bool AddedCoreVolcanoes(WorldGenSettings settings)
		{
			List<ProcGen.World.TemplateSpawnRules> rules = settings?.world?.worldTemplateRules;
			if (rules == null)
			{
				return false;
			}
			lock (addedRules)
			{
				return addedRules.ContainsKey(rules);
			}
		}

		private static void RestoreCoreVolcanoes(WorldGenSettings settings)
		{
			List<ProcGen.World.TemplateSpawnRules> rules = settings?.world?.worldTemplateRules;
			if (rules == null)
			{
				return;
			}
			List<ProcGen.World.TemplateSpawnRules> added;
			lock (addedRules)
			{
				if (addedRules.TryGetValue(rules, out added))
				{
					addedRules.Remove(rules);
				}
			}
			if (added != null)
			{
				foreach (ProcGen.World.TemplateSpawnRules rule in added)
				{
					rules.Remove(rule);
				}
			}
			List<KeyValuePair<int, ProcGen.World.TemplateSpawnRules>> removed;
			lock (removedRules)
			{
				if (!removedRules.TryGetValue(rules, out removed))
				{
					return;
				}
				removedRules.Remove(rules);
			}
			// Ascending original positions, so each insert lands where it was.
			foreach (KeyValuePair<int, ProcGen.World.TemplateSpawnRules> entry in removed)
			{
				rules.Insert(Mathf.Min(entry.Key, rules.Count), entry.Value);
			}
		}

		[HarmonyPatch(typeof(TemplateSpawning), nameof(TemplateSpawning.DetermineTemplatesForWorld))]
		public static class TemplateSpawning_DetermineTemplatesForWorld_Patch
		{
			public static void Prefix(WorldGenSettings settings, List<TerrainCell> terrainCells)
			{
				try
				{
					if (IsOurWorld(settings))
					{
						DropCoreVolcanoes(settings);
					}
					else if (IsOtherStartingWorld(settings))
					{
						if (HasMagmaCore(terrainCells))
						{
							AddCoreVolcanoes(settings);
						}
						else
						{
							Debug.Log($"[RelentlessGeysers] The starting world '{settings.world.filePath}' has no magma core, so no core volcanoes were added.");
						}
					}
				}
				catch (Exception e)
				{
					Debug.LogWarning("[RelentlessGeysers] Could not apply the core volcano setting, leaving the world's volcanoes as they are: " + e);
					RestoreCoreVolcanoes(settings);
				}
			}

			/// <summary>Runs after the postfix (which still needs the changed list), even if generation threw.</summary>
			public static void Finalizer(WorldGenSettings settings)
			{
				try
				{
					RestoreCoreVolcanoes(settings);
					lock (renderedCells)
					{
						renderedCells.Remove(settings);
					}
				}
				catch (Exception e)
				{
					Debug.LogWarning("[RelentlessGeysers] Could not restore the world's volcano rules: " + e);
				}
			}

			public static void Postfix(WorldGenSettings settings, List<TerrainCell> terrainCells, ref List<RectInt> placedPOIBounds, List<TemplateSpawning.TemplateSpawner> __result)
			{
				try
				{
					bool ours = IsOurWorld(settings);
					bool added = !ours && AddedCoreVolcanoes(settings);
					if ((!ours && !added) || __result == null || terrainCells == null)
					{
						return;
					}
					Sim.Cell[] cells;
					lock (renderedCells)
					{
						renderedCells.TryGetValue(settings, out cells);
						renderedCells.Remove(settings);
					}
					if (ours)
					{
						Relocate(settings, terrainCells, placedPOIBounds, FindPinned(settings, __result), cells);
					}
					else
					{
						// The game picked a random magma cell for each; move them to fit inside the core.
						TemplateContainer volcano = TemplateCache.GetTemplate(CORE_VOLCANO);
						List<TemplateSpawning.TemplateSpawner> volcanoes = __result.FindAll(s => volcano != null && s.container == volcano && InMagmaCore(s));
						Debug.Log($"[RelentlessGeysers] Added {volcanoes.Count} of {CoreVolcanoCount} core volcanoes to the starting world '{settings.world.filePath}'" +
							(volcanoes.Count < CoreVolcanoCount ? " (its magma core has no room for more)." : "."));
						Relocate(settings, terrainCells, placedPOIBounds, volcanoes, cells);
					}
				}
				catch (Exception e)
				{
					// Never break world generation over this: the volcanoes just stay where they were placed.
					Debug.LogWarning("[RelentlessGeysers] Volcano placement check failed, keeping the volcanoes where they were placed: " + e);
				}
			}
		}

		/// <summary>The Relentless Swamp's pinned templates (the core volcanoes).</summary>
		private static List<TemplateSpawning.TemplateSpawner> FindPinned(WorldGenSettings settings, List<TemplateSpawning.TemplateSpawner> spawners)
		{
			List<TemplateSpawning.TemplateSpawner> pinned = new List<TemplateSpawning.TemplateSpawner>();
			foreach (ProcGen.World.TemplateSpawnRules rule in settings.world.worldTemplateRules)
			{
				if (rule.overridePlacement == Vector2I.minusone)
				{
					continue;
				}
				TemplateSpawning.TemplateSpawner spawner = spawners.Find(s => s.position == rule.overridePlacement && !pinned.Contains(s));
				if (spawner != null)
				{
					pinned.Add(spawner);
				}
			}
			return pinned;
		}

		/// <summary>
		/// Moves each spawner to the spot closest to where it is now that keeps the most magma
		/// biome (up to <see cref="WANTED_CLEARANCE"/> tiles) between it and the abyssalite.
		/// </summary>
		private static void Relocate(WorldGenSettings settings, List<TerrainCell> terrainCells, List<RectInt> placedPOIBounds, List<TemplateSpawning.TemplateSpawner> pinned, Sim.Cell[] cells)
		{
			if (pinned == null || pinned.Count == 0)
			{
				return;
			}

			int width = settings.world.worldsize.x;
			int height = settings.world.worldsize.y;
			int[] clearance = BuildClearanceMap(terrainCells, cells, width, height);
			int padding = settings.GetIntSetting("POIPadding");

			foreach (TemplateSpawning.TemplateSpawner spawner in pinned)
			{
				Vector2I pin = spawner.position;
				RectInt shape = spawner.container.GetTemplateBounds(Vector2I.zero, 0);

				// Its own reservation must not block it from staying put or shifting slightly.
				if (placedPOIBounds != null)
				{
					int own = placedPOIBounds.IndexOf(spawner.bounds);
					if (own >= 0)
					{
						placedPOIBounds.RemoveAt(own);
					}
				}

				int bestScore = -1;
				int bestDistance = int.MaxValue;
				Vector2I best = pin;
				for (int y = 0; y < height; y++)
				{
					for (int x = 0; x < width; x++)
					{
						int score = Score(clearance, width, height, shape, x, y);
						if (score < 0 || score < bestScore)
						{
							continue;
						}
						int dx = x - pin.x;
						int dy = y - pin.y;
						int distance = dx * dx + dy * dy;
						if (score == bestScore && distance >= bestDistance)
						{
							continue;
						}
						if (Overlaps(placedPOIBounds, spawner.container.GetTemplateBounds(new Vector2I(x, y), padding)))
						{
							continue;
						}
						bestScore = score;
						bestDistance = distance;
						best = new Vector2I(x, y);
					}
				}

				if (bestScore < 0)
				{
					Debug.LogWarning($"[RelentlessGeysers] No room inside the magma core for '{spawner.container.name}', leaving it at ({pin.x},{pin.y}).");
				}
				else
				{
					if (best != pin)
					{
						MoveSpawner(spawner, best, terrainCells);
					}
					string note = bestScore < WANTED_CLEARANCE ? " (core is thin here, this is the best available)" : "";
					Debug.Log($"[RelentlessGeysers] '{spawner.container.name}' at ({pin.x},{pin.y}) placed at ({best.x},{best.y}), {bestScore} tiles clear of the magma core's edge{note}.");
				}

				spawner.bounds = spawner.container.GetTemplateBounds(spawner.position, padding);
				placedPOIBounds?.Add(spawner.bounds);
			}
		}

		/// <summary>
		/// For every tile: how many tiles (in any direction, diagonals included) to the nearest
		/// tile that is outside the magma core or is abyssalite. Zero for those tiles themselves.
		/// </summary>
		private static int[] BuildClearanceMap(List<TerrainCell> terrainCells, Sim.Cell[] cells, int width, int height)
		{
			bool[] inside = new bool[width * height];
			string magma = SubWorld.ZoneType.MagmaCore.ToString();
			foreach (TerrainCell cell in terrainCells)
			{
				if (!cell.node.tags.Contains(magma))
				{
					continue;
				}
				Rect bounds = cell.poly.bounds;
				int x0 = Mathf.Max(0, Mathf.FloorToInt(bounds.xMin));
				int x1 = Mathf.Min(width - 1, Mathf.CeilToInt(bounds.xMax));
				int y0 = Mathf.Max(0, Mathf.FloorToInt(bounds.yMin));
				int y1 = Mathf.Min(height - 1, Mathf.CeilToInt(bounds.yMax));
				for (int y = y0; y <= y1; y++)
				{
					for (int x = x0; x <= x1; x++)
					{
						if (cell.poly.Contains(new Vector2(x + 0.5f, y + 0.5f)))
						{
							inside[x + y * width] = true;
						}
					}
				}
			}

			// The border between biomes is drawn in abyssalite on both sides of the cell edge.
			Element abyssalite = ElementLoader.FindElementByHash(SimHashes.Katairite);
			if (cells != null && cells.Length == inside.Length && abyssalite != null)
			{
				for (int i = 0; i < inside.Length; i++)
				{
					if (cells[i].elementIdx == abyssalite.idx)
					{
						inside[i] = false;
					}
				}
			}

			int[] clearance = new int[inside.Length];
			int far = width + height;
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					int i = x + y * width;
					if (!inside[i])
					{
						clearance[i] = 0;
						continue;
					}
					int d = far;
					d = Mathf.Min(d, At(clearance, width, height, x - 1, y) + 1);
					d = Mathf.Min(d, At(clearance, width, height, x - 1, y - 1) + 1);
					d = Mathf.Min(d, At(clearance, width, height, x, y - 1) + 1);
					d = Mathf.Min(d, At(clearance, width, height, x + 1, y - 1) + 1);
					clearance[i] = d;
				}
			}
			for (int y = height - 1; y >= 0; y--)
			{
				for (int x = width - 1; x >= 0; x--)
				{
					int i = x + y * width;
					if (clearance[i] == 0)
					{
						continue;
					}
					int d = clearance[i];
					d = Mathf.Min(d, At(clearance, width, height, x + 1, y) + 1);
					d = Mathf.Min(d, At(clearance, width, height, x + 1, y + 1) + 1);
					d = Mathf.Min(d, At(clearance, width, height, x, y + 1) + 1);
					d = Mathf.Min(d, At(clearance, width, height, x - 1, y + 1) + 1);
					clearance[i] = d;
				}
			}
			return clearance;
		}

		private static int At(int[] clearance, int width, int height, int x, int y)
		{
			// Off the map counts as outside.
			return (x < 0 || y < 0 || x >= width || y >= height) ? 0 : clearance[x + y * width];
		}

		/// <summary>
		/// Tiles of clearance the template would have at this position, capped at the wanted
		/// amount. Zero means it touches the edge; -1 means it would overlap it or leave the map.
		/// </summary>
		private static int Score(int[] clearance, int width, int height, RectInt shape, int x, int y)
		{
			int xMin = x + shape.xMin;
			int yMin = y + shape.yMin;
			int xMax = xMin + shape.width - 1;
			int yMax = yMin + shape.height - 1;
			if (xMin < 0 || yMin < 0 || xMax >= width || yMax >= height)
			{
				return -1;
			}
			int min = WANTED_CLEARANCE + 1;
			for (int ty = yMin; ty <= yMax; ty++)
			{
				for (int tx = xMin; tx <= xMax; tx++)
				{
					int c = clearance[tx + ty * width];
					if (c == 0)
					{
						return -1;
					}
					if (c < min)
					{
						min = c;
					}
				}
			}
			return min - 1;
		}

		private static bool Overlaps(List<RectInt> placed, RectInt bounds)
		{
			if (placed == null)
			{
				return false;
			}
			foreach (RectInt other in placed)
			{
				if (bounds.Overlaps(other))
				{
					return true;
				}
			}
			return false;
		}

		private static void MoveSpawner(TemplateSpawning.TemplateSpawner spawner, Vector2I position, List<TerrainCell> terrainCells)
		{
			spawner.position = position;
			TerrainCell target = terrainCells.Find(tc => tc.poly.Contains(new Vector2(position.x, position.y)));
			if (target == null || target == spawner.terrainCell)
			{
				return;
			}
			// Carry the "a template lives here" markers over to the new cell.
			Tag templateTag = spawner.terrainCell.node.templateTag;
			if (templateTag != Tag.Invalid && target.node.templateTag == Tag.Invalid)
			{
				spawner.terrainCell.node.templateTag = Tag.Invalid;
				spawner.terrainCell.node.tags.Remove(templateTag);
				spawner.terrainCell.node.tags.Remove(WorldGenTags.POI);
				target.node.templateTag = templateTag;
				target.node.tags.Add(templateTag);
				target.node.tags.Add(WorldGenTags.POI);
			}
			spawner.terrainCell = target;
		}
	}
}
