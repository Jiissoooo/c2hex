/* SDCC 原生语法示例（无 Keil 兼容需求） */
#include <8051.h>

static void delay(unsigned int n)
{
    while (n--) ;
}

void timer0(void) __interrupt(1)
{
    P1_0 = !P1_0;
}

void main(void)
{
    TMOD = 0x02;
    TH0 = 0x06;
    TL0 = 0x06;
    ET0 = 1;
    EA = 1;
    TR0 = 1;
    while (1)
    {
        delay(1000);
    }
}
