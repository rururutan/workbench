#include "fmopna_rom.h"
#include <stdio.h>

int main()
{
  FILE *fp = fopen("ym2608_adpcm_rom.bin", "wb");
  if (fp == NULL) {
    printf("file not open\n");
    return -1;
  }

  for (int i=0; i<sizeof(rss_rom); i++) {
    unsigned char data = rss_rom[i];
    unsigned char data_l =  data >> 4;
    data <<= 4;
    data += data_l;
    fwrite(&data, 1, 1, fp);
  }

  fclose(fp);

  return 0;
}
