// SDLActivity loads libmain.so and runs SDL_main on SDL's own thread; this hands that thread to C#.
static void (*helio_main)(void);

__attribute__((visibility("default"))) void HelioSetMain(void (*main)(void)) { helio_main = main; }

__attribute__((visibility("default"))) int SDL_main(int argc, char *argv[])
{
    helio_main();
    return 0;
}
