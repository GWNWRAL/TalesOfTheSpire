# Tales of the Spire

《杀戮尖塔 2》的村落章节模组，包含村落地图、战斗、事件、首领、掉落卡牌和遗物。

## 安装

1. 安装 BaseLib 3.4.10 或更高版本。当前测试游戏版本为 0.115.0。
2. 从 [Releases](https://github.com/GWNWRAL/TalesOfTheSpire/releases) 下载版本压缩包，解压到游戏的 mods 目录。
3. 确认 mods/TalesOfTheSpire 下有同名 DLL、PCK 和 JSON。多人游戏请保持模组版本一致。

## 本地构建

需要 .NET 9 SDK、Godot 4.5.1、已安装的游戏和 BaseLib。按实际安装位置设置路径，在项目根目录运行以下 PowerShell 命令。

~~~powershell
dotnet build -c Release -p:Sts2Dir="D:/Games/Slay the Spire 2" -p:BaseLibDir="D:/Games/BaseLib"
./Art/BuildVillageArt.ps1 -Godot "C:/Tools/Godot_v4.5.1-stable_win64_console.exe"
~~~

输出位于 bin/Release/net9.0。构建细节见 [美术资源说明](Art/README.md)。

## v0.2.70

- 盗猎者更名为盗贼先锋，沿用原有角色贴图。
- 公牛眩晕时头部整体下沉，前腿独立弯曲。减弱女巫无实体特效，增大瞄准标记并加深底色。
- 灼热铁钳施加 5 层灼烧，升级后 6 层。精妙手枪每段伤害增加 1 点。
- 走索人移除一张牌需失去 15 点生命，学习走钢索需支付 45 金币。
- 重绘走索人事件背景。恢复弯曲铁钳遗物原图。重绘走钢索、披风、草帽、红布、马鞍、雷暴和灼热铁钳卡图。
