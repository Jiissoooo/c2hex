/* Keil C51 风格的 LED 闪烁示例（STC89C52 / 8051） */
#include <reg52.h>

sbit LED = P1^0;

bit flag;
unsigned char data counter;
unsigned char xdata xbuf[4];
unsigned char code table[] = {0xC0, 0xF9, 0xA4, 0xB0};

void delay(unsigned int ms)
{
    unsigned int i;
    for (i = 0; i < ms; i++);
}

void timer0_isr(void) interrupt 1 using 1
{
    TH0 = 0xFC;
    TL0 = 0x18;
    flag = !flag;
}

void main(void)
{
    unsigned char i;
    P1 = 0xFE;
    TMOD = 0x01;
    TH0 = 0xFC;
    TL0 = 0x18;
    ET0 = 1;
    EA = 1;
    TR0 = 1;

    while (1)
    {
        for (i = 0; i < 4; i++)
        {
            P0 = table[i];
            delay(200);
        }
        if (flag)
        {
            LED = !LED;
            flag = 0;
        }
    }
}
