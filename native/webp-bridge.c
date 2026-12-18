#include "webp/decode.h"

/* Re-exports the official libwebp decoder so the plugin can load it without the Windows WebP codec. */

__declspec(dllexport) uint8_t* SI_WebPDecodeRGBA(const uint8_t* data, size_t data_size, int* width, int* height)
{
    return WebPDecodeRGBA(data, data_size, width, height);
}

__declspec(dllexport) void SI_WebPFree(void* ptr)
{
    WebPFree(ptr);
}
