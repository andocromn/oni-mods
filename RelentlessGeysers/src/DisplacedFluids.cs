using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace RelentlessGeysers
{
	/// <summary>
	/// Stops doors and freshly built tiles from deleting the liquid or gas they close on.
	///
	/// When a door closes or a tile is built, the game asks the sim to replace the cell with
	/// a solid and "displace" whatever was there. Where that goes is decided inside the sim,
	/// and when it finds nowhere it simply deletes it (the door crusher). Here the fluid is
	/// taken out of the request instead: the cell is replaced without displacement and this
	/// component puts the exact same mass, temperature and germs back into the world itself,
	/// in the nearest open tile, or the nearest one through the walls if the cell is boxed in.
	/// </summary>
	public class DisplacedFluids : KMonoBehaviour, ISim200ms
	{
		private struct Displaced
		{
			public int cell;
			public SimHashes element;
			public float mass;
			public float temperature;
			public byte diseaseIdx;
			public int diseaseCount;
		}

		/// <summary>Most open tiles to look through before giving up on a connected route.</summary>
		private const int MAX_SEARCH = 4000;

		/// <summary>How far (in tiles, through walls) a boxed-in fluid may be moved.</summary>
		private const int MAX_TELEPORT_RADIUS = 64;

		/// <summary>Sim ticks to keep treating a cell as "about to be solid" if the sim never confirms it.</summary>
		private const int CLOSING_TICKS = 10;

		private const byte GAS_IMPERMEABLE = (byte)Sim.Cell.Properties.GasImpermeable;
		private const byte LIQUID_IMPERMEABLE = (byte)Sim.Cell.Properties.LiquidImpermeable;

		private static readonly List<Displaced> displaced = new List<Displaced>();
		/// <summary>Cells that have been told to turn solid but have not yet, with the tick they were told.</summary>
		private static readonly Dictionary<int, int> closing = new Dictionary<int, int>();
		private static readonly List<int> expired = new List<int>();
		private static readonly Queue<int> searchQueue = new Queue<int>();
		private static readonly HashSet<int> searched = new HashSet<int>();
		private static bool active;
		private static int tick;

		protected override void OnSpawn()
		{
			base.OnSpawn();
			displaced.Clear();
			closing.Clear();
			tick = 0;
			active = true;
		}

		protected override void OnCleanUp()
		{
			active = false;
			displaced.Clear();
			closing.Clear();
			base.OnCleanUp();
		}

		/// <summary>
		/// Called for every "replace and displace" request. Returns true if the cell held a
		/// fluid that this component will now look after, in which case the caller must
		/// replace the cell without displacement.
		/// </summary>
		public static bool Capture(int cell, SimHashes newElement)
		{
			if (!active || !Grid.IsValidCell(cell) || Grid.Solid[cell])
			{
				return false;
			}
			Element incoming = ElementLoader.FindElementByHash(newElement);
			if (incoming == null || !incoming.IsSolid)
			{
				return false;
			}
			if (closing.ContainsKey(cell))
			{
				// Already captured and the sim has not caught up: the grid still shows the old
				// contents, so taking them again would duplicate them.
				return false;
			}
			// Remember it even when empty, so nothing else gets moved into it.
			closing[cell] = tick;
			Element old = Grid.Element[cell];
			float mass = Grid.Mass[cell];
			if (mass <= 0f || !(old.IsLiquid || old.IsGas))
			{
				return false;
			}
			displaced.Add(new Displaced
			{
				cell = cell,
				element = old.id,
				mass = mass,
				temperature = Grid.Temperature[cell],
				diseaseIdx = Grid.DiseaseIdx[cell],
				diseaseCount = Grid.DiseaseCount[cell]
			});
			return true;
		}

		/// <summary>
		/// Runs after everything else in the frame, so every cell of a multi-tile door is
		/// already known to be closing before any destination is chosen.
		/// </summary>
		private void LateUpdate()
		{
			if (displaced.Count == 0)
			{
				return;
			}
			foreach (Displaced fluid in displaced)
			{
				Release(fluid);
			}
			displaced.Clear();
		}

		public void Sim200ms(float dt)
		{
			tick++;
			if (closing.Count == 0)
			{
				return;
			}
			foreach (KeyValuePair<int, int> entry in closing)
			{
				if (Grid.Solid[entry.Key] || tick - entry.Value > CLOSING_TICKS)
				{
					expired.Add(entry.Key);
				}
			}
			foreach (int cell in expired)
			{
				closing.Remove(cell);
			}
			expired.Clear();
		}

		private static void Release(Displaced fluid)
		{
			Element element = ElementLoader.FindElementByHash(fluid.element);
			int target = FindConnected(fluid.cell, element);
			if (target == Grid.InvalidCell)
			{
				target = FindThroughWalls(fluid.cell, element);
			}
			if (target == Grid.InvalidCell)
			{
				Debug.LogWarning($"[RelentlessGeysers] Nowhere to put {fluid.mass} kg of {fluid.element} displaced from cell {fluid.cell}; it was lost.");
				return;
			}
			if (element.IsGas && Grid.Element[target].IsLiquid && BubbleManager.instance != null)
			{
				// Gas pushed out into liquid leaves as a bubble, like any other gas under liquid.
				BubbleManager.Disease disease = new BubbleManager.Disease { Idx = fluid.diseaseIdx, Count = fluid.diseaseCount };
				BubbleManager.instance.SpawnBubble(fluid.element, Grid.CellToPosCCC(target, Grid.SceneLayer.BuildingFront), fluid.mass, fluid.temperature, disease);
			}
			else
			{
				SimMessages.AddRemoveSubstance(target, fluid.element, CellEventLogger.Instance.ElementEmitted, fluid.mass, fluid.temperature, fluid.diseaseIdx, fluid.diseaseCount);
			}
		}

		/// <summary>A cell the fluid could be put in or pass through: open, in this world, not itself closing.</summary>
		private static bool IsOpen(int cell, byte world, Element element)
		{
			if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != world || Grid.Solid[cell] || closing.ContainsKey(cell))
			{
				return false;
			}
			return (Grid.Properties[cell] & (element.IsLiquid ? LIQUID_IMPERMEABLE : GAS_IMPERMEABLE)) == 0;
		}

		/// <summary>
		/// True if the fluid can simply be added to this open cell. A gas goes anywhere (into
		/// liquid it becomes a bubble); a liquid goes into its own kind, a gas or a vacuum, and
		/// into a different liquid only when there is nothing better.
		/// </summary>
		private static bool Accepts(int cell, Element element)
		{
			if (element.IsGas)
			{
				return true;
			}
			Element there = Grid.Element[cell];
			return !there.IsLiquid || there.id == element.id;
		}

		/// <summary>The nearest suitable tile reachable from the cell without passing through anything solid.</summary>
		private static int FindConnected(int origin, Element element)
		{
			byte world = Grid.WorldIdx[origin];
			int secondBest = Grid.InvalidCell;
			searchQueue.Clear();
			searched.Clear();
			searchQueue.Enqueue(origin);
			searched.Add(origin);
			while (searchQueue.Count > 0 && searched.Count < MAX_SEARCH)
			{
				int cell = searchQueue.Dequeue();
				for (int i = 0; i < 4; i++)
				{
					// Gases try upwards first, liquids downwards.
					int direction = element.IsGas ? i : 3 - i;
					int next = direction == 0 ? Grid.CellAbove(cell) : direction == 1 ? Grid.CellLeft(cell) : direction == 2 ? Grid.CellRight(cell) : Grid.CellBelow(cell);
					if (!IsOpen(next, world, element) || !searched.Add(next))
					{
						continue;
					}
					if (Accepts(next, element))
					{
						return next;
					}
					if (secondBest == Grid.InvalidCell)
					{
						secondBest = next;
					}
					searchQueue.Enqueue(next);
				}
			}
			return secondBest;
		}

		/// <summary>The nearest suitable tile in ever larger squares around the cell, ignoring walls.</summary>
		private static int FindThroughWalls(int origin, Element element)
		{
			byte world = Grid.WorldIdx[origin];
			Grid.CellToXY(origin, out int ox, out int oy);
			int secondBest = Grid.InvalidCell;
			for (int r = 1; r <= MAX_TELEPORT_RADIUS; r++)
			{
				for (int dy = -r; dy <= r; dy++)
				{
					int y = oy + dy;
					if (y < 0 || y >= Grid.HeightInCells)
					{
						continue;
					}
					// Only the edge of the square: the inside was covered by smaller ones.
					int step = (dy == -r || dy == r) ? 1 : 2 * r;
					for (int dx = -r; dx <= r; dx += step)
					{
						int x = ox + dx;
						if (x < 0 || x >= Grid.WidthInCells)
						{
							continue;
						}
						int cell = Grid.XYToCell(x, y);
						if (!IsOpen(cell, world, element))
						{
							continue;
						}
						if (Accepts(cell, element))
						{
							return cell;
						}
						if (secondBest == Grid.InvalidCell)
						{
							secondBest = cell;
						}
					}
				}
				if (secondBest != Grid.InvalidCell)
				{
					return secondBest;
				}
			}
			return Grid.InvalidCell;
		}
	}

	/// <summary>
	/// Doors, constructed tiles and the other solid-making buildings all go through this one
	/// call. If the cell holds a fluid, hand it to <see cref="DisplacedFluids"/> and replace the
	/// cell without the sim's own displacement.
	/// </summary>
	[HarmonyPatch(typeof(SimMessages), nameof(SimMessages.ReplaceAndDisplaceElement))]
	public static class SimMessages_ReplaceAndDisplaceElement_Patch
	{
		public static bool Prefix(int gameCell, SimHashes new_element, CellElementEvent ev, float mass, float temperature, byte disease_idx, int disease_count, int callbackIdx)
		{
			if (!DisplacedFluids.Capture(gameCell, new_element))
			{
				return true;
			}
			SimMessages.ReplaceElement(gameCell, new_element, ev, mass, temperature, disease_idx, disease_count, callbackIdx);
			return false;
		}
	}
}
