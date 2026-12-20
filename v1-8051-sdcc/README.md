# c2hex —— 把 8051 C 源码编译成 Intel HEX 的工具

一个 Windows 下开箱即用的"`.c` → `.hex`"工具。内置 SDCC 4.6.0（8051 交叉编译器），
提供**图形界面**和**命令行**两种用法，并兼容常见的 Keil C51 语法。

> 注意：`.c` 不能"直接"变成 `.hex`。真正的过程是：
> C 源码 → 预处理 → 编译成 8051 机器码 → 汇编 → 链接（按地址分配）→ Intel HEX。
> 本工具把这条流水线（以及 Keil 语法转换）封装成一步操作。

---

## 快速开始

### 图形界面

双击 **[启动图形界面.cmd](启动图形界面.cmd)**，然后：

1. 点击"添加 .c ..."（或把 `.c` 文件直接拖进列表）
2. 检查输出 HEX 路径、器件头文件、Flash 大小等选项
3. 点击"开始编译 → 生成 HEX"

### 命令行

```bat
c2hex.cmd examples\keil_blink.c -o blink.hex --device stc89.h --code-size 8192 --iram-size 128
c2hex.cmd examples\sdcc_blink.c -o blink.hex --device 8051.h --bin
c2hex.cmd main.c driver.c -o firmware.hex --device stc89.h
```

也可以直接调用 `app\c2hex.exe`（`c2hex.cmd` 只是包装器）。

常用选项：

| 选项 | 说明 |
|---|---|
| `-o, --output <file.hex>` | 输出 HEX 文件（默认与第一个源文件同名 `.hex`） |
| `-d, --device <header.h>` | 器件头文件：`8051.h` `8052.h` `stc89.h` `stc12.h` `at89x52.h` …（默认 `8051.h`） |
| `-m, --model <small\|medium\|large\|huge>` | 存储模式（默认 `small`） |
| `--code-size <n>` | Flash 大小，如 `4096` 或 `0x1000`（默认 65536） |
| `--code-loc <n>` | 代码起始地址（默认 0） |
| `--iram-size <n>` | 内部 RAM 大小（默认 256） |
| `--xram-size <n>` | 外部 RAM 大小（默认 65536；程序不用 `xdata` 时可填 0） |
| `--opt <size\|speed>` | 优化方向（默认 `size`） |
| `--stack-auto` | 自动变量放栈（可重入） |
| `--std <c99\|c11\|...>` | 语言标准 |
| `--bin` | 同时生成 `.bin` |
| `-I, --include-dir <dir>` | 附加头文件目录（可多次） |
| `--no-keil-compat` | 关闭 Keil C51 语法兼容 |
| `--extra "<args>"` | 追加给链接步骤的 SDCC 参数 |
| `--sdcc <path>` | 指定 `sdcc.exe` 或 SDCC 的 `bin` 目录 |

退出码：`0` 成功；`1` 编译/链接失败；`2` 参数或输入错误；`3` 工具链环境错误。

---

## 支持的 Keil C51 语法（自动转换成 SDCC 写法）

| Keil 写法 | 转换结果 |
|---|---|
| `sfr P1 = 0x90;` | `__sfr __at (0x90) P1;` |
| `sfr16 T2 = 0xCC;` | `__sfr16 __at (0xCDCC) T2;` |
| `sbit LED = P1^0;` | `__sbit __at (0x90) LED;`（根据 SFR 名称/地址自动换算位地址） |
| `#define LED P1^0` | `#define LED P1_0`（宏体恰好是单个端口位时） |
| `bit flag;` | `__bit flag;` |
| `data` / `idata` / `xdata` / `pdata` / `code` | `__data` / `__idata` / `__xdata` / `__pdata` / `__code` |
| `bdata` | `__data`（可用 `sbit` 定义位） |
| `void f(void) interrupt 1 using 1` | `void f(void) __interrupt(1) __using(1)` |
| `void f(void) reentrant` | `void f(void) __reentrant` |
| `unsigned char buf[4] _at_ 0x8000;` | `__xdata __at (0x8000) unsigned char buf[4];` 等 |
| `#pragma SMALL/COMPACT/LARGE/OPTIMIZE/...` | 注释掉并保持行号 |
| `#include <reg52.h>` 等 Keil 头文件名 | 映射到 SDCC 对应头文件（如 `8052.h`） |
| `#include <intrins.h>` / `<absacc.h>` | 使用工具内置的兼容头文件（`_nop_` `_crol_` `_cror_` `XBYTE` `DBYTE` 等） |
| `code` 空间变量（Keil 中即只读） | 额外加 `--fconst-code`，避免 SDCC 只读警告 |

以下不自动改写，需手工调整：

- `#pragma ASM ... #pragma ENDASM`：改用 SDCC 的 `__asm ... __endasm` 内联汇编
- `sbyte` / `sfr32` 等 Keil 专有类型
- `bdata` 变量上的 `sbit name = bdata_var^0;`：请改用 `__bit` 变量
- Keil 的 `data` 限定符出现在标识符位置（如 `int data = 0;`）时会被当成修饰符，请改名

---

## 目录结构

```
c2hex/
├─ 启动图形界面.cmd        图形界面启动器
├─ c2hex.cmd               命令行包装器
├─ build.cmd               重新编译本工具自身
├─ app/
│  ├─ c2hex.exe            命令行程序
│  └─ c2hex-gui.exe        图形界面程序
├─ src/                    C# 源码（.NET Framework 4）
├─ examples/               示例 C 源码
└─ tools/sdcc/app/         内置 SDCC 4.6.0（bin/include/lib）
```

## 编译原理参考

1. **预处理**：展开 `#include`、`#define`、条件编译。
2. **编译**：把 C 代码翻译成 8051 汇编指令（如 `MOV 0x90, #0x00`）。
3. **汇编**：生成机器码目标文件 `.rel`（含符号表与重定位信息）。
4. **链接**：按 `--code-loc/--code-size/--iram-size/--xram-size` 把代码、常量、
   启动代码放到正确地址，解析跨文件符号。
5. **格式转换**：`packihx` 把链接产物整理成标准 Intel HEX（ASCII，带地址与校验和）。

生成的 `.hex` 每行格式：`:长度 地址 记录类型 数据 校验和`，
以 `:00000001FF` 结尾。

## 常见问题

**Q: 编译报 `?ASlink-Error-Insufficient ROM/EPROM/FLASH memory.`？**
把 `--code-size` 调大（如 `8192` 或按芯片规格设置），或检查是否选错存储模式。

**Q: 程序里用了 `xdata` 变量，报 `Insufficient EXTERNAL RAM memory`？**
`--xram-size` 不要设为 0（默认 65536；按芯片实际大小设置）。

**Q: 生成的 HEX 能直接烧录吗？**
能。HEX 带地址信息，可以直接用 STC-ISP、普中烧录器、Keil 等工具按芯片型号烧录。
但**生成的代码必须与你的芯片型号和电路匹配**（引脚、晶振、启动方式），
示例程序只是闪烁演示，不能直接用于你的硬件。
