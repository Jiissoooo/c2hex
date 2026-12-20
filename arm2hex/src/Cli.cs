using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Arm2Hex
{
    /// <summary>命令行入口：arm2hex.exe [选项] 源文件1.c [源文件2.c ...]</summary>
    public static class Cli
    {
        public static int Run(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }

            if (args == null || args.Length == 0)
            {
                PrintUsage();
                return 2;
            }

            BuildOptions opt = new BuildOptions();
            List<string> sources = new List<string>();
            bool showHelp = false;
            bool showDevices = false;
            string parseError = null;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                string lower = a.ToLowerInvariant();
                string inlineValue = null;
                int eq = a.IndexOf('=');
                if (a.StartsWith("-") && eq > 0)
                {
                    inlineValue = a.Substring(eq + 1);
                    lower = a.Substring(0, eq).ToLowerInvariant();
                }

                if (lower == "-h" || lower == "--help" || lower == "/?") { showHelp = true; continue; }
                else if (lower == "--devices" || lower == "--list-devices") { showDevices = true; continue; }
                else if (lower == "-o" || lower == "--output")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 -o 的参数"; break; }
                    opt.OutputPath = v;
                }
                else if (lower == "-d" || lower == "--device")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --device 的参数"; break; }
                    opt.DeviceId = v;
                    DevicePreset preset = DeviceDb.Get(v);
                    if (preset != null)
                    {
                        opt.Cpu = preset.Cpu;
                        opt.Define = preset.Define;
                        opt.DeviceHeader = preset.Header;
                    }
                }
                else if (lower == "--cpu" || lower == "-m")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --cpu 的参数"; break; }
                    opt.Cpu = v;
                }
                else if (lower == "--fpu")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --fpu 的参数"; break; }
                    opt.Fpu = v;
                }
                else if (lower == "--float-abi")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --float-abi 的参数"; break; }
                    opt.FloatAbi = v;
                }
                else if (lower == "--define" || lower == "-D")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --define 的参数"; break; }
                    opt.Define = v;
                }
                else if (lower == "--header")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --header 的参数"; break; }
                    opt.DeviceHeader = v;
                }
                else if (lower == "--flash-origin")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --flash-origin 的参数"; break; }
                    opt.FlashOrigin = v;
                }
                else if (lower == "--flash-size")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --flash-size 的参数"; break; }
                    opt.FlashSize = v;
                }
                else if (lower == "--ram-origin")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --ram-origin 的参数"; break; }
                    opt.RamOrigin = v;
                }
                else if (lower == "--ram-size")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --ram-size 的参数"; break; }
                    opt.RamSize = v;
                }
                else if (lower == "--stack-size")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --stack-size 的参数"; break; }
                    opt.StackSize = v;
                }
                else if (lower == "--heap-size")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --heap-size 的参数"; break; }
                    opt.HeapSize = v;
                }
                else if (lower == "--opt" || lower == "-O")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --opt 的参数"; break; }
                    opt.Optimize = v;
                }
                else if (lower == "--std")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --std 的参数"; break; }
                    opt.Standard = v;
                }
                else if (lower == "--bin")
                {
                    opt.GenerateBin = true;
                }
                else if (lower == "--lst")
                {
                    opt.GenerateLst = true;
                }
                else if (lower == "--no-map")
                {
                    opt.GenerateMap = false;
                }
                else if (lower == "--no-startup")
                {
                    opt.AutoStartup = false;
                }
                else if (lower == "--startup")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --startup 的参数"; break; }
                    opt.StartupFile = v;
                    opt.AutoStartup = false;
                }
                else if (lower == "--ld")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --ld 的参数"; break; }
                    opt.LinkerScript = v;
                    opt.AutoLinkerScript = false;
                }
                else if (lower == "--no-ld")
                {
                    opt.AutoLinkerScript = false;
                }
                else if (lower == "--no-nano")
                {
                    opt.UseNanoSpecs = false;
                }
                else if (lower == "--irq-count")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --irq-count 的参数"; break; }
                    int n;
                    if (!int.TryParse(v, out n) || n < 0) { parseError = "--irq-count 必须是 >= 0 的整数"; break; }
                    opt.IrqCount = n;
                }
                else if (lower == "-i" || lower == "--include-dir")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 -I 的参数"; break; }
                    opt.IncludeDirs.Add(v);
                }
                else if (lower == "--gcc" || lower == "--toolchain")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --gcc 的参数"; break; }
                    opt.ToolPath = v;
                }
                else if (lower == "--extra")
                {
                    string v = inlineValue ?? NextValue(args, ref i);
                    if (v == null) { parseError = "缺少 --extra 的参数"; break; }
                    opt.ExtraArgs = v;
                }
                else if (lower == "--version")
                {
                    Console.WriteLine("arm2hex 2.0 (ARM Cortex-M C -> Intel HEX, arm-none-eabi-gcc)");
                    Console.WriteLine("内置工具链: " + (Builder.DetectToolchainVersion("") ?? "未检测到"));
                    return 0;
                }
                else if (a.StartsWith("-"))
                {
                    parseError = "未知选项: " + a;
                    break;
                }
                else
                {
                    sources.Add(a);
                }
            }

            if (showDevices)
            {
                foreach (DevicePreset p in DeviceDb.Presets)
                {
                    Console.WriteLine(string.Format("{0,-14} {1}", p.Id, p.Name));
                }
                return 0;
            }
            if (showHelp)
            {
                PrintUsage();
                return 0;
            }
            if (parseError != null)
            {
                Console.WriteLine("错误: " + parseError);
                Console.WriteLine();
                PrintUsage();
                return 2;
            }
            if (sources.Count == 0)
            {
                Console.WriteLine("错误: 请至少指定一个 .c / .s 源文件。");
                Console.WriteLine();
                PrintUsage();
                return 2;
            }

            opt.SourceFiles = sources;
            if (string.IsNullOrEmpty(opt.OutputPath))
            {
                opt.OutputPath = Path.ChangeExtension(Path.GetFullPath(sources[0]), ".hex");
            }
            if (opt.AutoStartup && opt.SourceFiles.Count > 0)
            {
                // 自动启动文件开启时，如果用户源文件里已经有 Reset_Handler 会导致重复定义；
                // 这里不做自动判断，交给用户通过 --no-startup 控制。
            }

            Builder builder = new Builder();
            BuildResult r = builder.Build(opt);

            if (r.Log.Length > 0) Console.WriteLine(r.Log);
            if (r.Status == BuildStatus.Success)
            {
                Console.WriteLine("成功: " + r.HexPath);
                if (!string.IsNullOrEmpty(r.ElfPath)) Console.WriteLine("ELF: " + r.ElfPath);
                if (!string.IsNullOrEmpty(r.BinPath)) Console.WriteLine("BIN: " + r.BinPath);
                if (!string.IsNullOrEmpty(r.LstPath)) Console.WriteLine("LST: " + r.LstPath);
                if (!string.IsNullOrEmpty(r.MapPath)) Console.WriteLine("MAP: " + r.MapPath);
                return 0;
            }
            if (r.Status == BuildStatus.CompileError) { Console.WriteLine("失败: " + r.Message); return 1; }
            Console.WriteLine("错误: " + r.Message);
            return r.Status == BuildStatus.InvalidInput ? 2 : 3;
        }

        private static string NextValue(string[] args, ref int i)
        {
            if (i + 1 >= args.Length) return null;
            i++;
            return args[i];
        }

        private static void PrintUsage()
        {
            Console.WriteLine("arm2hex - 把 ARM Cortex-M C 源码编译为 Intel HEX（内置 arm-none-eabi-gcc 13.3）");
            Console.WriteLine();
            Console.WriteLine("用法:");
            Console.WriteLine("  arm2hex main.c -o out.hex --device stm32f103c8");
            Console.WriteLine("  arm2hex main.c driver.c -o firmware.hex -d stm32f407vg --bin --lst");
            Console.WriteLine();
            Console.WriteLine("常用选项:");
            Console.WriteLine("  -o, --output <file.hex>      输出 HEX 文件（默认与第一个源文件同名 .hex）");
            Console.WriteLine("  -d, --device <id>            器件预设，如 stm32f103c8 / stm32f407vg / stm32f030f4");
            Console.WriteLine("                               （用 --list-devices 查看全部；默认 stm32f103c8）");
            Console.WriteLine("      --cpu <core>             内核：cortex-m0 / m0plus / m3 / m4 / m7 / m33");
            Console.WriteLine("      --fpu <fpu>              硬件浮点：none / fpv4-sp-d16 / fpv5-sp-d16 / fpv5-d16");
            Console.WriteLine("      --float-abi <abi>        soft / softfp / hard");
            Console.WriteLine("      --define <sym>           预处理器宏（如 STM32F103xB，默认取自器件预设）");
            Console.WriteLine("      --header <file.h>        用于生成中断向量表的 CMSIS 器件头文件（默认取自器件预设）");
            Console.WriteLine("      --flash-origin <addr>    Flash 起始地址（默认 0x08000000）");
            Console.WriteLine("      --flash-size <n>         Flash 容量（默认取自器件预设）");
            Console.WriteLine("      --ram-origin <addr>      RAM 起始地址（默认 0x20000000）");
            Console.WriteLine("      --ram-size <n>           RAM 容量（默认取自器件预设）");
            Console.WriteLine("      --stack-size <n>         栈保留区大小（默认 0x400）");
            Console.WriteLine("      --heap-size <n>          堆保留区大小（默认 0x200）");
            Console.WriteLine("      --opt <Os|O2|O0|Og|O3>   优化级别（默认 Os）");
            Console.WriteLine("      --std <c99|c11|gnu11...> 语言标准（默认 c11）");
            Console.WriteLine("      --bin                    同时生成 .bin");
            Console.WriteLine("      --lst                    同时生成反汇编 .lst");
            Console.WriteLine("      --no-map                 不生成 .map 文件");
            Console.WriteLine("      --no-startup             不自动生成启动文件（需要自己提供 Reset_Handler/向量表）");
            Console.WriteLine("      --startup <file>         使用指定的启动文件（同时关闭自动生成）");
            Console.WriteLine("      --ld <file.ld>           使用指定的链接脚本（同时关闭自动生成）");
            Console.WriteLine("      --no-nano                不使用 newlib-nano");
            Console.WriteLine("      --irq-count <n>          手动指定外部中断数量（覆盖从器件头文件读取的数量）");
            Console.WriteLine("  -I, --include-dir <dir>      附加头文件目录（可多次）");
            Console.WriteLine("      --gcc <path>             指定 arm-none-eabi-gcc.exe 或工具链 bin 目录");
            Console.WriteLine("      --extra \"<args>\"         追加给链接步骤的 GCC 参数");
            Console.WriteLine("      --list-devices           列出全部器件预设");
            Console.WriteLine("  -h, --help                   显示帮助");
            Console.WriteLine("      --version                显示版本");
            Console.WriteLine();
            Console.WriteLine("说明:");
            Console.WriteLine("  * 工具内置 arm-none-eabi-gcc 13.3.0 与 CMSIS 器件头文件（STM32F0/F1/F4/F7）。");
            Console.WriteLine("  * 默认自动生成启动文件（向量表 + Reset_Handler）和链接脚本，按器件预设的 Flash/RAM 布局链接；");
            Console.WriteLine("    生成的 .elf / .map 在输出目录的 .arm2hex_build 中（.elf/.map 也会复制到输出文件旁）。");
            Console.WriteLine("  * 退出码: 0 成功；1 编译/链接失败；2 参数或输入错误；3 工具链环境错误。");
        }
    }
}
