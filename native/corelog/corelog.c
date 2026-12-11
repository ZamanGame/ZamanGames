/*
 * A log callback a libretro core can call with printf-style arguments.
 *
 * A core's retro_log_printf_t is a C variadic function. Managed code receives the arguments as an
 * opaque register or stack slot and cannot walk them, so every message arrived as its bare format
 * string ("%s") and the core's own words were lost. This shim is the callback itself: it is real C,
 * so it can hand the va_list to vsnprintf and pass the finished sentence back to the frontend.
 *
 * Built by the Windows CI job with the compiler that is already on the runner, and loaded by the
 * frontend when it is present. Without it the frontend keeps its own callback and says so.
 */
#include <stdarg.h>
#include <stdio.h>
#include <stddef.h>

#if defined(_WIN32)
#define ZAMAN_EXPORT __declspec(dllexport)
#else
#define ZAMAN_EXPORT __attribute__((visibility("default")))
#endif

/* Set once by the frontend: receives the level and the finished text. */
typedef void (*zaman_log_sink)(unsigned int level, const char* text);

static zaman_log_sink sink = NULL;

ZAMAN_EXPORT void zaman_corelog_set_sink(zaman_log_sink target)
{
    sink = target;
}

/* The function pointer handed to the core as retro_log_printf_t. */
ZAMAN_EXPORT void zaman_corelog_printf(unsigned int level, const char* format, ...)
{
    char buffer[2048];
    va_list args;

    if (format == NULL) {
        return;
    }

    va_start(args, format);
    vsnprintf(buffer, sizeof(buffer), format, args);
    va_end(args);

    if (sink != NULL) {
        sink(level, buffer);
    }
}
