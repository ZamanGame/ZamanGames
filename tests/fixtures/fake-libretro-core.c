/*
 * A fake libretro core, built only to test the frontend.
 *
 * It implements the ABI and does nothing else: no emulation, no game. Its purpose is to record
 * exactly what the frontend answered when it was asked for buttons, sound and timing, so a test
 * can compare the frontend's answers with what it was told to report. It is never shipped and is
 * never a substitute for a real core in an acceptance run.
 *
 * Build (Linux):  gcc -shared -fPIC -O1 -o fake_libretro.so fake-libretro-core.c
 */
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>
#include <string.h>

#define EXPORT __attribute__((visibility("default")))

#define RETRO_ENVIRONMENT_GET_INPUT_BITMASKS 51

typedef bool (*retro_environment_t)(unsigned cmd, void *data);
typedef void (*retro_video_refresh_t)(const void *data, unsigned width, unsigned height, size_t pitch);
typedef void (*retro_audio_sample_t)(int16_t left, int16_t right);
typedef size_t (*retro_audio_sample_batch_t)(const int16_t *data, size_t frames);
typedef void (*retro_input_poll_t)(void);
typedef int16_t (*retro_input_state_t)(unsigned port, unsigned device, unsigned index, unsigned id);

struct retro_game_info {
   const char *path;
   const void *data;
   size_t size;
   const char *meta;
};

struct retro_game_geometry {
   unsigned base_width;
   unsigned base_height;
   unsigned max_width;
   unsigned max_height;
   float aspect_ratio;
};

struct retro_system_timing {
   double fps;
   double sample_rate;
};

struct retro_system_av_info {
   struct retro_game_geometry geometry;
   struct retro_system_timing timing;
};

struct retro_system_info {
   const char *library_name;
   const char *library_version;
   const char *valid_extensions;
   bool need_fullpath;
   bool block_extract;
};

static retro_environment_t env_cb;
static retro_video_refresh_t video_cb;
static retro_audio_sample_t audio_cb;
static retro_audio_sample_batch_t audio_batch_cb;
static retro_input_poll_t input_poll_cb;
static retro_input_state_t input_state_cb;

static unsigned g_input_polls;
static unsigned g_frames;
static unsigned long g_audio_frames;
static unsigned g_audio_single_calls;
static uint16_t g_buttons_from_ids;
static uint16_t g_buttons_from_mask;
static bool g_frontend_supports_bitmasks;

EXPORT unsigned fakecore_input_polls(void) { return g_input_polls; }
EXPORT unsigned fakecore_frames(void) { return g_frames; }
EXPORT unsigned long fakecore_audio_frames(void) { return g_audio_frames; }
EXPORT unsigned fakecore_audio_single_calls(void) { return g_audio_single_calls; }
EXPORT unsigned fakecore_buttons_from_ids(void) { return g_buttons_from_ids; }
EXPORT unsigned fakecore_buttons_from_mask(void) { return g_buttons_from_mask; }
EXPORT unsigned fakecore_supports_bitmasks(void) { return g_frontend_supports_bitmasks ? 1u : 0u; }

EXPORT unsigned retro_api_version(void) { return 1; }

EXPORT void retro_get_system_info(struct retro_system_info *info)
{
   memset(info, 0, sizeof(*info));
   info->library_name = "FakeFrontendTestCore";
   info->library_version = "1.0";
   info->valid_extensions = "fake";
   info->need_fullpath = true;
   info->block_extract = false;
}

EXPORT void retro_get_system_av_info(struct retro_system_av_info *info)
{
   memset(info, 0, sizeof(*info));
   info->geometry.base_width = 240;
   info->geometry.base_height = 160;
   info->geometry.max_width = 240;
   info->geometry.max_height = 160;
   info->geometry.aspect_ratio = 1.5f;
   info->timing.fps = 59.7275;
   info->timing.sample_rate = 32768.0;
}

EXPORT void retro_set_environment(retro_environment_t cb) { env_cb = cb; }
EXPORT void retro_set_video_refresh(retro_video_refresh_t cb) { video_cb = cb; }
EXPORT void retro_set_audio_sample(retro_audio_sample_t cb) { audio_cb = cb; }
EXPORT void retro_set_audio_sample_batch(retro_audio_sample_batch_t cb) { audio_batch_cb = cb; }
EXPORT void retro_set_input_poll(retro_input_poll_t cb) { input_poll_cb = cb; }
EXPORT void retro_set_input_state(retro_input_state_t cb) { input_state_cb = cb; }
EXPORT void retro_set_controller_port_device(unsigned port, unsigned device) { (void)port; (void)device; }

EXPORT void retro_init(void)
{
   if (env_cb)
      g_frontend_supports_bitmasks = env_cb(RETRO_ENVIRONMENT_GET_INPUT_BITMASKS, NULL);
}

EXPORT void retro_deinit(void) { }

EXPORT bool retro_load_game(const struct retro_game_info *game) { return game != NULL && game->path != NULL; }
EXPORT void retro_unload_game(void) { }
EXPORT void retro_reset(void) { }
EXPORT unsigned retro_get_region(void) { return 0; }
EXPORT size_t retro_serialize_size(void) { return 0; }

EXPORT void retro_run(void)
{
   static uint16_t pixels[8] = { 0xF800, 0x07E0, 0x001F, 0xFFFF, 0x0000, 0x0000, 0x0000, 0x0000 };
   static int16_t samples[735 * 2];

   if (input_poll_cb)
      input_poll_cb();

   g_input_polls++;

   g_buttons_from_ids = 0;
   if (input_state_cb)
   {
      for (unsigned id = 0; id < 16; id++)
      {
         if (input_state_cb(0, 1, 0, id) != 0)
            g_buttons_from_ids |= (uint16_t)(1u << id);
      }

      g_buttons_from_mask = (uint16_t)input_state_cb(0, 1, 0, 256);
   }

   if (video_cb)
      video_cb(pixels, 4, 2, 8);

   if (audio_batch_cb)
      g_audio_frames += (unsigned long)audio_batch_cb(samples, 735);

   if (audio_cb)
   {
      audio_cb(1, 2);
      g_audio_single_calls++;
   }

   g_frames++;
}
