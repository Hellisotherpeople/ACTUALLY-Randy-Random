using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace RandyActual
{
    // Reuses vanilla eligibility and parameter generation, replacing only scheduling
    // for the supported autonomous storyteller components.
    public class RandyActualTiming : StorytellerComp
    {
        private static readonly Func<double> RandomValue = () => Rand.Value;
        public static bool Supports(StorytellerComp comp)
        {
            // A mod's override can carry additional behavior that cannot be inferred
            // from its property class. Leave those implementations intact.
            if (comp.GetType().Assembly != typeof(StorytellerComp).Assembly) return false;
            return comp is StorytellerComp_RandomMain || comp is StorytellerComp_OnOffCycle ||
                comp is StorytellerComp_CategoryMTB || comp is StorytellerComp_Disease ||
                comp is StorytellerComp_FactionInteraction || comp is StorytellerComp_CategoryIndividualMTBByBiome ||
                comp is StorytellerComp_ThreatsGenerator;
        }

        public static IEnumerable<FiringIncident> Schedule(StorytellerComp source, List<IIncidentTarget> targets)
        {
            RandyActualSettings s = RandyActualMod.Settings;
            if (!s.removeInitialDelays && GenDate.DaysPassedSinceSettleFloat <= source.props.minDaysPassed) yield break;
            var selector = new RandyActualTiming { props = source.props };
            foreach (IIncidentTarget target in targets)
            {
                if (!TargetAllowed(source.props, target)) continue;
                foreach (FiringIncident fi in s.randomTiming && Supports(source) ? selector.ForTarget(source, target) : source.MakeIntervalIncidents(target))
                {
                    if (!Find.Storyteller.difficulty.allowBigThreats && fi.def.category == IncidentCategoryDefOf.ThreatBig) continue;
                    if (!s.removeRefireCooldowns && ModsConfig.AnomalyActive &&
                        Find.TickManager.TicksGame - Find.Anomaly.metalHellClosedTick < 300000 &&
                        fi.def.category == IncidentCategoryDefOf.ThreatBig) continue;
                    if (s.logRolls) Log.Message($"[ACTUALLY Randy Random] scheduled {fi.def.defName} on {target}");
                    yield return fi;
                }
            }
        }

        public static bool TargetAllowed(StorytellerCompProperties props, IIncidentTarget target)
        {
            var tags = target.IncidentTargetTags().ToList();
            return (props.allowedTargetTags.NullOrEmpty() || tags.Any(props.allowedTargetTags.Contains)) &&
                (props.disallowedTargetTags.NullOrEmpty() || !tags.Any(props.disallowedTargetTags.Contains));
        }

        public static int Count(float eventsPerDay, float streamRate)
        {
            float scale = RandyActualCore.FiniteClamp(RandyActualMod.Settings.eventRate, 0, 10, 1) *
                RandyActualCore.FiniteClamp(streamRate, 0, 10, 1);
            return RandomMath.EventCount(eventsPerDay * scale / Storyteller.IntervalsPerDay, RandomValue);
        }

        private FiringIncident Select(StorytellerComp source, IIncidentTarget target,
            IncidentCategoryDef category, IncidentDef specific = null, IEnumerable<IncidentDef> pool = null,
            Func<IncidentDef, float> poolWeight = null)
        {
            if (category == null) return null;
            IncidentParms parms = source.GenerateParms(category, target);
            if (specific != null)
                return RandyActualMod.Settings.IncidentMultiplier(specific) > 0 && specific.Worker.CanFireNow(parms)
                    ? new FiringIncident(specific, source, parms) : null;
            IncidentDef selected;
            var usable = pool == null ? UsableIncidentsInCategory(category, parms) :
                pool.Where(d => d.Worker.CanFireNow(parms));
            if (poolWeight != null)
            {
                // Diseases and biome-scheduled travel events intentionally have
                // baseChance=0; their activation weight lives in the biome table.
                var s = RandyActualMod.Settings;
                selected = usable.RandomElementByWeightWithFallback(d =>
                    (s.flattenIncidentWeights ? 1 : poolWeight(d)) * s.IncidentMultiplier(d));
                return selected == null ? null : new FiringIncident(selected, source, parms);
            }
            return TrySelectRandomIncident(usable, out selected, target) ? new FiringIncident(selected, source, parms) : null;
        }

        private IEnumerable<FiringIncident> ForTarget(StorytellerComp source, IIncidentTarget target)
        {
            RandyActualSettings s = RandyActualMod.Settings;
            if (props is StorytellerCompProperties_RandomMain main)
            {
                int count = Count(main.mtbDays > 0 ? 1 / main.mtbDays : 0, s.mainRate);
                for (int i = 0; i < count; i++)
                {
                    var categories = main.categoryWeights.Where(c => c.weight > 0).ToList();
                    while (categories.Count > 0)
                    {
                        var entry = categories.RandomElementByWeight(c => s.flattenCategoryWeights ? 1 : c.weight);
                        categories.Remove(entry);
                        FiringIncident fi = Select(source, target, entry.category);
                        if (fi == null) continue;
                        yield return fi;
                        break;
                    }
                }
                yield break;
            }
            if (props is StorytellerCompProperties_OnOffCycle cycle)
            {
                float period = cycle.onDays + cycle.offDays;
                float rate = source is StorytellerComp_RandomQuest ? s.questRate : s.mainRate;
                int count = Count(period > 0 ? cycle.numIncidentsRange.Average / period : 0, rate);
                for (int i = 0; i < count; i++)
                {
                    var fi = Select(source, target, cycle.IncidentCategory, cycle.incident);
                    if (fi != null) yield return fi;
                }
                yield break;
            }
            if (props is StorytellerCompProperties_CategoryMTB mtb)
            {
                int count = Count(mtb.mtbDays > 0 ? 1 / mtb.mtbDays : 0, target is World ? s.worldRate : s.mainRate);
                for (int i = 0; i < count; i++)
                {
                    var fi = Select(source, target, mtb.category);
                    if (fi != null) yield return fi;
                }
                yield break;
            }
            if (props is StorytellerCompProperties_Disease disease)
            {
                if (target is World || !DebugSettings.enableRandomDiseases || Find.Storyteller.difficulty.diseaseIntervalFactor >= 100) yield break;
                BiomeDef biome = (target as Map)?.Biome ?? (target.Tile.Valid ? Find.WorldGrid[target.Tile].PrimaryBiome : null);
                if (biome == null) yield break;
                float mtbDays = biome.diseaseMtbDays * Find.Storyteller.difficulty.diseaseIntervalFactor * (target is Caravan ? 4 : 1);
                int count = Count(mtbDays > 0 ? 1 / mtbDays : 0, s.diseaseRate);
                for (int i = 0; i < count; i++)
                {
                    // A biome commonality of zero is an eligibility exclusion.
                    var pool = DefDatabase<IncidentDef>.AllDefsListForReading.Where(d => d.category == disease.category && biome.CommonalityOfDisease(d) > 0);
                    var fi = Select(source, target, disease.category, pool: pool, poolWeight: d => biome.CommonalityOfDisease(d));
                    if (fi != null) yield return fi;
                }
                yield break;
            }
            if (props is StorytellerCompProperties_FactionInteraction faction)
            {
                Map map = target as Map;
                if (faction.minDanger != StoryDanger.None && (map == null || map.dangerWatcher.DangerRating < faction.minDanger)) yield break;
                if (faction.minWealth > 0 && (map == null || map.wealthWatcher.WealthTotal < faction.minWealth)) yield break;
                float allies = StorytellerUtility.AllyIncidentFraction(faction.fullAlliesOnly);
                int count = Count(faction.baseIncidentsPerYear * allies / 60, s.allyRate);
                for (int i = 0; i < count; i++)
                {
                    var fi = Select(source, target, faction.incident.category, faction.incident);
                    if (fi != null) yield return fi;
                }
                yield break;
            }
            if (props is StorytellerCompProperties_CategoryIndividualMTBByBiome travel)
            {
                if (target is World || !target.Tile.Valid) yield break;
                BiomeDef biome = Find.WorldGrid[target.Tile].PrimaryBiome;
                var pool = DefDatabase<IncidentDef>.AllDefsListForReading.Where(d => d.category == travel.category &&
                    d.mtbDaysByBiome != null && d.mtbDaysByBiome.Any(b => b.biome == biome && b.mtbDays > 0)).ToList();
                float rate = pool.Sum(d => 1 / d.mtbDaysByBiome.First(b => b.biome == biome && b.mtbDays > 0).mtbDays);
                int count = Count(rate, s.caravanRate);
                for (int i = 0; i < count; i++)
                {
                    var fi = Select(source, target, travel.category, pool: pool,
                        poolWeight: d => 1 / d.mtbDaysByBiome.First(b => b.biome == biome && b.mtbDays > 0).mtbDays);
                    if (fi != null) yield return fi;
                }
                yield break;
            }
            if (props is StorytellerCompProperties_ThreatsGenerator threats)
            {
                var p = threats.parms;
                float period = p.onDays + p.offDays;
                int count = Count(period > 0 ? p.numIncidentsRange.Average / period : 0, s.beaconRate);
                var pool = new List<IncidentDef>();
                if ((p.allowedThreats & AllowedThreatsGeneratorThreats.Raids) != 0) pool.Add(IncidentDefOf.RaidEnemy);
                if ((p.allowedThreats & AllowedThreatsGeneratorThreats.MechClusters) != 0 && ModsConfig.RoyaltyActive) pool.Add(IncidentDefOf.MechCluster);
                for (int i = 0; i < count; i++)
                {
                    var fi = Select(source, target, IncidentCategoryDefOf.ThreatBig, pool: pool);
                    if (fi != null) { fi.parms.faction = p.faction; yield return fi; }
                }
            }
        }
    }
}
