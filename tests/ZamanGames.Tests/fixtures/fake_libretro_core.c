/* A deliberately fake libretro core used only by the probe test: it answers the two calls a
   probe makes and does nothing else. It is not an emulator and runs no game. */
#include <stdint.h>
#include <stdbool.h>

struct retro_system_info {
    const char *library_name;
    const char *library_version;
    const char *valid_extensions;
    bool need_fullpath;
    bool block_extract;
};

unsigned retro_api_version(void) { return 1; }

void retro_get_system_info(struct retro_system_info *info) {
    info->library_name = "Zaman Test Core";
    info->library_version = "0.0.1";
    info->valid_extensions = "gba|gb";
    info->need_fullpath = false;
    info->block_extract = true;
}
