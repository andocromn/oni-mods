using System.Collections.Generic;
using UnityEngine;

namespace FlexibleSodaFountain
{
	/// <summary>
	/// Owns the fountain's extra gas port and switches each ingredient between piped and
	/// hand-delivered supply: whenever a pipe is attached to an input, deliveries of that
	/// ingredient stop; whenever it is not, duplicants bring it by hand.
	/// </summary>
	public class SodaFountainPiping : KMonoBehaviour, ISecondaryInput
	{
		private static readonly Tag WaterTag = SimHashes.Water.CreateTag();
		private static readonly Tag CO2Tag = SimHashes.CarbonDioxide.CreateTag();

		private int waterCell = Grid.InvalidCell;
		private int co2Cell = Grid.InvalidCell;
		private FlowUtilityNetwork.NetworkItem co2NetworkItem;
		private ManualDeliveryKG waterDelivery;
		private ManualDeliveryKG co2Delivery;
		private RequireInputs requireInputs;
		private int connectionChangedHandle = -1;
		private ConduitConsumer[] consumers = new ConduitConsumer[0];

		/// <summary>Every soda fountain's pipe consumers, for <see cref="ConduitConsumer_Consume_Patch"/>.</summary>
		public static readonly HashSet<ConduitConsumer> Consumers = new HashSet<ConduitConsumer>();

		public bool HasSecondaryConduitType(ConduitType type)
		{
			return type == Ports.CO2Input.conduitType;
		}

		public CellOffset GetSecondaryConduitOffset(ConduitType type)
		{
			return type == Ports.CO2Input.conduitType ? Ports.CO2Input.offset : CellOffset.none;
		}

		protected override void OnSpawn()
		{
			base.OnSpawn();

			Building building = GetComponent<Building>();
			waterCell = building.GetUtilityInputCell();
			co2Cell = Grid.OffsetCell(Grid.PosToCell(transform.GetPosition()), building.GetRotatedOffset(Ports.CO2Input.offset));

			// Register the port as a sink so gas in the pipe network actually flows towards it.
			co2NetworkItem = new FlowUtilityNetwork.NetworkItem(Ports.CO2Input.conduitType, Endpoint.Sink, co2Cell, gameObject);
			Conduit.GetNetworkManager(Ports.CO2Input.conduitType).AddToNetworks(co2Cell, co2NetworkItem, true);

			consumers = GetComponents<ConduitConsumer>();
			foreach (ConduitConsumer consumer in consumers)
			{
				Consumers.Add(consumer);
			}

			foreach (ManualDeliveryKG delivery in GetComponents<ManualDeliveryKG>())
			{
				if (delivery.RequestedItemTag == WaterTag)
				{
					waterDelivery = delivery;
				}
				else if (delivery.RequestedItemTag == CO2Tag)
				{
					co2Delivery = delivery;
				}
			}

			requireInputs = GetComponent<RequireInputs>();
			if (requireInputs != null)
			{
				// Vanilla shuts the fountain down while its water pipe is momentarily empty, even
				// with water still in the tank. The fountain already checks its stored water
				// before serving, so let it run on what it has.
				requireInputs.requireConduitHasMass = false;
			}

			// Both pipe consumers raise this when a pipe is built or removed on their port.
			connectionChangedHandle = Subscribe((int)GameHashes.ConduitConnectionChanged, _ => Refresh());
			Refresh();
		}

		protected override void OnCleanUp()
		{
			if (connectionChangedHandle != -1)
			{
				Unsubscribe(connectionChangedHandle);
			}
			if (co2NetworkItem != null)
			{
				Conduit.GetNetworkManager(Ports.CO2Input.conduitType).RemoveFromNetworks(co2Cell, co2NetworkItem, true);
			}
			foreach (ConduitConsumer consumer in consumers)
			{
				Consumers.Remove(consumer);
			}
			base.OnCleanUp();
		}

		private void Refresh()
		{
			bool waterPiped = HasConduit(waterCell, ObjectLayer.LiquidConduit);
			bool co2Piped = HasConduit(co2Cell, ObjectLayer.GasConduit);

			if (requireInputs != null)
			{
				// Without a water pipe the fountain must not sit there demanding one.
				requireInputs.SetRequirements(requireInputs.RequiresPower, waterPiped);
			}
			if (waterDelivery != null)
			{
				waterDelivery.Pause(waterPiped, "Water is piped in");
			}
			if (co2Delivery != null)
			{
				co2Delivery.Pause(co2Piped, "Carbon dioxide is piped in");
			}
		}

		private static bool HasConduit(int cell, ObjectLayer layer)
		{
			return Grid.IsValidCell(cell) && Grid.Objects[cell, (int)layer] != null;
		}
	}
}
