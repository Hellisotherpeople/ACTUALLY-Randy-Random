# ACTUALLY Randy Random

**Updated — now with more Randy!** RimWorld 1.6 storyteller with independent random threat sizes, rewards, beneficial event quantities and event arrival times.

![Updated — now with more Randy!](About/Preview.png)

Open **Options → Mod settings → ACTUALLY Randy Random**. Settings take effect for future events without a restart. The default scope is this storyteller; “Apply to every storyteller” extends the enabled features to others.

## Sizes and rewards

**Biome, seasonal, temperature and worker eligibility restrictions remain in effect. Randomness operates within eligible events.**

Each row has its own switch, minimum, maximum, distribution, and tier count. Disabling a row preserves the original calculation for that feature. Equal bounds produce a fixed value.

| Feature | Default range | Meaning |
|---|---:|---|
| Threat size | 35–10000 points | Ignores wealth, population, elapsed time, adaptation and threat difficulty |
| Quest rewards | 250–30000 silver | A separate budget, independent of threat size |
| Raid loot | 35–10000 points | A separate roll before the faction's loot-value curve |
| Cargo pods | 35–10000 silver | Replaces the vanilla 150–600 budget and seven-stack cap |
| Farm animal and thrumbo groups | 1–30 animals | Rounded to a whole number; configurable up to 200 |
| Ship chunks | 1–20 chunks | Configurable up to 100 |
| Temporary incident conditions | 0.1–15 days | Both helpful and harmful conditions; excludes permanent and scripted quest conditions |

Log-uniform is the default: each order of magnitude has equal probability. Uniform gives every value equal probability, making large results more common. Tiered selects a logarithmic band uniformly and then a value uniformly within it. All ranges use independent draws. Quest reward alternatives share one budget, including generation retries.

Rewards are budgets, so available items, item prices and stack limits affect actual totals. Cargo uses the game's resource-pod item pool, with a 4096-stack safeguard. Animal events still require a suitable species and entry location. Turning off threat randomization restores vanilla threat calculations; other enabled features remain active.

## Timing

With random timing enabled, supported autonomous storyteller components use independent Poisson arrivals at the game's 1000-tick interval (24 in-game minutes). Multiple events can arrive in one interval. There is no minimum spacing, maximum quiet period, quota per cycle, forced big-threat deadline, or space-specific spacing rule.

The default global and per-stream rates are 1x. An on/off cycle's nominal average is converted to an event rate; a mean-time-between-events component keeps its nominal mean. Eligibility and removal of pacing restrictions can change the rate actually observed in play.

Adjust the global rate and separate rates for:

- Colony events
- Quest offers
- Human and animal diseases
- Caravan and temporary-map events
- World events
- Friendly aid
- Raid beacon threats

A multiplier of 0 stops the stream; 2 doubles its nominal average. “Remove initial day delays” and “Remove repeat cooldowns” are independent switches and also work with vanilla scheduling. Disease rates retain biome and disease-difficulty factors. Friendly aid still needs eligible allies and the configured danger conditions. Caravan timing no longer scales with caravan visibility when random timing is enabled.

Accepted quest stages, queued quest actions, triggered rescues and custom third-party component implementations retain their own timing. They can encode dependencies which cannot be inferred from a generic event schedule. This mod does not promise to replace event engines implemented outside RimWorld's storyteller components.

## Event selection

Toggle equal weights for incidents, main event categories, and eligible random quests. Population bias has its own switch. With population bias removed, recruitment incidents and population-increasing quests no longer have a separate population-driven selection step.

Set weights for positive, negative and neutral events, and search the complete loaded incident list to adjust individual weights. Classification uses the incident's letter type. Zero excludes an incident from random selection. Positive multipliers change relative odds within the selecting pool; a component dedicated to one incident only honors zero/nonzero selection, so use its stream rate to change frequency.

Ordinary incidents with base chance zero remain excluded. Diseases and caravan incidents use their biome tables as their activation weights, as in vanilla. Difficulty bans, scenario bans, target/biome restrictions, DLC requirements, point requirements and worker-specific prerequisites still apply.

## Difficulty and compatibility

“Keep threat difficulty from reducing rewards and raid loot” removes vanilla's hidden division by threat scale. The explicit quest reward and raid loot difficulty multipliers still apply. This option is independent of random reward budgets.

Shared reward and incident APIs include compatible modded content. The mod patches custom `GenerateParms` overrides to cover point generation which bypasses the standard utility. Vanilla quest components keep the same point roll through quest selection and generation. A failed required patch rolls back this mod's patches rather than leaving a partially installed set.

Economy, crafting, combat, pawn skills and other simulation mechanics keep their existing settings. Adding the mod to an existing game is supported; original threat settings retain their XML keys. Select another storyteller before removing the mod. Newly enabled features affect future generation, not previously generated rewards.

## Build and tests

Requires Harmony and the .NET SDK. Game assemblies are not distributed. Put these in a reference directory:

- `Assembly-CSharp.dll`
- `UnityEngine.dll`, `UnityEngine.CoreModule.dll`, `UnityEngine.IMGUIModule.dll`, `UnityEngine.TextRenderingModule.dll`
- `0Harmony.dll` from the installed Harmony mod

```sh
dotnet build Source/RandyActual.csproj -c Release -o 1.6/Assemblies -p:ReferenceDir=/absolute/path/to/refs
dotnet run --project Tests/Math/Math.csproj -c Release
```

The default reference directory is `../../refs` relative to `Source/`. Standalone sampling tests target .NET 10 and exercise 2.4 million samples. See [Tests/README.md](Tests/README.md) for the isolated RimWorld integration probe. Never enable the probe in a normal play profile.

## Credits

Author: Hellisotherpeople. Code: MIT. The portrait is derived from Randy Random artwork owned by Ludeon Studios.
