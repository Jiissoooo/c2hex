using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Arm2Hex
{
    /// <summary>一颗目标芯片的预设：内核、Flash/RAM 布局、CMSIS 器件头文件。</summary>
    public class DevicePreset
    {
        public string Id;
        public string Name;
        public string Cpu;
        public string Define;
        public string Header;
        public long FlashOrigin = 0x08000000;
        public long FlashSize;
        public long RamOrigin = 0x20000000;
        public long RamSize;
    }

    public static class DeviceDb
    {
        public static readonly List<DevicePreset> Presets = new List<DevicePreset>();

        static DeviceDb()
        {
            Add("stm32f030f4", "STM32F030F4 (Cortex-M0, 16KB Flash, 4KB RAM)", "cortex-m0", "STM32F030x6", "stm32f030x6.h", 0x08000000, 16 * 1024, 0x20000000, 4 * 1024);
            Add("stm32f030r8", "STM32F030R8 (Cortex-M0, 64KB Flash, 8KB RAM)", "cortex-m0", "STM32F030x8", "stm32f030x8.h", 0x08000000, 64 * 1024, 0x20000000, 8 * 1024);
            Add("stm32f031c6", "STM32F031C6 (Cortex-M0, 32KB Flash, 4KB RAM)", "cortex-m0", "STM32F031x6", "stm32f031x6.h", 0x08000000, 32 * 1024, 0x20000000, 4 * 1024);
            Add("stm32f051r8", "STM32F051R8 (Cortex-M0, 64KB Flash, 8KB RAM)", "cortex-m0", "STM32F051x8", "stm32f051x8.h", 0x08000000, 64 * 1024, 0x20000000, 8 * 1024);
            Add("stm32f103c6", "STM32F103C6 (Cortex-M3, 32KB Flash, 10KB RAM)", "cortex-m3", "STM32F103x6", "stm32f103x6.h", 0x08000000, 32 * 1024, 0x20000000, 10 * 1024);
            Add("stm32f103c8", "STM32F103C8 / C8T6 (Cortex-M3, 64KB Flash, 20KB RAM)", "cortex-m3", "STM32F103xB", "stm32f103xb.h", 0x08000000, 64 * 1024, 0x20000000, 20 * 1024);
            Add("stm32f103rb", "STM32F103RB (Cortex-M3, 128KB Flash, 20KB RAM)", "cortex-m3", "STM32F103xB", "stm32f103xb.h", 0x08000000, 128 * 1024, 0x20000000, 20 * 1024);
            Add("stm32f103rc", "STM32F103RC (Cortex-M3, 256KB Flash, 48KB RAM)", "cortex-m3", "STM32F103xE", "stm32f103xe.h", 0x08000000, 256 * 1024, 0x20000000, 48 * 1024);
            Add("stm32f103ze", "STM32F103ZE (Cortex-M3, 512KB Flash, 64KB RAM)", "cortex-m3", "STM32F103xE", "stm32f103xe.h", 0x08000000, 512 * 1024, 0x20000000, 64 * 1024);
            Add("stm32f401cc", "STM32F401CC (Cortex-M4, 256KB Flash, 64KB RAM)", "cortex-m4", "STM32F401xC", "stm32f401xc.h", 0x08000000, 256 * 1024, 0x20000000, 64 * 1024);
            Add("stm32f401re", "STM32F401RE (Cortex-M4, 512KB Flash, 96KB RAM)", "cortex-m4", "STM32F401xE", "stm32f401xe.h", 0x08000000, 512 * 1024, 0x20000000, 96 * 1024);
            Add("stm32f405rg", "STM32F405RG (Cortex-M4, 1024KB Flash, 128KB RAM)", "cortex-m4", "STM32F405xx", "stm32f405xx.h", 0x08000000, 1024 * 1024, 0x20000000, 128 * 1024);
            Add("stm32f407vg", "STM32F407VG (Cortex-M4, 1024KB Flash, 128KB RAM)", "cortex-m4", "STM32F407xx", "stm32f407xx.h", 0x08000000, 1024 * 1024, 0x20000000, 128 * 1024);
            Add("stm32f411ce", "STM32F411CE (Cortex-M4, 512KB Flash, 128KB RAM)", "cortex-m4", "STM32F411xE", "stm32f411xe.h", 0x08000000, 512 * 1024, 0x20000000, 128 * 1024);
            Add("stm32f429zi", "STM32F429ZI (Cortex-M4, 2048KB Flash, 192KB RAM)", "cortex-m4", "STM32F429xx", "stm32f429xx.h", 0x08000000, 2048 * 1024, 0x20000000, 192 * 1024);
            Add("stm32f446re", "STM32F446RE (Cortex-M4, 512KB Flash, 128KB RAM)", "cortex-m4", "STM32F446xx", "stm32f446xx.h", 0x08000000, 512 * 1024, 0x20000000, 128 * 1024);
            Add("stm32f746ng", "STM32F746NG (Cortex-M7, 1024KB Flash, 320KB RAM)", "cortex-m7", "STM32F746xx", "stm32f746xx.h", 0x08000000, 1024 * 1024, 0x20000000, 320 * 1024);
            Add("custom", "自定义 / 通用 Cortex-M（手动填写内核与内存）", "cortex-m3", "", "", 0x08000000, 64 * 1024, 0x20000000, 20 * 1024);
        }

        private static void Add(string id, string name, string cpu, string define, string header,
            long flashOrigin, long flashSize, long ramOrigin, long ramSize)
        {
            DevicePreset p = new DevicePreset();
            p.Id = id;
            p.Name = name;
            p.Cpu = cpu;
            p.Define = define;
            p.Header = header;
            p.FlashOrigin = flashOrigin;
            p.FlashSize = flashSize;
            p.RamOrigin = ramOrigin;
            p.RamSize = ramSize;
            Presets.Add(p);
        }

        public static DevicePreset Find(string idOrName)
        {
            if (string.IsNullOrEmpty(idOrName)) return null;
            string key = idOrName.Trim().ToLowerInvariant();
            foreach (DevicePreset p in Presets)
            {
                if (p.Id == key) return p;
                if (p.Name.ToLowerInvariant() == key) return p;
            }
            // 允许用户写完整型号，例如 stm32f103c8t6 匹配 stm32f103c8
            DevicePreset best = null;
            foreach (DevicePreset p in Presets)
            {
                if (p.Id == "custom") continue;
                if (key.StartsWith(p.Id, StringComparison.Ordinal) && (best == null || p.Id.Length > best.Id.Length))
                    best = p;
            }
            return best;
        }

        public static DevicePreset Get(string idOrName)
        {
            DevicePreset p = Find(idOrName);
            if (p == null)
            {
                foreach (DevicePreset x in Presets)
                    if (x.Id == "custom") return x;
            }
            return p;
        }

        public static string NormalizeCpu(string cpu)
        {
            if (string.IsNullOrEmpty(cpu)) return "";
            string c = cpu.Trim().ToLowerInvariant();
            if (c == "m0" || c == "cortex-m0") return "cortex-m0";
            if (c == "m0+" || c == "m0plus" || c == "cortex-m0+" || c == "cortex-m0plus") return "cortex-m0plus";
            if (c == "m3" || c == "cortex-m3") return "cortex-m3";
            if (c == "m4" || c == "cortex-m4") return "cortex-m4";
            if (c == "m7" || c == "cortex-m7") return "cortex-m7";
            if (c == "m33" || c == "cortex-m33") return "cortex-m33";
            if (c.StartsWith("cortex-m", StringComparison.Ordinal)) return c;
            return c;
        }

        public static bool IsValidCpu(string cpu)
        {
            return cpu == "cortex-m0" || cpu == "cortex-m0plus" || cpu == "cortex-m3" ||
                   cpu == "cortex-m4" || cpu == "cortex-m7" || cpu == "cortex-m33";
        }

        public static readonly string[] KnownFpus = new string[]
        {
            "none", "fpv4-sp-d16", "fpv5-sp-d16", "fpv5-d16"
        };

        public static bool IsValidFpu(string fpu)
        {
            if (string.IsNullOrEmpty(fpu)) return true;
            foreach (string f in KnownFpus) if (f == fpu) return true;
            return false;
        }

        public static bool IsValidFloatAbi(string abi)
        {
            return abi == "soft" || abi == "softfp" || abi == "hard";
        }

        /// <summary>从 CMSIS 器件头文件中读取 *IRQn = n 列表：IRQ 序号 -> 中断处理函数名。</summary>
        public static SortedDictionary<int, string> ParseIrqs(string headerPath)
        {
            SortedDictionary<int, string> table = new SortedDictionary<int, string>();
            if (string.IsNullOrEmpty(headerPath) || !File.Exists(headerPath)) return table;
            string text;
            try { text = File.ReadAllText(headerPath); }
            catch { return table; }

            Regex re = new Regex(@"^\s*([A-Za-z_][A-Za-z0-9_]*)_IRQn\s*=\s*(-?\d+)\s*,", RegexOptions.Multiline);
            foreach (Match m in re.Matches(text))
            {
                int n;
                if (!int.TryParse(m.Groups[2].Value, out n)) continue;
                if (n < 0 || table.ContainsKey(n)) continue;
                table[n] = m.Groups[1].Value + "_IRQHandler";
            }
            return table;
        }

        private static readonly string[] BaseHandlerNames = new string[]
        {
            "NMI_Handler", "HardFault_Handler", "MemManage_Handler", "BusFault_Handler",
            "UsageFault_Handler", "SVC_Handler", "DebugMon_Handler", "PendSV_Handler", "SysTick_Handler"
        };

        public static bool HasFullExceptions(string cpu)
        {
            return cpu == "cortex-m3" || cpu == "cortex-m4" || cpu == "cortex-m7" || cpu == "cortex-m33";
        }

        /// <summary>生成带中断向量表的启动文件（startup.c）。</summary>
        public static string GenerateStartup(string cpu, SortedDictionary<int, string> irqs, int irqCount)
        {
            bool full = HasFullExceptions(cpu);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("/* 由 arm2hex 自动生成的启动文件，请勿手动修改。 */");
            sb.AppendLine("/* 如需自定义启动文件，请在界面/命令行关闭“自动生成启动文件”，并自行提供 Reset_Handler 与向量表。 */");
            sb.AppendLine("#include <stdint.h>");
            sb.AppendLine();
            sb.AppendLine("extern uint32_t _estack;");
            sb.AppendLine("extern uint32_t _sidata;");
            sb.AppendLine("extern uint32_t _sdata;");
            sb.AppendLine("extern uint32_t _edata;");
            sb.AppendLine("extern uint32_t _sbss;");
            sb.AppendLine("extern uint32_t _ebss;");
            sb.AppendLine("extern int main(void);");
            sb.AppendLine("void SystemInit(void);");
            sb.AppendLine();
            sb.AppendLine("void Default_Handler(void)");
            sb.AppendLine("{");
            sb.AppendLine("    while (1) { }");
            sb.AppendLine("}");
            sb.AppendLine();
            sb.AppendLine("__attribute__((weak)) void SystemInit(void) { }");
            sb.AppendLine();
            sb.AppendLine("void Reset_Handler(void)");
            sb.AppendLine("{");
            sb.AppendLine("#if defined(__ARM_FP)");
            sb.AppendLine("    /* 打开 FPU（CP10/CP11 全访问），仅在使用硬件浮点指令时有效 */");
            sb.AppendLine("    *(volatile uint32_t *)0xE000ED88UL |= (0xFUL << 20);");
            sb.AppendLine("    __asm__ __volatile__ (\"dsb 0xF\" ::: \"memory\");");
            sb.AppendLine("    __asm__ __volatile__ (\"isb 0xF\" ::: \"memory\");");
            sb.AppendLine("#endif");
            sb.AppendLine("    uint32_t *src = &_sidata;");
            sb.AppendLine("    uint32_t *dst = &_sdata;");
            sb.AppendLine("    while (dst < &_edata) { *dst++ = *src++; }");
            sb.AppendLine("    dst = &_sbss;");
            sb.AppendLine("    while (dst < &_ebss) { *dst++ = 0; }");
            sb.AppendLine("    SystemInit();");
            sb.AppendLine("    (void)main();");
            sb.AppendLine("    while (1) { }");
            sb.AppendLine("}");
            sb.AppendLine();

            // 弱定义的系统异常处理函数
            List<string> weak = new List<string>();
            weak.Add("NMI_Handler");
            weak.Add("HardFault_Handler");
            if (full)
            {
                weak.Add("MemManage_Handler");
                weak.Add("BusFault_Handler");
                weak.Add("UsageFault_Handler");
                weak.Add("DebugMon_Handler");
            }
            weak.Add("SVC_Handler");
            weak.Add("PendSV_Handler");
            weak.Add("SysTick_Handler");

            List<string> irqHandlers = new List<string>();
            int maxIrq = -1;
            foreach (KeyValuePair<int, string> kv in irqs)
            {
                if (kv.Key > maxIrq) maxIrq = kv.Key;
            }
            if (irqCount - 1 > maxIrq) maxIrq = irqCount - 1;

            for (int n = 0; n <= maxIrq; n++)
            {
                string name;
                if (irqs.TryGetValue(n, out name) && !weak.Contains(name)) weak.Add(name);
            }

            foreach (string h in weak)
            {
                if (h == "SVC_Handler")
                    sb.AppendLine("void SVC_Handler(void) __attribute__((weak, alias(\"Default_Handler\")));");
                else
                    sb.AppendLine("void " + h + "(void) __attribute__((weak, alias(\"Default_Handler\")));");
            }
            sb.AppendLine();
            sb.AppendLine("typedef void (*pfn_vector)(void);");
            sb.AppendLine();
            sb.AppendLine("__attribute__((section(\".isr_vector\"), used))");
            sb.AppendLine("const pfn_vector g_vectors[] =");
            sb.AppendLine("{");

            // 第 0~15 项：初始 MSP 与系统异常
            sb.AppendLine("    (pfn_vector)&_estack,          /* 0x00  Initial MSP */");
            sb.AppendLine("    Reset_Handler,                 /* 0x04  Reset */");
            sb.AppendLine("    NMI_Handler,                   /* 0x08  NMI */");
            sb.AppendLine("    HardFault_Handler,             /* 0x0C  HardFault */");
            if (full)
            {
                sb.AppendLine("    MemManage_Handler,             /* 0x10  MemManage */");
                sb.AppendLine("    BusFault_Handler,              /* 0x14  BusFault */");
                sb.AppendLine("    UsageFault_Handler,            /* 0x18  UsageFault */");
            }
            else
            {
                sb.AppendLine("    0,                             /* 0x10  Reserved */");
                sb.AppendLine("    0,                             /* 0x14  Reserved */");
                sb.AppendLine("    0,                             /* 0x18  Reserved */");
            }
            sb.AppendLine("    0, 0, 0, 0,                    /* 0x1C ~ 0x28 Reserved */");
            sb.AppendLine("    SVC_Handler,                   /* 0x2C  SVCall */");
            if (full) sb.AppendLine("    DebugMon_Handler,              /* 0x30  DebugMonitor */");
            else sb.AppendLine("    0,                             /* 0x30  Reserved */");
            sb.AppendLine("    0,                             /* 0x34  Reserved */");
            sb.AppendLine("    PendSV_Handler,                /* 0x38  PendSV */");
            sb.AppendLine("    SysTick_Handler,               /* 0x3C  SysTick */");

            for (int n = 0; n <= maxIrq; n++)
            {
                string name;
                if (irqs.TryGetValue(n, out name))
                    sb.AppendLine("    " + name + ", /* IRQ " + n + " */");
                else
                    sb.AppendLine("    0, /* IRQ " + n + " (Reserved) */");
            }
            sb.AppendLine("};");
            sb.AppendLine();
            return sb.ToString();
        }

        /// <summary>生成链接脚本，把 Flash / RAM 布局、栈堆保留区写进去。</summary>
        public static string GenerateLinkerScript(long flashOrigin, long flashSize, long ramOrigin, long ramSize,
            long stackSize, long heapSize)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("/* 由 arm2hex 自动生成的链接脚本，请勿手动修改。 */");
            sb.AppendLine("ENTRY(Reset_Handler)");
            sb.AppendLine();
            sb.AppendLine("MEMORY");
            sb.AppendLine("{");
            sb.AppendLine(string.Format("  FLASH (rx)  : ORIGIN = 0x{0:X8}, LENGTH = 0x{1:X}", flashOrigin, flashSize));
            sb.AppendLine(string.Format("  RAM   (rwx) : ORIGIN = 0x{0:X8}, LENGTH = 0x{1:X}", ramOrigin, ramSize));
            sb.AppendLine("}");
            sb.AppendLine();
            sb.AppendLine("_estack = ORIGIN(RAM) + LENGTH(RAM);");
            sb.AppendLine();
            sb.AppendLine("SECTIONS");
            sb.AppendLine("{");
            sb.AppendLine("  .isr_vector :");
            sb.AppendLine("  {");
            sb.AppendLine("    . = ALIGN(4);");
            sb.AppendLine("    KEEP(*(.isr_vector))");
            sb.AppendLine("    . = ALIGN(4);");
            sb.AppendLine("  } > FLASH");
            sb.AppendLine();
            sb.AppendLine("  .text :");
            sb.AppendLine("  {");
            sb.AppendLine("    . = ALIGN(4);");
            sb.AppendLine("    *(.text)");
            sb.AppendLine("    *(.text*)");
            sb.AppendLine("    *(.rodata)");
            sb.AppendLine("    *(.rodata*)");
            sb.AppendLine("    *(.glue_7)");
            sb.AppendLine("    *(.glue_7t)");
            sb.AppendLine("    *(.eh_frame)");
            sb.AppendLine("    KEEP(*(.init))");
            sb.AppendLine("    KEEP(*(.fini))");
            sb.AppendLine("    . = ALIGN(4);");
            sb.AppendLine("    _etext = .;");
            sb.AppendLine("  } > FLASH");
            sb.AppendLine();
            sb.AppendLine("  .ARM.extab :");
            sb.AppendLine("  {");
            sb.AppendLine("    *(.ARM.extab* .gnu.linkonce.armextab.*)");
            sb.AppendLine("  } > FLASH");
            sb.AppendLine();
            sb.AppendLine("  .ARM.exidx :");
            sb.AppendLine("  {");
            sb.AppendLine("    __exidx_start = .;");
            sb.AppendLine("    *(.ARM.exidx* .gnu.linkonce.armexidx.*)");
            sb.AppendLine("    __exidx_end = .;");
            sb.AppendLine("  } > FLASH");
            sb.AppendLine();
            sb.AppendLine("  .preinit_array :");
            sb.AppendLine("  {");
            sb.AppendLine("    PROVIDE_HIDDEN (__preinit_array_start = .);");
            sb.AppendLine("    KEEP (*(.preinit_array*))");
            sb.AppendLine("    PROVIDE_HIDDEN (__preinit_array_end = .);");
            sb.AppendLine("  } > FLASH");
            sb.AppendLine();
            sb.AppendLine("  .init_array :");
            sb.AppendLine("  {");
            sb.AppendLine("    PROVIDE_HIDDEN (__init_array_start = .);");
            sb.AppendLine("    KEEP (*(SORT(.init_array.*)))");
            sb.AppendLine("    KEEP (*(.init_array*))");
            sb.AppendLine("    PROVIDE_HIDDEN (__init_array_end = .);");
            sb.AppendLine("  } > FLASH");
            sb.AppendLine();
            sb.AppendLine("  .fini_array :");
            sb.AppendLine("  {");
            sb.AppendLine("    PROVIDE_HIDDEN (__fini_array_start = .);");
            sb.AppendLine("    KEEP (*(SORT(.fini_array.*)))");
            sb.AppendLine("    KEEP (*(.fini_array*))");
            sb.AppendLine("    PROVIDE_HIDDEN (__fini_array_end = .);");
            sb.AppendLine("  } > FLASH");
            sb.AppendLine();
            sb.AppendLine("  _sidata = LOADADDR(.data);");
            sb.AppendLine();
            sb.AppendLine("  .data :");
            sb.AppendLine("  {");
            sb.AppendLine("    . = ALIGN(4);");
            sb.AppendLine("    _sdata = .;");
            sb.AppendLine("    *(.data)");
            sb.AppendLine("    *(.data*)");
            sb.AppendLine("    . = ALIGN(4);");
            sb.AppendLine("    _edata = .;");
            sb.AppendLine("  } > RAM AT > FLASH");
            sb.AppendLine();
            sb.AppendLine("  .bss :");
            sb.AppendLine("  {");
            sb.AppendLine("    . = ALIGN(4);");
            sb.AppendLine("    _sbss = .;");
            sb.AppendLine("    __bss_start__ = _sbss;");
            sb.AppendLine("    *(.bss)");
            sb.AppendLine("    *(.bss*)");
            sb.AppendLine("    *(COMMON)");
            sb.AppendLine("    . = ALIGN(4);");
            sb.AppendLine("    _ebss = .;");
            sb.AppendLine("    __bss_end__ = _ebss;");
            sb.AppendLine("  } > RAM");
            sb.AppendLine();
            sb.AppendLine("  ._user_heap_stack :");
            sb.AppendLine("  {");
            sb.AppendLine("    . = ALIGN(8);");
            sb.AppendLine("    PROVIDE ( end = . );");
            sb.AppendLine("    PROVIDE ( _end = . );");
            sb.AppendLine(string.Format("    . = . + 0x{0:X};   /* 最小堆 */", heapSize));
            sb.AppendLine(string.Format("    . = . + 0x{0:X};   /* 最小栈 */", stackSize));
            sb.AppendLine("    . = ALIGN(8);");
            sb.AppendLine("  } > RAM");
            sb.AppendLine("}");
            sb.AppendLine();
            return sb.ToString();
        }

        public static int CountIrqs(string headerPath)
        {
            return ParseIrqs(headerPath).Count;
        }
    }
}
