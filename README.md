# c2hex —— C 源码一键编译成 Intel HEX 的 Windows 工具（v1: 8051 / v2: ARM Cortex-M）

这个仓库包含两个版本，都提供**图形界面**和**命令行**，内置裁剪后的交叉编译工具链，下载后即可离线使用：

| 目录 | 目标平台 | 编译器 | 说明 |
|---|---|---|---|
| [`v1-8051-sdcc/`](v1-8051-sdcc/) | 8051 / STC89 / STC12 等 | 内置 SDCC 4.6.0 | 上一版，支持 Keil C51 语法兼容（`sfr` / `sbit` / `interrupt` / `xdata` …） |
| [`arm2hex/`](arm2hex/) | ARM Cortex-M（STM32F0/F1/F4/F7 等） | 内置 arm-none-eabi-gcc 13.3.0 | 新版，自动生成启动文件与链接脚本，内置 CMSIS 器件头文件 |

## 快速开始

### v2 · ARM Cortex-M（arm2hex）

1. 打开 [`arm2hex/启动图形界面.cmd`](arm2hex/启动图形界面.cmd)
2. 添加 `.c` 源文件（工具会根据 `#include "stm32xxxx.h"` 自动选择器件预设）
3. 点击"开始编译 → 生成 HEX"

命令行：

```bat
cd arm2hex
arm2hex.cmd examples\stm32f103_blink.c -o blink.hex --device stm32f103c8
```

详细说明见 [`arm2hex/README.md`](arm2hex/README.md)。

### v1 · 8051（SDCC）

1. 打开 [`v1-8051-sdcc/启动图形界面.cmd`](v1-8051-sdcc/启动图形界面.cmd)
2. 添加 `.c` 源文件，选择器件头文件与 Flash/RAM 选项
3. 点击"开始编译 → 生成 HEX"

命令行：

```bat
cd v1-8051-sdcc
c2hex.cmd examples\keil_blink.c -o blink.hex --device stc89.h --code-size 8192 --iram-size 128
```

详细说明见 [`v1-8051-sdcc/README.md`](v1-8051-sdcc/README.md)。

## 目录结构

```
c2hex/
├─ arm2hex/              v2：ARM Cortex-M C → HEX（arm-none-eabi-gcc 13.3.0）
│  ├─ app/               编译好的命令行 / 图形界面程序
│  ├─ src/               C# 源码（.NET Framework 4）
│  ├─ examples/          示例源码
│  ├─ docs/              截图等
│  └─ tools/arm-gcc/     内置 ARM GCC 工具链
│     tools/cmsis/       内置 CMSIS / STM32 器件头文件
└─ v1-8051-sdcc/         v1：8051 C → HEX（SDCC 4.6.0，Keil C51 语法兼容）
   ├─ app/
   ├─ src/
   ├─ examples/
   └─ tools/sdcc/        内置 SDCC 工具链
```

## 许可

工具本身源码：MIT License（见各目录下的 `LICENSE`）。
内置的 GCC / SDCC / newlib / CMSIS 头文件分别遵循其各自的开源许可。
