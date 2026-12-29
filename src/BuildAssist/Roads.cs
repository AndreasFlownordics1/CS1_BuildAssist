using System.Collections.Generic;

namespace CS1BuildAssist
{
    /// <summary>Reads what the sorting needs from the game's roads.</summary>
    public static class Roads
    {
        private static readonly Dictionary<NetInfo, RoadFacts> Known = new Dictionary<NetInfo, RoadFacts>();

        public static void Forget() { Known.Clear(); }

        public static RoadFacts Of(NetInfo road)
        {
            RoadFacts r;
            if (Known.TryGetValue(road, out r)) return r;
            r = new RoadFacts();
            r.Name = road.name;
            r.Category = road.category;
            r.Priority = road.m_UIPriority;
            r.Source = road.m_isCustomContent ? RoadSort.Workshop : road.m_requiredModderPack != 0 ? RoadSort.CreatorPack : RoadSort.Game;
            r.HalfWidth = road.m_halfWidth;
            if (road.m_lanes != null)
                foreach (NetInfo.Lane l in road.m_lanes) r.AddLane((int)l.m_laneType, (int)l.m_vehicleType, (int)l.m_vehicleCategoryPart1, (int)l.m_direction);
            RoadBaseAI ai = road.m_netAI as RoadBaseAI;
            r.Highway = ai != null && ai.m_highwayRules && !road.m_hasPedestrianLanes;
            r.Unpaved = !road.m_createPavement;
            r.Industry = (road.m_requiredExpansion & (SteamHelper.ExpansionBitMask.Industry | SteamHelper.ExpansionBitMask.Airport)) != 0;
            r.Pedestrian = r.Category == RoadSort.Pedestrian || (road.m_netAI != null && road.m_netAI.IsPedestrianZoneRoad());
            Known[road] = r;
            return r;
        }

        /// <summary>Which snapping a thing uses.</summary>
        public static Kind KindOf(NetInfo net)
        {
            NetAI ai = net.m_netAI;
            if (ai is RoadBaseAI || ai is TrainTrackBaseAI || ai is MetroTrackBaseAI) return Kind.Road;
            if (ai is PedestrianPathAI || ai is PedestrianWayAI || ai is PedestrianBridgeAI || ai is PedestrianTunnelAI) return Kind.Path;
            return ai is DecorationWallAI ? Kind.Fence : Kind.Other;
        }
    }
}
