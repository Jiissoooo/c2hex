/* STM32F103C8T6 (Blue Pill) LED 闪烁示例
 * 板载 LED 接在 PC13（低电平点亮）。
 * 编译：arm2hex.exe examples\stm32f103_blink.c --device stm32f103c8 -o blink.hex
 * 或双击“启动图形界面.cmd”后把本文件拖入窗口。
 */
#include "stm32f103xb.h"

static void delay(volatile unsigned int n)
{
    while (n-- > 0) { __asm__ __volatile__ ("nop"); }
}

int main(void)
{
    /* 打开 GPIOC 时钟 */
    RCC->APB2ENR |= RCC_APB2ENR_IOPCEN;

    /* PC13 配置为通用推挽输出，2MHz (MODE13=10, CNF13=00) */
    GPIOC->CRH &= ~(0xFUL << 20);
    GPIOC->CRH |=  (0x2UL << 20);

    while (1)
    {
        GPIOC->ODR ^= (1UL << 13);   /* 翻转 PC13 */
        delay(200000);
    }
}
