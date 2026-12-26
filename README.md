# NRFTW.PerfectGather / 恶意不息·四项完美采集

> Force **Perfect** results for **chopping, mining, digging and fishing** in *No Rest for the Wicked*.
> 让《恶意不息》的**砍树、采矿、挖掘、钓鱼**每次判定都是 Perfect（100% 完美）。
>
> 针对 **2026 年 12 月 Class System Beta（experimental 实验分支）** 编写，不修改存档。

---

## ✨ Features / 功能

- 🪓 砍树 / ⛏ 采矿 / 🪏 挖掘：`ResourceGatherAPI.IsInVisualPerfectGatherZone` 永远返回 `true`
- 🎣 钓鱼：`FishingAPI.IsFishingPerfectOnTrack`、`ContainsPerfectFishingFish` 永远返回 `true`
- ✅ 结果判定：`PerfectGatherResultExtension.IsSuccessful` 永远 `true`，`IsMissState` 永远 `false`
- 📦 只有 9 KB 的单个 dll，无配置文件、无热键、无界面，装上就生效
- 🗃 只读内存判定，**不改动角色存档**

## 🎯 Tested on / 适用版本

| 项目 | 值 |
|---|---|
| 游戏分支 | Steam `experimental`（Class System Beta / Open Beta） |
| Steam buildid | `27657695`（2026-12-25 Hotfix 3.2） |
| Unity | `6000.3.30f1` |
| 加载器 | MelonLoader **0.7.5 Open-Beta**（注入代理 `winhttp.dll`） |
| 互操作组件 | Il2CppInterop `1.6.0-ci.1191` |
| 操作系统 | Windows 10/11 x64 |

> ⚠️ 这个 mod 是照着**上述 beta 版本本机生成的 Il2Cpp 互操作程序集**写的。标准版 1.0 分支或后续 beta 更新后符号可能变化，届时日志会给出 `type not found` / `patch failed` 提示，需要重新适配。

## 📋 Requirements / 前置依赖

本仓库**只包含我自己编写的代码和编译产物**，以下第三方组件需自行准备：

1. **MelonLoader 0.7.5**（[LavaGang/MelonLoader](https://github.com/LavaGang/MelonLoader)），安装到游戏目录，注入代理使用 `winhttp.dll`。
2. **`Plugins\WickedSupport.dll`** —— 来自 [Wicked Dev Tools 1.0.4 "Finley Xmas Edition"](https://www.nexusmods.com/norestforthewicked/mods/152)（Nexus 免费账号登录后下载，约 24 KB 的 zip 里含 `Plugins\WickedSupport.dll`）。
   - **必需**。0.7.5 自带的 Il2CppInterop 在 beta 的 `GameAssembly.dll` 上无法定位 `GenericMethod::GetMethod`，支持模块会初始化失败并报 `[ERROR] No Support Module Loaded!`，所有 mod 都不会加载。这个官方插件的作用就是让 MelonLoader 在 beta 上正常工作（启动日志会打印 `[WickedSupport] Non-generic Unity support enabled`）。
   - 只装这一个插件即可，**不需要**装 `Wicked Dev Tools.dll`：它启动时会强制打开 11 个调试开关（无限生命、必暴击、最大战利品等），其中 "Maximum loot" 会导致**每次拾取都多出一件装备**，与本项目无关且会破坏正常掉落。

游戏目录最终应长这样：

```
NoRestForTheWicked/
├── winhttp.dll                     ← MelonLoader 0.7.5 代理
├── MelonLoader/
└── UserData/
├── Mods/
│   └── NRFTW.PerfectGather.dll     ← 本仓库 dist/ 里的文件
└── Plugins/
    └── WickedSupport.dll           ← 来自 Wicked Dev Tools 1.0.4
```

## 🚀 Installation / 安装

1. 安装 MelonLoader 0.7.5 并确认游戏能正常启动一次（首次会重新生成 Il2Cpp 程序集，较慢）。
2. 把 `Plugins\WickedSupport.dll` 放进 `Plugins` 目录。
3. 把 [`dist/NRFTW.PerfectGather.dll`](dist/NRFTW.PerfectGather.dll) 放进 `Mods` 目录。
4. 正常从 Steam 启动游戏，进离线存档，砍一次树、钓一次鱼。

## 🔍 Verify / 验证

打开 `<游戏目录>\MelonLoader\Latest.log`，搜索 `[PerfectGather]`，正常应看到：

```
[PerfectGather] initializing (Class System Beta / Hotfix 3.2 build 27657695)
[PerfectGather] patched Il2CppQuantum.ResourceGatherAPI.IsInVisualPerfectGatherZone -> ON (5 params)
[PerfectGather] patched Il2CppQuantum.FishingAPI.IsFishingPerfectOnTrack -> ON (2 params)
[PerfectGather] patched Il2CppQuantum.FishingAPI.ContainsPerfectFishingFish -> ON (2 params)
[PerfectGather] patched Il2CppQuantum.PerfectGatherResultExtension.IsSuccessful -> ON (1 params)
[PerfectGather] ON patches: 6 applied, 0 failed
[PerfectGather] patched Il2CppQuantum.PerfectGatherResultExtension.IsMissState -> OFF (1 params)
[PerfectGather] OFF patches: 1 applied, 0 failed
```

`6 applied, 0 failed` 即为全部生效。日志里出现 `ToggleLosslessFishing not found ... relying on FishingAPI patches only` 是**无害警告**：游戏内置的"无损钓鱼"开关位于 `DebugFlags` 组件而非 `Il2CppQuantum._globals_`，本项目不依赖它，Perfect 判定仍由上面的补丁保证。

## 🛠 Build from source / 从源码编译

需要 .NET 6 SDK。源码只引用 `MelonLoader.dll` 与 `0Harmony.dll`（均为 `net6` 目录下的加载器组件，不随仓库分发）。

```bash
# 方式 A：把两个 dll 复制到仓库的 lib/ 目录
mkdir lib
cp "<游戏目录>/MelonLoader/net6/MelonLoader.dll" lib/
cp "<游戏目录>/MelonLoader/net6/0Harmony.dll" lib/
dotnet build src/PerfectGather.csproj -c Release -o out

# 方式 B：直接指向加载器目录
dotnet build src/PerfectGather.csproj -c Release -o out \
  -p:MelonNet6="<游戏目录>\MelonLoader\net6"
```

产物 `out/NRFTW.PerfectGather.dll` 放入 `Mods` 即可。

## 🧠 How it works / 原理

MelonLoader 的 `OnInitializeMelon()` 里用 Harmony 给若干返回 `bool` 的判定方法挂 postfix，把 `__result` 强制改成 `true` / `false`。类型通过反射按**简单名**在已加载的 Quantum 程序集中查找 —— Il2CppInterop 会把命名空间重写成 `Il2CppQuantum.*`，所以按全名匹配会失败。

| 目标方法 | 强制结果 | 作用 |
|---|---|---|
| `ResourceGatherAPI.IsInVisualPerfectGatherZone` | `true` | 砍树/采矿/挖掘的完美时机判定 |
| `FishingAPI.IsFishingPerfectOnTrack` | `true` | 钓鱼时机轮盘 |
| `FishingAPI.ContainsPerfectFishingFish` | `true` | 完美鱼判定 |
| `PerfectGatherResultExtension.IsSuccessful` | `true` | 结果成功判定 |
| `PerfectGatherResultExtension.IsMissState` | `false` | 结果 Miss 判定 |

`research/` 目录另外记录了本次排查中发现的一个 MelonLoader 0.7.5 缺陷（`GenericMethod_GetMethod_Unity6_Hook.FindTargetMethod` 取错 xref 分支），仅供研究，**不要**把其中的插件放进游戏目录。

## ⚠️ Known issues / 已知事项

- **仅单人离线使用**，不要在联机 / 多人会话中开启。
- 不保证兼容标准版 1.0 分支或 beta 后续更新；游戏更新后看日志确认补丁是否仍 `0 failed`。
- 卸载只需删除 `Mods\NRFTW.PerfectGather.dll`，不留残留配置。
- 本项目不是官方内容，与 Moon Studios GmbH 无任何关联。

## 🙏 Credits / 致谢

- [LavaGang/MelonLoader](https://github.com/LavaGang/MelonLoader) — mod 加载器
- [BepInEx/Il2CppInterop](https://github.com/BepInEx/Il2CppInterop) — Il2Cpp 互操作
- [Wicked Dev Tools (Nexus mods/152)](https://www.nexusmods.com/norestforthewicked/mods/152) — 提供 `WickedSupport.dll`，使 MelonLoader 能在 Class System Beta 上运行
- Moon Studios — *No Rest for the Wicked*

## 📄 License / 许可

本仓库源码与编译产物可自由使用、修改与分发。第三方组件（MelonLoader、WickedSupport.dll 等）版权归各自作者所有，遵循其原有许可。
