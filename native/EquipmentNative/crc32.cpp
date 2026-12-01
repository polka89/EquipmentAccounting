#include "crc32.h"

/// <summary>Calculates the standard reflected CRC-32 (IEEE 802.3).</summary>
uint32_t CalculateCRC32(const char* data)
{
    if (data == nullptr) return 0U;

    uint32_t crc = 0xFFFFFFFFU;
    while (*data != '\0')
    {
        crc ^= static_cast<uint8_t>(*data++);
        for (int bit = 0; bit < 8; ++bit)
        {
            const uint32_t mask = 0U - (crc & 1U);
            crc = (crc >> 1U) ^ (0xEDB88320U & mask);
        }
    }
    return crc ^ 0xFFFFFFFFU;
}
