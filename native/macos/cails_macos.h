#ifndef CAILS_MACOS_H
#define CAILS_MACOS_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

int32_t cails_native_abi_version(void);
int32_t cails_native_ping(int32_t value);

#ifdef __cplusplus
}
#endif

#endif /* CAILS_MACOS_H */
