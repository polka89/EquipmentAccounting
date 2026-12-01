#ifndef EQUIPMENT_NATIVE_CRC32_H
#define EQUIPMENT_NATIVE_CRC32_H

#include <stdint.h>

#if defined(_WIN32)
#  if defined(EQUIPMENT_NATIVE_EXPORTS)
#    define EQUIPMENT_NATIVE_API __declspec(dllexport)
#  else
#    define EQUIPMENT_NATIVE_API __declspec(dllimport)
#  endif
#else
#  define EQUIPMENT_NATIVE_API
#endif

#ifdef __cplusplus
extern "C" {
#endif

/// <summary>Calculates CRC32 of a null-terminated UTF-8 string.</summary>
EQUIPMENT_NATIVE_API uint32_t CalculateCRC32(const char* data);

#ifdef __cplusplus
}
#endif

#endif
