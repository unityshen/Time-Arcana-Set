# Build Time Arcana Set

[中文编译说明](#中文编译说明) · [Player guide](GUIDE.md) · [Runtime dependencies](manifest.json)

## Local build on Windows

1. Install the original **Wizard of Legend** on PC. Install the .NET SDK. The project targets .NET Framework 3.5 and C# 7.3. The first build restores the reference assemblies from NuGet.
2. Create a Wizard of Legend profile in r2modman. Install BepInExPack of Legend 5.4.2100, HookGenPatcher 1.2.1 and LegendAPI 2.2.1. Start modded once, then exit. WoL Arcanos is optional.
3. Open PowerShell in the repository root. Adjust these paths to your installation and profile.

```powershell
$env:WOL_GAME_PATH = 'D:\SteamLibrary\steamapps\common\Wizard of Legend'
$env:WOL_BEPINEX_PATH = Join-Path $env:APPDATA 'r2modmanPlus-local\WizardOfLegend\profiles\Default\BepInEx'
dotnet build .\ChaosFlame.csproj -c Release
```

The first path contains `WizardOfLegend_Data\Managed`. The second contains `core` and `plugins`. You can override them with MSBuild properties `-p:GamePath=...` and `-p:BepInExPath=...`. For a custom LegendAPI layout add `"-p:LegendApiDll=C:\path to\LegendApi.dll"`.

Copy only `bin\Release\net35\ChaosFlame.dll` into a dedicated subfolder of the profile's `BepInEx\plugins` folder. Disable any installed copy of Time Arcana Set in that profile first. Start with **Start modded**.

## Practice and regression checks

Build with `dotnet build .\ChaosFlame.csproj -c Testing` and use `bin\Testing\net35\ChaosFlame.dll` in a separate profile. The testing build defines `ELDER_TEST`. New test configurations use an isolated save. An existing configuration keeps its previous setting. Check `[Saves]` and `UseIsolatedSave = true` in `BepInEx\config\wizardoflegend.chaosarcana.cfg` before testing.

| At home | Function |
| --- | --- |
| F6 or `/blackhole` | Practice escaping the black hole |
| F8 | Open the practice panel |
| F9 or `/phase4` | Start the fourth act |
| F10 or `/oneshot` | Toggle one-hit kills. Turn it off to test the half-health transition |

Before submitting a gameplay change, check the affected path in game. For changes to damage or time stop, try the following checks.

- Try a run without WoL Arcanos. Swap a spell between standard and signature slots and verify that both slots still work.
- Use Yesterday Replayed on a spell with charges. Check the original charge count and timer.
- In Act IV, test an unmodified hit of 20 against a seal. Its own element deals 17, and an unrelated element deals 20. Check the blue damage number. Stop time and make sure resistance is applied once.
- If changing the optional bridge, repeat with WoL Arcanos enabled. Catch a falling attack after it leaves its caster. It should resume and land once when time returns.

## Artwork and packaging

The build embeds PNGs directly. Python is optional. The Pillow scripts in `Art/` regenerate selected sheets and may overwrite files, so run them in a working copy. The legacy `Trial_Elder.png` produced by the animation script is excluded from the build.

For a local package, put the **Release** DLL at `plugins/ChaosFlame.dll` in the ZIP, alongside the root files `manifest.json`, `icon.png`, `CHANGELOG.md` and a copy of `GUIDE.md` named `README.md`. Keep the game's managed assemblies, test builds, logs, configuration and saves out of the ZIP.

## 中文编译说明

1. 安装 PC 版《传说法师》和 .NET SDK。在 r2modman 新建配置，按 [manifest.json](manifest.json) 安装三个前置，用 **Start modded** 运行一次再退出。WoL Arcanos 可选。
2. 在仓库根目录打开 PowerShell，把上方示例中的游戏目录和 BepInEx 目录换成自己的路径。前者应包含 `WizardOfLegend_Data\Managed`，后者应包含 `core` 和 `plugins`。
3. 执行 `dotnet build .\ChaosFlame.csproj -c Release`。首次构建需要从 NuGet 恢复 .NET Framework 3.5 引用程序集。
4. 停用同一配置里的旧版本，将 `bin\Release\net35\ChaosFlame.dll` 复制到该配置的 `BepInEx\plugins` 子目录，再用 **Start modded** 启动。

本地练习可把构建配置换成 `Testing`，使用 `bin\Testing\net35` 下的文件。建议单独建配置，检查存档隔离开关 `UseIsolatedSave = true`。在小屋按 F6 练黑洞、F8 开面板、F9 跳第四阶段、F10 切换秒杀。测试半血裂盘前记得关掉秒杀。

提交问题时请附上模组版本、所用法术、战斗阶段、其他模组和复现步骤。日志只需相关几行，先遮掉个人路径和账号信息。
