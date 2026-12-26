# Research: why MelonLoader 0.7.5 failed on the Class System Beta

> ⚠️ **Do NOT install anything from this folder into the game.** The assembly name
> (`WickedSupport.dll`) clashes with the official `Plugins\WickedSupport.dll` shipped
> with [Wicked Dev Tools 1.0.4](https://www.nexusmods.com/norestforthewicked/mods/152).
> This code is kept only to document a defect found while diagnosing the beta.

## Symptom / 症状

On Steam `experimental` (Class System Beta, build `27657695`, Hotfix 3.2,
Unity `6000.3.30f1`), MelonLoader 0.7.5 generated the Il2Cpp assemblies fine and
reported `1 Mod loaded`, but then failed with:

```
[ERROR] No Support Module Loaded!
```

No `MelonMod` lifecycle method ever ran. Enabling `debug_mode` in
`UserData/Loader.cfg` (the `--melonloader.debug` command line flag was ignored)
revealed the real exception:

```
System.Exception: Required target method GenericMethod::GetMethod not found
   at Il2CppInterop.Runtime.Injection.Hook<T>.ApplyHook()
   at Il2CppInterop.Runtime.Injection.InjectorHelpers.Setup()
   at MelonLoader.Support.Main.Initialize()
```

## Root cause / 根因

`Il2CppInterop` (bundled version `1.6.0-ci.1191`) picks
`GenericMethod_GetMethod_Unity6_Hook` when `UnityVersion.Major >= 6000`.
Its `FindTargetMethod()` walks an xref chain:

```
il2cpp_object_get_virtual_method (export)
  -> XrefScannerLowLevel.JumpTargets(api).FirstOrDefault()   // Object::GetVirtualMethod
  -> JumpTargets(vm).Last()                                 // "GetGenericVirtualMethod"
  -> JumpTargets(gvm).Last()                                // GenericMethod::GetMethod
```

On this beta, `JumpTargets(vm)` returns **two** entries:

| index | RVA | note |
|---|---|---|
| 0 | `0x13588D` | real `GetGenericVirtualMethod`, 5 jump targets |
| 1 | `0x43B28` | small thunk, **0** jump targets |

`Last()` therefore picks the thunk, `finalXrefs` is empty, and the hook throws
`TargetMethodNotFound()` → `Setup()` aborts → support module never loads.

The first target of `0x13588D` is RVA `0x4C538`, whose prologue
`48 89 5C 24 08 48 89 6C 24 10 ...` matches the official signature prefix used
for `GenericMethod::GetMethod` on older Unity builds — i.e. that is the correct
3-argument Unity 6 `GetMethod(const MethodInfo*, const Il2CppGenericInst*, const Il2CppGenericInst*)`.

## What this code does / 本目录代码

`Plugin.cs` is a `MelonPlugin` overriding `OnPreSupportModule()`. That event fires
**before** `SupportModule.Setup()`, whereas `OnInitializeMelon()` never fires when
`Setup()` fails. It:

1. Guards `Hook<T>.TargetMethodNotFound` and `ApplyHook` so optional hooks that
   fail (e.g. `Class_GetFieldDefaultValue_Hook` throwing `Sequence contains more
   than one element`) are skipped instead of aborting `Setup()`.
2. Patches `GenericMethod_GetMethod_Unity6_Hook.FindTargetMethod` to walk the
   xref chain with `First()` instead of `Last()` and to verify the candidate's
   function prologue before returning it.

Skipping hooks alone was **not** sufficient — `runtime.Start()` still crashed
later, which shows the `GenericMethod::GetMethod` hook is required for generic
method injection. The official `WickedSupport.dll` solves the same problem by a
different route (`[WickedSupport] Non-generic Unity support enabled`), which is
why the released mod depends on the official plugin rather than on this code.

## Build

```bash
dotnet build research/WickedSupport.csproj -c Release -o research/out \
  -p:MelonNet6="<game>\MelonLoader\net6"
```

For research use only.
