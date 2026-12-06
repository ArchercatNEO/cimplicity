#include "z264.h"

#include <stdio.h>

void z264_encode() {
#ifdef FEATURE_X86_ASM
    printf("Encoding into the Complex Plane with X86 intrinsics.\n");
#elif FEATURE_ARM64_ASM
    printf("Encoding into the Complex Plane with ARM64 intrinsics.\n");
#else
    printf("Encoding into the Complex Plane the slow software way.\n");
#endif
}

void z264_decode() {
#ifdef FEATURE_X86_ASM
    printf("Decoding from the Complex Plane with X86 intrinsics.\n");
#elif FEATURE_ARM64_ASM
    printf("Decoding from the Complex Plane with ARM64 intrinsics.\n");
#else
    printf("Decoding from the Complex Plane the slow software way.\n");
#endif
}