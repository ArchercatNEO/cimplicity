#include <stdio.h>

#include <dav1d/dav1d.h>

#include "codecs/av1.h"
#include "codecs/h264.h"
#include "codecs/h265.h"
#include "codecs/vp9.h"

int main(int argc, char **argv) {
    printf("Wasting your GPU with busywork\n");

    encode_av1();
#ifdef FEATURE_DAV1D
    decode_av1();
#else
    printf("You loser can't even download an AV1 decoder.\n");
#endif
    
    encode_h264();
    decode_h264();

    encode_h265();
    decode_h265();

    encode_vp9();
    decode_vp9();

    return 0;
}