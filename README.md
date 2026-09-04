# ACTUALLY Randy Random

A RimWorld 1.6 storyteller. It selects the size of each threat at random. It does not read
colony wealth, the day count, or the colonist count.

## The problem

`StorytellerUtility.DefaultThreatPointsNow` scales threat points by colony wealth:

```
PointsPerWealthCurve             0 -> 0     400k -> 2400    1M -> 4200
PointsPerColonistByWealthCurve   0 -> 15    400k -> 140     1M -> 200
```

The second curve is the important one. Wealth scales the value of each colonist also. The
game then multiplies the result by adaptation, by `difficulty.threatScale`, and by
`storyteller.pointsFactorFromDaysPassed`. The game clamps the result to
`[GlobalPointsMin(), 10000]`.

`Difficulty.fixedWealthMode` does not remove wealth scaling. It replaces real wealth with a
value that comes from the day count, then uses the same curves:

```
FixedWealthModeMapWealthFromTimeCurve
      0 days  to      10000
    180 days  to     180000
    720 days  to    1000000
   1800 days  to    2500000
```

## What this mod does

A postfix on `DefaultThreatPointsNow` replaces the return value with a new log-uniform
value in the range `[35, 10000]`. These two limits are the values of
`GlobalPointsMinRangeFloor` and `GlobalPointsMax` in the game code.

The postfix replaces the return value. It does not change the inputs. Therefore it removes
every upstream term at the same time. This includes both wealth curves, the mech, subhuman
and animal wealth curves, `TotalThreatPointsFactor` from adaptation,
`difficulty.threatScale`, and `pointsFactorFromDaysPassed`.

Result of 400000 samples:

| band      | range      | share |
|-----------|------------|-------|
| very low  | 35-100     | 18.7% |
| low       | 100-300    | 19.4% |
| medium    | 300-1000   | 21.2% |
| high      | 1000-3000  | 19.4% |
| very high | 3000-10000 | 21.3% |

The median is 590 points. The mean is 1763 points. A uniform distribution over the same
range gives a median of 5035 points, which makes a very large raid the normal event.
Therefore the default is log-uniform.

## Difficulty settings

Only the settings that control threat size have no effect. All other settings work.

These settings have no effect:

| setting | reason |
|---------|--------|
| Threat scale (threat size) | used only inside `DefaultThreatPointsNow` line 188 |
| Adaptation effect factor | used only inside `DefaultThreatPointsNow` line 187 |
| Fixed wealth mode, time factor | changes `PlayerWealthForStoryteller`, which the mod bypasses |
| Minimum threat points ceiling | used only by `GlobalPointsMin()` inside the clamp |

These settings keep their full effect:

| setting | usage site |
|---------|-----------|
| Allow big threats | `IncidentWorker.CanFireNow` rejects the `ThreatBig` category |
| Per-incident conditions | `difficulty.AllowedBy(def.disabledWhen)` |
| Anomaly threat fractions | `GameComponent_Anomaly`, then `Storyteller.AnomalyIncidentChanceNow` |
| Threat count | `ThreatsGenerator` uses `ThreatScaleToCountFactorCurve(threatScale)` |
| Quest rewards, raid loot | `EffectiveQuestRewardValueFactor`, `EffectiveRaidLootPointsFactor` |
| Economy, health, mood | not related to threat points |

Note that `threatScale` still divides rewards. The game calculates
`EffectiveQuestRewardValueFactor` as `1 / clamp(threatScale, 0.3, 10) * questRewardValueFactor`.
A high threat scale gives smaller rewards and no larger threats. Keep it at 100 percent.

The random point value also controls which incidents can start. `IncidentWorker.CanFireNow`
rejects an incident when `points < def.minThreatPoints` or `points > def.maxThreatPoints`.
Therefore each roll selects the size and the set of permitted incidents together.

## Support for other mods

The mod patches base class methods:

- `StorytellerComp.IncidentChanceFinal` is protected and not virtual. Every comp calls this
  one method. One patch makes incident weighting flat for all of them. A result of zero
  stays at zero, so disabled incidents stay disabled.
- `StorytellerComp.GenerateParms` is virtual. The mod walks `GenTypes.AllSubclasses` at
  start and patches each override. This catches comps that build `IncidentParms` without a
  call to `DefaultParmsNow`.
- The incident list comes from `DefDatabase<IncidentDef>`. Modded incidents are in the flat
  list.

## A note on the patching style

This mod has no `[HarmonyPatch]` attributes. All patching is manual.

RimWorld scans every type in every mod assembly with `GenTypes.AllTypesWithAttribute`, which
calls `Attribute.IsDefined`. When `0Harmony` is absent, a `[HarmonyPatch]` attribute raises
`TypeLoadException` inside that parallel scan. RimWorld treats this as a fatal play data
error and resets the mod list of the player to Core and the DLCs. Harmony types stay out of
the attribute surface to prevent this.

## Build

Install the .NET SDK. The reference assemblies are not in this repository. Set the
`HintPath` values in `Source/RandyActual.csproj` to your own RimWorld install:

```
<RimWorld>/RimWorldWin64_Data/Managed/Assembly-CSharp.dll
<RimWorld>/RimWorldWin64_Data/Managed/UnityEngine*.dll
<Harmony mod>/Current/Assemblies/0Harmony.dll
```

Harmony for RimWorld 1.6 has AssemblyVersion 2.4.1.0.

```
dotnet build Source/RandyActual.csproj -c Release -o 1.6/Assemblies
```

## Art

The portrait at `Textures/UI/HeroArt/Storytellers/RandyActual.png` is a modified version of
the Randy Random art from Ludeon Studios.

## Author

Hellisotherpeople

https://github.com/Hellisotherpeople/ACTUALLY-Randy-Random

## License

The code license is MIT. See LICENSE. Ludeon Studios keeps ownership of the derived art.
