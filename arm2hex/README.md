# arm2hex —— 把 ARM Cortex-M C 源码编译成 Intel HEX 的工具

一个 Windows 下开箱即用的 **`.c` → `.hex`** 工具，面向 **STM32 / ARM Cortex-M** 单片机。
内置 **arm-none-eabi-gcc 13.3.0**（arm-none-eabi、newlib-nano、GCC 运行库）和
**CMSIS 器件头文件**（STM32F0 / F1 / F4 / F7 常见型号），提供**图形界面**和**命令行**两种用法。

> 和上一版 `v1-8051-sdcc`（8051 专用 SDCC）不同，本版面向 32 位 ARM Cortex-M：
> C 源码 → 预处理 → 编译 → 链接（按 Flash/RAM 地址布局）→ ELF → Intel HEX / BIN。

---

## 快速开始

![图形界面截图](docs/screenshot.png)

### 图形界面

双击 **[启动图形界面.cmd](启动图形界面.cmd)**，然后：

1. 点击"添加 .c / .s ..."，或把 `.c` 文件直接拖进列表（工具会根据 `#include "stm32xxxx.h"` 自动选择器件预设）
2. 确认器件预设（自动带出内核、Flash/RAM 大小、宏定义、器件头文件），按需勾选"同时生成 .bin / 反汇编 .lst / .map"
3. 点击"开始编译 → 生成 HEX"

### 命令行

```bat
arm2hex.cmd examples\stm32f103_blink.c -o blink.hex --device stm32f103c8
arm2hex.cmd main.c driver.c -o firmware.hex -d stm32f407vg --fpu fpv4-sp-d16 --float-abi hard --bin --lst
arm2hex.cmd main.c -o out.hex -d stm32f030f4
arm2hex.cmd main.c -o out.hex -d custom --cpu cortex-m7 --fpu fpv5-d16 --float-abi hard
```

也可以直接调用 `app\arm2hex.exe`（`arm2hex.cmd` 只是包装器）。

常用选项：

| 选项 | 说明 |
|---|---|
| `-o, --output <file.hex>` | 输出 HEX 文件（默认与第一个源文件同名 `.hex`） |
| `-d, --device <id>` | 器件预设：`stm32f030f4` `stm32f103c8` `stm32f103rc` `stm32f407vg` `stm32f746ng` … 默认 `stm32f103c8`；`--list-devices` 查看全部 |
| `--cpu <core>` | 内核：`cortex-m0` `cortex-m0plus` `cortex-m3` `cortex-m4` `cortex-m7` `cortex-m33` |
| `--fpu <fpu>` | 硬件浮点：`none` `fpv4-sp-d16`（M4）`fpv5-sp-d16` `fpv5-d16`（M7） |
| `--float-abi <abi>` | `soft` / `softfp` / `hard` |
| `--define <sym>` | 预处理器宏，如 `STM32F103xB`（默认取自器件预设） |
| `--header <file.h>` | 用于生成中断向量表的 CMSIS 器件头文件（默认取自器件预设） |
| `--flash-origin` / `--flash-size` | Flash 起始地址 / 容量（如 `0x08000000` / `0x10000`） |
| `--ram-origin` / `--ram-size` | RAM 起始地址 / 容量（如 `0x20000000` / `0x5000`） |
| `--stack-size` / `--heap-size` | 栈 / 堆保留区大小（默认 `0x400` / `0x200`） |
| `--opt <Os\|O2\|O0\|Og\|O3>` | 优化级别（默认 `Os`） |
| `--std <c99\|c11\|gnu11...>` | C 语言标准（默认 `c11`） |
| `--bin` | 同时生成 `.bin` |
| `--lst` | 同时生成反汇编 `.lst` |
| `--no-map` | 不生成 `.map` |
| `--no-startup` | 关闭自动生成启动文件（需自己提供 `Reset_Handler` 与中断向量表） |
| `--ld <file.ld>` | 使用自定义链接脚本 |
| `--no-nano` | 不使用 newlib-nano（改用完整 newlib） |
| `--irq-count <n>` | 手动指定外部中断数量 |
| `-I, --include-dir <dir>` | 附加头文件目录（可多次） |
| `--gcc <path>` | 指定 `arm-none-eabi-gcc.exe` 或工具链 `bin` 目录 |
| `--extra "<args>"` | 追加给链接步骤的 GCC 参数 |
| `--list-devices` | 列出全部器件预设 |

退出码：`0` 成功；`1` 编译/链接失败；`2` 参数或输入错误；`3` 工具链环境错误。

### 输出文件

编译成功后会生成（以 `main.c` → `-o firmware.hex` 为例）：

- `firmware.hex` —— Intel HEX 烧录文件
- `firmware.elf` —— 带调试信息的 ELF
- `firmware.map` —— 链接内存映射（可用 `--no-map` 关闭）
- `firmware.bin` / `firmware.lst` —— 可选（`--bin` / `--lst`）
- `.arm2hex_build/` —— 中间产物（`startup.c`、链接脚本 `linker.ld`、目标文件 `.o`），可随时删除

---

## 支持的芯片预设

| 系列 | 预设 id | 内核 | Flash | RAM |
|---|---|---|---|---|
| STM32F0 | `stm32f030f4` `stm32f030r8` `stm32f031c6` `stm32f051r8` | Cortex-M0 | 16~64 KB | 4~8 KB |
| STM32F1 | `stm32f103c6` `stm32f103c8` `stm32f103rb` `stm32f103rc` `stm32f103ze` | Cortex-M3 | 32~512 KB | 10~64 KB |
| STM32F4 | `stm32f401cc` `stm32f401re` `stm32f405rg` `stm32f407vg` `stm32f411ce` `stm32f429zi` `stm32f446re` | Cortex-M4 | 256~2048 KB | 64~192 KB |
| STM32F7 | `stm32f746ng` | Cortex-M7 | 1024 KB | 320 KB |
| 自定义 | `custom` | 手动选择 | 手动填写 | 手动填写 |

不在这张表里的 Cortex-M 芯片，用 `-d custom` 或界面里选"自定义"，手动填写内核、Flash/RAM 地址与大小即可。

---

## 自动生成的启动文件与链接脚本

默认情况下（界面勾选"自动生成启动文件"和"自动生成链接脚本"），工具会在 `.arm2hex_build/` 中生成：

1. **`startup.c`**：读取器件头文件里的 `*_IRQn = n` 中断编号，生成完整中断向量表、
   弱定义的 `Default_Handler` / 各异常处理函数，以及 `Reset_Handler`
   （初始化 `.data`、清零 `.bss`、打开 FPU（使用硬件浮点时）、调用 `SystemInit()` 和 `main()`）。
   你在自己代码里定义同名中断函数（如 `void SysTick_Handler(void)`）会自动覆盖弱定义。
2. **`linker.ld`**：按界面上的 Flash/RAM 布局生成链接脚本，导出 `_estack` `_sdata` `_edata` `_sbss` `_ebss`，
   并保留最小栈 / 堆空间。

如果你的工程自带启动文件（如 ST 官方 `startup_stm32f103xb.s`），请在命令行加 `--no-startup`
或取消界面里的"自动生成启动文件"勾选，并把 `.s` 文件一起加入源文件列表。

---

## 目录结构

```
arm2hex/
├─ 启动图形界面.cmd        图形界面启动器
├─ arm2hex.cmd             命令行包装器
├─ build.cmd               重新编译本工具自身（需要 .NET Framework 4）
├─ app/
│  ├─ arm2hex.exe          命令行程序
│  └─ arm2hex-gui.exe      图形界面程序
├─ src/                    C# 源码 (.NET Framework 4)
├─ examples/
│  └─ stm32f103_blink.c    STM32F103C8T6 板载 LED 闪烁示例
└─ tools/
   ├─ arm-gcc/             内置 arm-none-eabi-gcc 13.3.0（bin / include / lib / arm-none-eabi）
   └─ cmsis/include/       内置 CMSIS + STM32F0/F1/F4/F7 器件头文件
```

---

## 编译原理参考

1. **预处理**：展开 `#include`、`#define`、条件编译（`-DSTM32F103xB`、`-I` 头文件目录）。
2. **编译**：`arm-none-eabi-gcc -mcpu=cortex-m3 -mthumb -Os -ffunction-sections -fdata-sections -c`
   把每个 `.c` 编译成目标文件 `.o`。
3. **链接**：按链接脚本把向量表、代码、只读数据放入 Flash（默认 `0x08000000`），
   把 `.data`、`.bss`、栈堆放入 RAM（默认 `0x20000000`），解析跨文件符号和 newlib-nano 库。
4. **格式转换**：`arm-none-eabi-objcopy -O ihex` 把 ELF 转成 Intel HEX；
   `-O binary` 可同时转成 BIN；`arm-none-eabi-objdump -h -S` 可生成反汇编 LST。
5. **校验**：工具内置 Intel HEX 解析器校验生成的 `.hex`（每行校验和、结束记录、数据记录数）。

生成的 `.hex` 每行格式：`:长度 地址 记录类型 数据 校验和`，以 `:00000001FF` 结尾。
例如 STM32 程序通常从 `:020000040800F2`（扩展线性地址 `0x08000000`）开始。

## 常见问题

**Q: 提示"无法运行 arm-none-eabi-gcc"或"未找到工具链"？**
确认 `tools\arm-gcc\bin\arm-none-eabi-gcc.exe` 存在；或把 ARM GCC 的 `bin` 目录加入 PATH；
或在界面/命令行用 `--gcc` 指定目录；或设置环境变量 `ARM2HEX_GCC`。

**Q: 链接报 "undefined reference to `Reset_Handler`" 或没有向量表？**
你关闭了"自动生成启动文件"，但源码里没有自己提供启动文件。要么重新打开自动生成，
要么用 `--startup` 或把启动 `.s` 文件加入源文件列表。

**Q: 使用了 `#include "stm32f103xb.h"` 但编译报错 "No such file or directory"？**
确认器件预设/`--device` 对应的型号正确；头文件搜索顺序是：`-I` 指定目录 → 源文件目录 → 内置 `tools\cmsis\include`。
使用 μVision/Keil 工程里的 `stm32f10x.h` 旧版头文件也可以，把它们的目录用 `-I` 加进来即可。

**Q: 我的芯片不在预设表里？**
用 `--device custom --cpu cortex-m4 --flash-origin 0x08000000 --flash-size 0x80000 --ram-origin 0x20000000 --ram-size 0x20000`，
并自行用 `--header` 或 `-I` 提供对应的 CMSIS 器件头文件。

**Q: 能不能生成 `.bin` 直接烧录？**
可以，加 `--bin` 或勾选"同时生成 .bin"。注意 STM32 的 Flash 从 `0x08000000` 开始，
`objcopy -O binary` 生成的 `.bin` 是从该地址开始的纯二进制，烧录时起始地址填 `0x08000000`。

**Q: `.hex` 能直接烧录吗？**
能。HEX 带地址信息，可用 STM32CubeProgrammer、ST-LINK Utility、FlyMcu（串口 ISP）等工具按芯片型号烧录。
生成的代码必须与你的芯片型号、电路、晶振一致才能正常运行。

---

## 工具链来源与许可

- **arm-none-eabi-gcc 13.3.0**：来自 MSYS2 `mingw-w64-x86_64-arm-none-eabi-gcc` 软件包
  （GCC GPLv3 + newlib/BSD 许可），仅保留 Cortex-M 所需的库，供离线使用。
- **CMSIS / STM32 器件头文件**：来自 STMicroelectronics 官方 `cmsis_core`（v5.9.0）与
  `cmsis_device_f0/f1/f4/f7` 仓库（Apache-2.0 / BSD-3-Clause 许可），位于 `tools\cmsis\include`。
- 本工具源代码：MIT License（见 `LICENSE`）。
