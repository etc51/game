using System;
using System.Collections.Generic;

namespace SovereignVector.Orbital
{
    // Все стартовые наборы и коэффициенты ниже — GAME, а не описание реальных парков.
    public static class OrbitalRules
    {
        public const string RulesetVersion = "orbital-frontier-pure-csharp-1.0.0";
        public const string AsteroidId = "SV-26A";
        public static readonly int[] MoonWindows = { 6, 10, 14, 18, 22 };
        public static readonly string[] LayerIds = { "leo", "meo", "heo", "geo", "cislunar", "sel2", "deep_space", "ground", "atmosphere" };
        public static readonly string[] ResearchIds = { "propulsion", "reliability", "autonomy", "science_instruments", "environmental_protection" };

        private static readonly OrbitalActionDefinition[] Catalog =
        {
            Definition("develop_program", "space", 1, 4, false, "+12 RP разработки лунной программы."),
            Definition("research_track", "space", 1, 3, true, "+12 RP выбранного направления."),
            Definition("independent_test", "space", 1, 4, false, "+1 независимое испытание, максимум три."),
            Definition("produce_launch_vehicle", "space", 1, 5, false, "+50% производства носителя."),
            Definition("launch_mission", "launch", 1, 12, false, "Лунный запуск в месяцы 6/10/14/18/22."),
            Definition("intelligence_analysis", "intelligence", 1, 2, false, "+0,15 базовой разведки, максимум 0,85."),
            Definition("diplomatic_channel", "diplomacy", 1, 2, false, "Снижает напряжение на 6–12 пунктов."),
            Definition("emergency_funding", "anti_softlock", 0, 0, false, "Раз за акт: +12 CU с политической ценой."),
            Definition("survey_layer", "tracking", 1, 2, true, "Бонус слежения выбранного слоя на этот тик."),
            Definition("uav_reconnaissance", "atmosphere", 1, 1, true, "Два тика абстрактного наблюдения театра; без вооружения."),
            Definition("build_space_asset", "production", 1, 5, true, "Гражданский аппарат ready со следующего тика; Option задаёт слой."),
            Definition("launch_space_asset", "launch", 1, 6, true, "Вывод ready-аппарата в чётный месяц."),
            Definition("maintain_asset", "operations", 1, 4, true, "+0,15 readiness и +0,25 integrity."),
            Definition("dispose_asset", "sustainability", 1, 2, true, "Утилизация своего актива и освобождение слота."),
            Definition("debris_remediation", "sustainability", 1, 6, true, "−8 мусора; −12 при мандате safety."),
            Definition("coordinate_catalog", "coordination", 1, 3, false, "+0,15 coordination и +0,08 tracking земных слоёв."),
            Definition("open_catalog", "anti_softlock", 0, 0, false, "Раз за акт: бесплатные +0,10 tracking/coordination."),
            Definition("set_agency_mandate", "agency", 1, 3, true, "science, safety или operations на четыре тика."),
            Definition("request_observatory_time", "science", 1, 2, true, "Hubble, JWST или своя наземная обсерватория; наука буферизуется."),
            Definition("build_ground_observatory", "ground", 1, 6, false, "Новая площадка; Option = tracking или astronomy."),
            Definition("plan_rover_task", "surface_science", 1, 1, false, "Двухтиковая задача ровера; TargetId необязателен, Option задаёт задачу."),
            Definition("survey_asteroids", "small_body_science", 1, 2, false, "Прогресс detection вымышленного SV-26A."),
            Definition("characterize_asteroid", "small_body_science", 1, 2, false, "Прогресс tracking вымышленного SV-26A."),
            Definition("decide_asteroid", "planetary_coordination", 0, 0, false, "Option = coordinate (2 CU) или decline (0 CU, безопасный отказ)."),
            Definition("counterspace_posture", "abstract_strategic_signal", 1, 4, false, "Неразрушающий сигнал без цели и мусора."),
            Definition("destructive_counterspace", "abstract_counterspace", 1, 8, true, "Только абстрактный слой военной поддержки противника; мандат и напряжение 60–79."),
            Definition("pass", "anti_softlock", 0, 0, false, "Всегда легальный пустой план; AdvanceMonth также работает без команд.")
        };

        public static OrbitalActionDefinition GetDefinition(string actionId)
        {
            for (int i = 0; i < Catalog.Length; i++)
                if (string.Equals(Catalog[i].ActionId, actionId, StringComparison.OrdinalIgnoreCase)) return Catalog[i];
            return null;
        }

        public static List<OrbitalActionDefinition> CopyCatalog()
        {
            List<OrbitalActionDefinition> copy = new List<OrbitalActionDefinition>(Catalog.Length);
            for (int i = 0; i < Catalog.Length; i++) copy.Add(CopyDefinition(Catalog[i]));
            return copy;
        }

        public static OrbitalActionDefinition CopyDefinition(OrbitalActionDefinition source)
        {
            return new OrbitalActionDefinition
            {
                ActionId = source.ActionId, Category = source.Category, Description = source.Description,
                DirectiveCost = source.DirectiveCost, CuCost = source.CuCost, RequiresTarget = source.RequiresTarget
            };
        }

        public static double ActionCost(OrbitalFactionState faction, string actionId, string option)
        {
            if (faction != null && faction.Agency.ActiveMandate == "operations" && faction.Agency.MandateTicksRemaining > 0 &&
                (actionId == "maintain_asset" || actionId == "dispose_asset"))
                return Math.Max(1, GetDefinition(actionId).CuCost - 1);
            if (actionId == "decide_asteroid" && option == "coordinate") return 2;
            OrbitalActionDefinition definition = GetDefinition(actionId);
            return definition == null ? 0 : definition.CuCost;
        }

        public static List<OrbitalLayerState> CreateLayers()
        {
            return new List<OrbitalLayerState>
            {
                Layer("leo", 6, 0, true, true, 24, 55, 0.60, 0.40, 0.40),
                Layer("meo", 4, 0, true, true, 6, 25, 0.55, 0.40, 0.05),
                Layer("heo", 2, 0, true, true, 5, 12, 0.45, 0.40, 0.10),
                Layer("geo", 3, 0, true, true, 4, 20, 0.55, 0.40, 0.05),
                Layer("cislunar", 2, 0, true, true, 0, 5, 0.40, 0.40, 0.05),
                Layer("sel2", 0, 1, true, false, 0, 0, 0.95, 1, 0),
                Layer("deep_space", 2, 0, false, false, 0, 0, 0.95, 1, 0),
                Layer("ground", 4, 0, false, false, 0, 0, 0.95, 1, 0),
                Layer("atmosphere", 2, 0, false, false, 0, 0, 0.95, 1, 0)
            };
        }

        public static OrbitalFactionState CreateFaction(string id)
        {
            OrbitalFactionState faction = new OrbitalFactionState { Id = id };
            for (int i = 0; i < ResearchIds.Length; i++)
                faction.ResearchTracks.Add(new OrbitalResearchState { Id = ResearchIds[i], Rp = ResearchIds[i] == "autonomy" ? 20 : 0 });
            faction.Rovers.Add(new OrbitalRoverState
            {
                Id = id.ToLowerInvariant() + "_lunar_rover", OwnerId = id,
                ProgramId = id.ToLowerInvariant() + "_moon", Status = "not_deployed"
            });
            return faction;
        }

        public static void AddStartingAssets(OrbitalState state, string factionId)
        {
            string p = factionId.ToLowerInvariant();
            AddAsset(state, factionId, p + "_leo_observation_1", "earth_observation", "leo", 0.85, 0.35, 0.30, true, false);
            AddAsset(state, factionId, p + "_leo_observation_2", "earth_observation", "leo", 0.85, 0.35, 0.30, true, false);
            AddAsset(state, factionId, p + "_geo_communications_1", "communications", "geo", 0.85, 0.40, 0.65, true, false);
            AddAsset(state, factionId, p + "_meo_navigation_1", "navigation", "meo", 0.80, 0.40, 0.25, true, false);
            AddAsset(state, factionId, p + "_meo_navigation_2", "navigation", "meo", 0.80, 0.40, 0.25, true, false);
            AddAsset(state, factionId, p + "_meo_navigation_3", "navigation", "meo", 0.80, 0.40, 0.25, true, false);
            AddAsset(state, factionId, p + "_ground_observatory_1", "ground_observatory", "ground", 1, 0.20, 0.25, false, true);
            AddAsset(state, factionId, p + "_ground_tracking_1", "tracking_station", "ground", 1, 0.20, 0.30, false, false);
            AddAsset(state, factionId, p + "_uav_wing_1", "uav_wing", "atmosphere", 0.70, 0.50, 0.15, false, false);
            AddAsset(state, factionId, p + "_uav_wing_2", "uav_wing", "atmosphere", 0.70, 0.50, 0.15, false, false);
            OrbitalAssetState capability = new OrbitalAssetState
            {
                Id = p + "_counterspace_1", OwnerId = factionId, ClassId = "counterspace_capability",
                Status = "active", Readiness = 0.35, Integrity = 1, UsesNationalSlot = false
            };
            state.Assets.Add(capability);
        }

        public static void AddNeutralScience(OrbitalState state)
        {
            state.Assets.Add(new OrbitalAssetState
            {
                Id = "hubble", OwnerId = "international", ClassId = "science_telescope", LayerId = "leo",
                SlotId = "international:hubble", Status = "active", Readiness = 1, Integrity = 1,
                ServiceOutput = 0.25, UsesNationalSlot = false, ProtectedScienceAsset = true
            });
            state.Assets.Add(new OrbitalAssetState
            {
                Id = "jwst", OwnerId = "international", ClassId = "science_telescope", LayerId = "sel2",
                SlotId = "international:jwst", Status = "active", Readiness = 1, Integrity = 1,
                ServiceOutput = 0.25, UsesNationalSlot = false, ProtectedScienceAsset = true
            });
        }

        public static OrbitalAssetState CreateBuiltAsset(string id, string ownerId, string classId, string layerId, int availableTick)
        {
            return new OrbitalAssetState
            {
                Id = id, OwnerId = ownerId, ClassId = classId, LayerId = layerId, Status = "ready",
                Readiness = 0.8, Integrity = 1, Autonomy = 0.35, AvailableTick = availableTick,
                ServiceOutput = BaseServiceOutput(classId, layerId), ProtectedScienceAsset = classId == "science_telescope",
                IsMilitarySupport = false, AsteroidProgressMultiplier = 1
            };
        }

        public static bool IsAllowedBuild(string classId, string layerId)
        {
            switch (classId)
            {
                case "earth_observation": return layerId == "leo" || layerId == "heo";
                case "communications": return layerId == "leo" || layerId == "heo" || layerId == "geo" || layerId == "cislunar";
                case "navigation": return layerId == "meo";
                case "weather_economic": return layerId == "leo" || layerId == "geo";
                case "science_telescope": return layerId == "leo";
                case "tracking": return layerId == "leo" || layerId == "heo" || layerId == "geo" || layerId == "cislunar";
                case "servicer": return layerId == "leo" || layerId == "meo" || layerId == "heo" || layerId == "geo" || layerId == "cislunar";
                default: return false;
            }
        }

        public static bool IsMoonWindow(int month)
        {
            for (int i = 0; i < MoonWindows.Length; i++) if (MoonWindows[i] == month) return true;
            return false;
        }

        public static int NextMoonWindow(int month)
        {
            for (int i = 0; i < MoonWindows.Length; i++) if (MoonWindows[i] > month) return MoonWindows[i];
            return 0;
        }

        public static int ResearchLevel(OrbitalFactionState faction, string id)
        {
            OrbitalResearchState track = faction.GetResearch(id);
            double rp = track == null ? 0 : track.Rp;
            if (rp >= 110) return 4;
            if (rp >= 75) return 3;
            if (rp >= 45) return 2;
            if (rp >= 20) return 1;
            return 0;
        }

        public static double LaunchProbability(OrbitalFactionState faction)
        {
            return Clamp(0.82 + 0.035 * ResearchLevel(faction, "reliability") + 0.025 * faction.Moon.Tests - 0.025 - 0.08 * faction.Moon.Rush, 0.10, 0.98);
        }

        public static double TransitProbability(OrbitalFactionState faction)
        {
            return Clamp(0.92 - 0.035 + 0.025 * ResearchLevel(faction, "autonomy") + 0.015 * faction.Moon.Heritage, 0.10, 0.98);
        }

        public static double ArrivalProbability(OrbitalFactionState faction)
        {
            return Clamp(0.68 + 0.045 * ResearchLevel(faction, "reliability") + 0.04 * faction.Moon.Tests - 0.045 +
                0.02 * ResearchLevel(faction, "environmental_protection") + 0.02 * faction.Moon.Heritage - 0.10 * faction.Moon.Rush, 0.05, 0.97);
        }

        public static double Risk(OrbitalLayerState layer)
        {
            if (!layer.DebrisModel) return 0;
            return Clamp(0.02 + 0.006 * layer.DebrisLoad + 0.004 * layer.Congestion - 0.20 * layer.Tracking - 0.12 * layer.Coordination, 0, 0.95);
        }

        public static double Access(double risk)
        {
            return Clamp(1 - Math.Max(0, risk - 0.25) / 0.65 * 0.65, 0.15, 1);
        }

        public static string RiskStatus(double risk, bool closed)
        {
            if (closed) return "closed";
            if (risk < 0.25) return "calm";
            if (risk < 0.50) return "loaded";
            if (risk < 0.75) return "dangerous";
            return "critical";
        }

        public static double Clamp(double value, double min, double max)
        {
            if (double.IsNaN(value)) return min;
            if (double.IsPositiveInfinity(value)) return max;
            if (double.IsNegativeInfinity(value)) return min;
            return value < min ? min : (value > max ? max : value);
        }

        public static int ClampInt(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        private static OrbitalActionDefinition Definition(string id, string category, int directives, double cost, bool target, string description)
        {
            return new OrbitalActionDefinition
            {
                ActionId = id, Category = category, DirectiveCost = directives, CuCost = cost,
                RequiresTarget = target, Description = description
            };
        }

        private static OrbitalLayerState Layer(string id, int capacity, int neutral, bool orbital, bool debris,
            double load, double congestion, double tracking, double coordination, double decay)
        {
            OrbitalLayerState layer = new OrbitalLayerState
            {
                Id = id, CapacityPerFaction = capacity, NeutralCapacity = neutral, UsesOrbitalSlot = orbital,
                DebrisModel = debris, DebrisLoad = load, Congestion = congestion, Tracking = tracking,
                Coordination = coordination, NaturalDebrisDecay = decay
            };
            layer.KesslerRisk = Risk(layer);
            layer.Access = Access(layer.KesslerRisk);
            layer.Status = RiskStatus(layer.KesslerRisk, false);
            return layer;
        }

        private static void AddAsset(OrbitalState state, string owner, string id, string classId, string layerId,
            double readiness, double autonomy, double output, bool militarySupport, bool protectedScience)
        {
            OrbitalAssetState asset = new OrbitalAssetState
            {
                Id = id, OwnerId = owner, ClassId = classId, LayerId = layerId, Status = "active",
                Readiness = readiness, Autonomy = autonomy, Integrity = 1, ServiceOutput = output,
                IsMilitarySupport = militarySupport, ProtectedScienceAsset = protectedScience
            };
            int slot = 0;
            for (int i = 0; i < state.Assets.Count; i++)
                if (state.Assets[i].OwnerId == owner && state.Assets[i].LayerId == layerId && state.Assets[i].UsesNationalSlot) slot++;
            asset.SlotId = owner.ToLowerInvariant() + ":" + layerId + ":" + slot;
            state.Assets.Add(asset);
        }

        private static double BaseServiceOutput(string classId, string layerId)
        {
            switch (classId)
            {
                case "communications": return layerId == "geo" ? 0.65 : (layerId == "cislunar" ? 0.55 : (layerId == "heo" ? 0.30 : 0.25));
                case "earth_observation": return 0.30;
                case "navigation": return 0.25;
                case "weather_economic": return 0.25;
                case "science_telescope": return 0.25;
                case "tracking": return 0.30;
                case "servicer": return 0.20;
                default: return 0;
            }
        }
    }
}
