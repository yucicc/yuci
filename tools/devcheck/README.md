# devcheck（开发者自检用，玩家不用管）

在没有游戏文件的电脑上（比如云端环境）检查 MOD 代码能不能编译。

- `Sts2Stubs/`：按 MOD 用到的游戏接口，手写的“替身”声明（只有名字和参数，没有任何游戏代码）。
- `SpireLegacy.DevCheck.csproj`：用替身 + 公开的 Godot / Harmony 包编译 `SpireLegacy/src`。

这只能发现语法和类型错误；接口在真游戏里是否完全一致，要以玩家电脑上的真实编译为准。

```
dotnet build tools/devcheck/SpireLegacy.DevCheck.csproj
```
