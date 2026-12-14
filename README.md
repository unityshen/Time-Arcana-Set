<img align="right" width="108" height="108" src="icon.png" alt="Time Arcana Set">

# Time Arcana Set · 时间奥术套装

A mod for **Wizard of Legend** by **STUNITY**. When Father Time offers to rewind the trials, you can finally tell him no.

[Install on Thunderstore](https://thunderstore.io/c/wizard-of-legend/p/STUNITY/Time_Arcana_Set/) · [Player guide](GUIDE.md) · [Build from source](BUILDING.md) · [Changelog](CHANGELOG.md) · [中文](#中文版)

## Beyond the Clock · 2.0.0

Catch a volley and send it back. Replay the last spell you cast. Leave a trail of echoes that fight through your combo a second time. The set includes **18 arcana, 19 relics, four outfits** and two optional Plaza pacts.

After defeating Sura on your save, talk to Father Time outside his arena and choose **Break the cycle**. If you've already claimed the Medal of Time, wear it and challenge him again. Watch the gaps in the second hand.

Install **STUNITY-Time_Arcana_Set** through r2modman and use **Start modded**. WoL Arcanos is optional. Before uninstalling, unequip this mod's arcana and relics on each affected save, switch to a vanilla outfit, then save and quit.

## 中文版

时间老人又问你要不要回到过去。这一次，试试回答 **「我想打破循环」**。

接住一整轮飞弹，再把它们送回去。用「昨日重演」复刻上一招，或让「四维空间」的残影跟着你再打一遍连招。模组收录 **18 个奥术、19 件遗物、4 件法袍** 和两种广场契约。

在打败过苏拉的存档里，去苏拉门前和时间老人对话。第一次获胜后，戴上时间勋章再次挑战，才能进入隐藏的第四阶段。盯住秒针上的缺口。

在 r2modman 搜索 **Time Arcana Set**，确认作者为 **STUNITY**，安装后点击 **Start modded**。WoL Arcanos 可选。卸载前请为每个用过模组的存档卸下模组奥术和遗物，换回原版法袍，保存退出。

[完整玩法与收集清单](GUIDE.md#zh) · [编译与测试](BUILDING.md#中文编译说明) · [版本记录](CHANGELOG.md)

## Working on the mod

| Start here | What it controls |
| --- | --- |
| [ChaosFlame.cs](ChaosFlame.cs) | BepInEx entry point, registration and the original Chaos spells |
| [Arcana](Arcana/) | Player spells, time stop, equipment, shops and rewards |
| [FatherTime](FatherTime/) | Encounter, Council echoes, the broken dial and ending |
| [ArcanosBridge.cs](ArcanosBridge.cs) | Optional compatibility hooks for WoL Arcanos |
| [Art](Art/) | Runtime sprites and optional drawing scripts |
| [BUILDING.md](BUILDING.md) | Local references, practice controls and regression checks |

Issues and pull requests are welcome in English or Chinese. Include the mod version, other mods, the exact spell or phase and a short way to reproduce the issue. Remove personal paths and identifiers from log excerpts.

Original source code is available under the [MIT License](LICENSE). See [NOTICES.md](NOTICES.md) for artwork and third-party material. This is an unofficial mod. A separate copy of the game is required.
