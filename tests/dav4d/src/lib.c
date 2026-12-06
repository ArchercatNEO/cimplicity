#include "dav4d.h"

#include <stdio.h>

void dav4d_encode() {
#ifdef FEATURE_X86_ASM
    printf("Encoding into the 4th Dimension with X86 intrinsics.\n");
#elif FEATURE_ARM64_ASM
    printf("Encoding into the 4th Dimension with ARM64 intrinsics.\n");
#else
    printf("Encoding into the 4th Dimension the slow software way.\n");
#endif
}

void dav4d_decode() {
#ifdef FEATURE_X86_ASM
    printf("Decoding from the 4th Dimension with X86 intrinsics.\n");
#elif FEATURE_ARM64_ASM
    printf("Decoding from the 4th Dimension with ARM64 intrinsics.\n");
#else
    printf("Decoding from the 4th Dimension the slow software way.\n");
#endif
}