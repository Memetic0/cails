#include "cails_linux.h"

int32_t cails_native_abi_version(void) {
    return 100;
}

int32_t cails_native_ping(int32_t value) {
    return value ^ 0xCA115;
}
