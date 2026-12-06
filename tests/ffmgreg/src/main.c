#include <stdio.h>

#ifdef FEATURE_DAV4D
#include <dav4d/dav4d.h>
#endif

#ifdef FEATURE_Z264
#include <z264/z264.h>
#endif

#include "codecs/av1.h"
#include "codecs/h264.h"
#include "codecs/h265.h"
#include "codecs/vp9.h"

int main(int argc, char **argv) {
    printf("Wasting your GPU with busywork\n");

#ifdef FEATURE_DAV4D
    dav4d_encode();
    dav4d_decode();
#endif

#ifdef FEATURE_Z264
    z264_encode();
    z264_decode();
#endif
    
    encode_h264();
    decode_h264();

    encode_h265();
    decode_h265();

    encode_vp9();
    decode_vp9();

    return 0;
}