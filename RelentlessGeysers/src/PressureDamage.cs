using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using STRINGS;
using UnityEngine;

namespace RelentlessGeysers
{
	/// <summary>
	/// Shared rules for what counts as a wall and how it takes damage.
	///
	/// The vanilla pressure rules live in the native sim and only cover liquids pushing on
	/// a single-thickness solid tile. This reimplements pressure damage in managed code
	/// with none of the exemptions.
	/// </summary>
	public static class PressureDamage
	{
		private const int DO_BUILDING_DAMAGE = -794517298; // GameHashes.DoBuildingDamage
		private const byte GAS_IMPERMEABLE = (byte)Sim.Cell.Properties.GasImpermeable;
		private const byte LIQUID_IMPERMEABLE = (byte)Sim.Cell.Properties.LiquidImpermeable;
		private const byte UNBREAKABLE = (byte)Sim.Cell.Properties.Unbreakable;

		public const string GAS_PRESSURE_NAME = "Gas Pressure";
		public const string GEYSER_PRESSURE_NAME = "Geyser Pressure";

		/// <summary>Weakest possible wall factor, used to cheaply skip cells that can't hurt anything.</summary>
		public const float MIN_STRENGTH_FACTOR = 0.75f;

		/// <summary>
		/// True if the cell holds back the given kind of fluid and is something we are allowed to break.
		/// Neutronium and cells flagged unbreakable (sealed POI doors) are the only exceptions.
		/// </summary>
		public static bool IsBreakableBarrier(int cell, bool sourceIsLiquid)
		{
			byte props = Grid.Properties[cell];
			if ((props & UNBREAKABLE) != 0)
			{
				return false;
			}
			Element element = Grid.Element[cell];
			if (element.IsSolid)
			{
				return element.id != SimHashes.Unobtanium;
			}
			// Not a solid sim cell, but a building is sealing it (airflow tiles block liquids only).
			return (props & (sourceIsLiquid ? LIQUID_IMPERMEABLE : GAS_IMPERMEABLE)) != 0;
		}

		/// <summary>True for any solid we may dig or break, whatever is pushing on it.</summary>
		public static bool IsBreakableSolid(int cell)
		{
			if ((Grid.Properties[cell] & UNBREAKABLE) != 0)
			{
				return false;
			}
			if (Grid.Element[cell].IsSolid)
			{
				return Grid.Element[cell].id != SimHashes.Unobtanium;
			}
			return Grid.Solid[cell];
		}

		/// <summary>How much pressure a wall holds relative to plain sandstone (1.0).</summary>
		public static float StrengthFactor(int cell)
		{
			float strength = Grid.Element[cell].IsSolid ? Grid.Element[cell].strength : 1f;
			float multiplier = 1f;
			GameObject building = GetSealingBuilding(cell, out _);
			if (building != null)
			{
				PrimaryElement pe = building.GetComponent<PrimaryElement>();
				if (pe != null && pe.Element != null)
				{
					strength = pe.Element.strength;
				}
				SimCellOccupier occupier = building.GetComponent<SimCellOccupier>();
				if (occupier != null)
				{
					// Bunker-style tiles are tougher, but nothing is allowed to be effectively infinite.
					multiplier = Mathf.Clamp(occupier.strengthMultiplier, 1f, 3f);
				}
			}
			return (MIN_STRENGTH_FACTOR + 0.5f * Mathf.Clamp(strength, 0f, 2.5f)) * multiplier;
		}

		/// <summary>The constructed tile or door making this cell a wall, if any.</summary>
		private static GameObject GetSealingBuilding(int cell, out bool isDoor)
		{
			isDoor = false;
			GameObject tile = Grid.Objects[cell, (int)ObjectLayer.FoundationTile];
			if (tile != null)
			{
				return tile;
			}
			GameObject building = Grid.Objects[cell, (int)ObjectLayer.Building];
			if (building != null && building.GetComponent<Door>() != null)
			{
				isDoor = true;
				return building;
			}
			return null;
		}

		/// <summary>
		/// Removes <paramref name="amount"/> (0..1 of full health) from the wall in <paramref name="cell"/>,
		/// destroying it when it runs out.
		/// </summary>
		public static void Damage(int cell, float amount, int sourceCell, string sourceName)
		{
			if (amount <= 0f || WorldDamage.Instance == null)
			{
				return;
			}
			string pop = UI.GAMEOBJECTEFFECTS.DAMAGE_POPS.LIQUID_PRESSURE;
			GameObject building = GetSealingBuilding(cell, out bool isDoor);

			// Natural tiles and ordinary solid constructed tiles: the vanilla path does everything
			// (cracks, building HP, leak effects, digging the cell out when it fails).
			if (Grid.Element[cell].IsSolid && !isDoor)
			{
				WorldDamage.Instance.ApplyDamage(cell, amount, sourceCell, sourceName, pop);
				return;
			}

			// Doors and tiles that aren't solid in the sim (airflow tiles) can't be dug out,
			// so wear down the building itself and tear it out when it fails.
			if (building == null)
			{
				return;
			}
			BuildingHP hp = building.GetComponent<BuildingHP>();
			if (hp != null && hp.invincible)
			{
				Grid.Damage[cell] = 0f;
				return;
			}
			float damage = Grid.Damage[cell] + amount;
			Grid.Damage[cell] = Mathf.Min(1f, damage);
			if (hp != null)
			{
				int points = Mathf.RoundToInt(Mathf.Max(hp.HitPoints - (1f - damage) * hp.MaxHitPoints, 0f));
				if (points > 0)
				{
					building.BoxingTrigger(DO_BUILDING_DAMAGE, new BuildingHP.DamageSourceInfo
					{
						damage = points,
						source = sourceName,
						popString = pop
					});
				}
			}
			if (damage >= 1f)
			{
				Grid.Damage[cell] = 0f;
				Deconstructable deconstructable = building.GetComponent<Deconstructable>();
				if (deconstructable != null)
				{
					deconstructable.ForceDestroyAndGetMaterials();
				}
				else
				{
					Util.KDestroyGameObject(building);
				}
			}
		}
	}

	/// <summary>
	/// Once a second, looks at every liquid and gas cell in the world. Any cell holding more
	/// than its pressure limit damages every wall it touches. There is no thickness check
	/// (the next layer simply becomes the new wall), no exemption for airflow tiles or doors,
	/// and gases count too.
	/// </summary>
	public class PressureDamageMonitor : KMonoBehaviour, ISim1000ms
	{
		private static readonly int[] dx = { -1, 1, 0, 0 };
		private static readonly int[] dy = { 0, 0, -1, 1 };

		public void Sim1000ms(float dt)
		{
			Config config = Config.Instance;
			float gasLimit = Mathf.Max(0.1f, config.GasPressureKg);
			float liquidMultiplier = Mathf.Max(0.1f, config.LiquidPressureMultiplier);
			// No fluid below this mass can damage even the weakest wall; skips almost every gas cell.
			float cheapReject = gasLimit * PressureDamage.MIN_STRENGTH_FACTOR;
			int width = Grid.WidthInCells;
			int height = Grid.HeightInCells;
			string liquidName = BUILDINGS.DAMAGESOURCES.LIQUID_PRESSURE;

			for (int y = 0; y < height; y++)
			{
				int row = y * width;
				for (int x = 0; x < width; x++)
				{
					int cell = row + x;
					float mass = Grid.Mass[cell];
					if (mass < cheapReject)
					{
						continue;
					}
					Element element = Grid.Element[cell];
					bool isLiquid = element.IsLiquid;
					if (!isLiquid && !element.IsGas)
					{
						continue;
					}
					float limit = isLiquid ? element.maxMass * liquidMultiplier : gasLimit;
					if (mass < limit * PressureDamage.MIN_STRENGTH_FACTOR)
					{
						continue;
					}
					for (int i = 0; i < 4; i++)
					{
						int nx = x + dx[i];
						int ny = y + dy[i];
						if (nx < 0 || nx >= width || ny < 0 || ny >= height)
						{
							continue;
						}
						int neighbour = ny * width + nx;
						if (!PressureDamage.IsBreakableBarrier(neighbour, isLiquid))
						{
							continue;
						}
						float ratio = mass / (limit * PressureDamage.StrengthFactor(neighbour));
						if (ratio < 1f)
						{
							continue;
						}
						float amount = config.DamagePerSecond * Mathf.Min(ratio, 5f) * dt;
						PressureDamage.Damage(neighbour, amount, cell, isLiquid ? liquidName : PressureDamage.GAS_PRESSURE_NAME);
					}
				}
			}
		}
	}

	/// <summary>
	/// While its geyser is erupting, breaks any solid sitting on the outlet. If the sim keeps
	/// reporting the emitter as blocked for a few seconds (which, with unlimited pressure, can
	/// only mean it is walled in), it also breaks everything solid on and around the geyser body.
	///
	/// It also keeps drowned gas vents going. The sim's emitter silently emits nothing when a
	/// gas vent's outlet is a full tile of liquid (the geyser still shows as erupting), so for
	/// an eruption that starts or ends up under liquid this switches the sim emitter off and
	/// releases the same gas, at the same rate, as bubbles that rise through the liquid.
	/// </summary>
	public class GeyserBreakout : KMonoBehaviour, ISim1000ms
	{
		/// <summary>Most liquid tiles to look through for a surface the gas can come out at.</summary>
		private const int MAX_SEARCH = 20000;

		/// <summary>A drowned vent's output each second is split over this many bubbles.</summary>
		private const int BUBBLES_PER_SECOND = 3;

		/// <summary>
		/// Seconds the emitter must stay blocked before the geyser counts as walled in. The sim
		/// reports a brief block (about a second) at the start of every eruption even in open
		/// space, which must not be mistaken for entombment.
		/// </summary>
		private const float BLOCKED_SECONDS_BEFORE_BREAKOUT = 3f;

		private static readonly MethodInfo emitterUnblocked = AccessTools.Method(typeof(ElementEmitter), "OnEmitterUnblocked");
		private static readonly Queue<int> searchQueue = new Queue<int>();
		private static readonly HashSet<int> searched = new HashSet<int>();

		private Geyser geyser;
		private ElementEmitter emitter;
		private OccupyArea occupyArea;

		/// <summary>True while this component, not the sim, is emitting the current eruption.</summary>
		private bool drowned;

		/// <summary>How long the emitter has been reported blocked without a break.</summary>
		private float blockedSeconds;

		protected override void OnSpawn()
		{
			base.OnSpawn();
			geyser = GetComponent<Geyser>();
			emitter = GetComponent<ElementEmitter>();
			occupyArea = GetComponent<OccupyArea>();
		}

		public void Sim1000ms(float dt)
		{
			if (geyser == null || emitter == null || geyser.smi == null || !geyser.smi.IsInsideState(geyser.smi.sm.erupt))
			{
				// The geyser turns its own emitter back on when the next eruption starts.
				drowned = false;
				blockedSeconds = 0f;
				return;
			}
			float amount = Config.Instance.EntombmentDamagePerSecond * dt;
			int root = Grid.PosToCell(transform.GetPosition());
			int outlet = Grid.OffsetCell(root, (int)emitter.outputElement.outputElementOffset.x, (int)emitter.outputElement.outputElementOffset.y);
			if (!Grid.IsValidCell(outlet))
			{
				return;
			}
			if (EmitIfDrowned(outlet, dt))
			{
				blockedSeconds = 0f;
				Break(outlet, outlet, amount);
				return;
			}
			if (!emitter.isEmitterBlocked)
			{
				blockedSeconds = 0f;
				Break(outlet, outlet, amount);
				return;
			}
			blockedSeconds += dt;
			if (blockedSeconds < BLOCKED_SECONDS_BEFORE_BREAKOUT)
			{
				// Probably just the start-of-eruption blip: only clear the outlet itself for now.
				Break(outlet, outlet, amount);
				return;
			}
			for (int oy = -1; oy <= 1; oy++)
			{
				for (int ox = -1; ox <= 1; ox++)
				{
					Break(Grid.OffsetCell(outlet, ox, oy), outlet, amount);
				}
			}
			if (occupyArea != null)
			{
				foreach (CellOffset offset in occupyArea.OccupiedCellsOffsets)
				{
					int cell = Grid.OffsetCell(root, offset);
					// Skip cells the 3x3 around the outlet already covered.
					if (Mathf.Abs(Grid.CellColumn(cell) - Grid.CellColumn(outlet)) > 1 || Mathf.Abs(Grid.CellRow(cell) - Grid.CellRow(outlet)) > 1)
					{
						Break(cell, outlet, amount);
					}
				}
			}
		}

		/// <summary>
		/// Emits this second's gas ourselves if the vent is under liquid. Once that happens the
		/// rest of the eruption stays ours, so nothing is ever emitted twice.
		/// Returns true when the eruption is being handled here.
		/// </summary>
		private bool EmitIfDrowned(int outlet, float dt)
		{
			if (!Config.Instance.DrownedGasVentsErupt)
			{
				return false;
			}
			ElementConverter.OutputElement output = emitter.outputElement;
			Element gas = ElementLoader.FindElementByHash(output.elementHash);
			if (gas == null || !gas.IsGas || output.massGenerationRate <= 0f)
			{
				return false;
			}
			if (!drowned)
			{
				if (!Grid.Element[outlet].IsLiquid)
				{
					return false;
				}
				drowned = true;
			}
			if (emitter.IsSimActive)
			{
				emitter.SetEmitting(false);
			}
			if (emitter.isEmitterBlocked)
			{
				// The sim will not report again once its emitter is off, so clear a stale
				// "blocked" flag ourselves; it would leave the geyser showing over-pressure.
				emitterUnblocked?.Invoke(emitter, null);
			}
			if (Grid.Solid[outlet])
			{
				// Plugged as well as drowned: the caller breaks the plug first.
				return true;
			}

			float mass = output.massGenerationRate * dt;
			int germs = Mathf.RoundToInt(output.addedDiseaseCount * dt);
			if (!Grid.Element[outlet].IsLiquid)
			{
				// The liquid has gone (or our own gas is sitting on the outlet): emit normally.
				SimMessages.AddRemoveSubstance(outlet, output.elementHash, CellEventLogger.Instance.ElementEmitted, mass, output.minOutputTemperature, output.addedDiseaseIdx, germs);
			}
			else if (BubbleManager.instance != null && FindOpenCell(outlet) != Grid.InvalidCell)
			{
				SpawnBubbles(outlet, output, mass, germs);
			}
			else
			{
				// Sealed in with no gas anywhere (or no bubble system): push the liquid off the
				// outlet and start a pocket of gas there. It floats up the outlet's column, so
				// the bubbles of later seconds rise into it and join it.
				SimMessages.ReplaceAndDisplaceElement(outlet, output.elementHash, CellEventLogger.Instance.DebugTool, mass, output.minOutputTemperature, output.addedDiseaseIdx, germs);
			}
			return true;
		}

		/// <summary>
		/// Releases the gas as the game's own bubbles (the ones Oxycoral makes): they rise
		/// through the liquid without displacing it and turn into real gas where they surface,
		/// meet the same gas, or hit a ceiling.
		/// </summary>
		private static void SpawnBubbles(int outlet, ElementConverter.OutputElement output, float mass, int germs)
		{
			Vector3 centre = Grid.CellToPosCCC(outlet, Grid.SceneLayer.BuildingFront);
			for (int i = 0; i < BUBBLES_PER_SECOND; i++)
			{
				// Spread across the outlet tile, but stay inside it so they all rise up one column.
				Vector2 position = new Vector2(centre.x + Random.Range(-0.35f, 0.35f), centre.y + Random.Range(-0.3f, 0.3f));
				BubbleManager.Disease disease = new BubbleManager.Disease
				{
					Idx = output.addedDiseaseIdx,
					// Hand any rounding remainder to the last bubble so no germs are lost.
					Count = i == BUBBLES_PER_SECOND - 1 ? germs - germs / BUBBLES_PER_SECOND * (BUBBLES_PER_SECOND - 1) : germs / BUBBLES_PER_SECOND
				};
				BubbleManager.instance.SpawnBubble(output.elementHash, position, mass / BUBBLES_PER_SECOND, output.minOutputTemperature, disease);
			}
		}

		/// <summary>
		/// The outlet itself if it holds gas or nothing, otherwise the nearest gas or vacuum
		/// tile touching the body of liquid the outlet is in (upwards preferred).
		/// <see cref="Grid.InvalidCell"/> if there is none within reach, meaning the liquid has
		/// no surface for a bubble to come out at.
		/// </summary>
		private static int FindOpenCell(int outlet)
		{
			if (!Grid.Element[outlet].IsLiquid)
			{
				return outlet;
			}
			byte world = Grid.WorldIdx[outlet];
			searchQueue.Clear();
			searched.Clear();
			searchQueue.Enqueue(outlet);
			searched.Add(outlet);
			while (searchQueue.Count > 0 && searched.Count < MAX_SEARCH)
			{
				int cell = searchQueue.Dequeue();
				for (int i = 0; i < 4; i++)
				{
					int next = i == 0 ? Grid.CellAbove(cell) : i == 1 ? Grid.CellLeft(cell) : i == 2 ? Grid.CellRight(cell) : Grid.CellBelow(cell);
					if (!Grid.IsValidCell(next) || Grid.WorldIdx[next] != world || Grid.Solid[next] || !searched.Add(next))
					{
						continue;
					}
					if (!Grid.Element[next].IsLiquid)
					{
						return next;
					}
					searchQueue.Enqueue(next);
				}
			}
			return Grid.InvalidCell;
		}

		private static void Break(int cell, int outlet, float amount)
		{
			if (Grid.IsValidCell(cell) && PressureDamage.IsBreakableSolid(cell))
			{
				PressureDamage.Damage(cell, amount, outlet, PressureDamage.GEYSER_PRESSURE_NAME);
			}
		}
	}
}
