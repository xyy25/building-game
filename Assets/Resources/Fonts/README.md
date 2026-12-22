# 内置界面字体

`NotoSansSC-Regular.ttf` 和 `NotoSansSC-Bold.ttf` 是 Noto Sans SC 的字符子集静态字重，
用于让 Unity WebGL 不再依赖用户操作系统字体。

- 来源：本机 Windows 字体目录中的 `NotoSansSC-VF.ttf`（Noto Sans SC 可变字体）。
- 处理：使用 `fontTools.varLib.instancer` 生成 wght 400 / 700 两个静态字重，再用 `fontTools.subset` 保留游戏脚本中出现的字符及可打印 ASCII。
- 许可证：SIL Open Font License 1.1，全文见 `OFL-NotoSansSC.txt`。
- 如果以后新增了游戏界面文案，需要把新增字符补进字体子集，或换成完整字体。
- 这些字体通过 `Assets/Resources/Fonts` 被 `GameHud` 加载。
