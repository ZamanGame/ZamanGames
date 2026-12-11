/* A deliberately fake libretro core used only by the tests: it answers the calls a frontend
   makes, hands back one blank 320x240 frame per run and 16 audio frames, and does nothing else.
   It is not an emulator, it loads no game and it belongs to no system. */
#include <stdint.h>
#include <stdbool.h>
#include <stddef.h>

struct retro_system_info {
    const char *library_name;
    const char *library_version;
    const char *valid_extensions;
    bool need_fullpath;
    bool block_extract;
};

struct retro_game_info {
    const char *path;
    const void *data;
    size_t size;
    const char *meta;
};

typedef void (*retro_environment_t)(unsigned cmd, void *data);
typedef void (*retro_video_refresh_t)(const void *data, unsigned width, unsigned height, size_t pitch);
typedef void (*retro_audio_sample_t)(int16_t left, int16_t right);
typedef size_t (*retro_audio_sample_batch_t)(const int16_t *data, size_t frames);
typedef void (*retro_input_poll_t)(void);
typedef int16_t (*retro_input_state_t)(unsigned port, unsigned device, unsigned index, unsigned id);

static retro_environment_t environment_cb;
static retro_video_refresh_t video_cb;
static retro_audio_sample_batch_t audio_batch_cb;
static retro_input_poll_t input_poll_cb;
static uint8_t frame[320 * 240 * 2];

unsigned retro_api_version(void) { return 1; }

void retro_get_system_info(struct retro_system_info *info) {
    info->library_name = "Zaman Test Core";
    info->library_version = "0.0.1";
    info->valid_extensions = "gba|gb";
    info->need_fullpath = false;
    info->block_extract = true;
}

void retro_set_environment(retro_environment_t cb) { environment_cb = cb; }
void retro_set_video_refresh(retro_video_refresh_t cb) { video_cb = cb; }
void retro_set_audio_sample(retro_audio_sample_t cb) { (void)cb; }
void retro_set_audio_sample_batch(retro_audio_sample_batch_t cb) { audio_batch_cb = cb; }
void retro_set_input_poll(retro_input_poll_t cb) { input_poll_cb = cb; }
void retro_set_input_state(retro_input_state_t cb) { (void)cb; }

/* RETRO_ENVIRONMENT_SET_PIXEL_FORMAT = 10, RETRO_PIXEL_FORMAT_RGB565 = 2 */
void retro_init(void) {
    unsigned format = 2;
    if (environment_cb && environment_cb(10, &format)) {
        /* the frontend accepted RGB565, which is what the frame below is written in */
    }
}
void retro_deinit(void) { }

bool retro_load_game(const struct retro_game_info *game) { (void)game; return true; }
void retro_unload_game(void) { }

void retro_run(void) {
    /* A non-black frame, so a test can prove the bytes really travelled. */
    for (size_t i = 0; i < sizeof(frame); i++) frame[i] = (uint8_t)(i & 0xFF);
    if (input_poll_cb) input_poll_cb();
    if (video_cb) video_cb(frame, 320, 240, 320 * 2);
    if (audio_batch_cb) {
        int16_t samples[16 * 2] = {0};
        audio_batch_cb(samples, 16);
    }
}
