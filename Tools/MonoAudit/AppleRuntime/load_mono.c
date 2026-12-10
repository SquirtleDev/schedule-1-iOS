#include <dlfcn.h>
#include <stdio.h>

int main(int argc, char **argv)
{
    if (argc != 2)
        return 2;
    void *runtime = dlopen(argv[1], RTLD_NOW | RTLD_LOCAL);
    if (!runtime) {
        fprintf(stderr, "Could not load stock macOS Mono: %s\n", dlerror());
        return 1;
    }

    char *(*get_build_info)(void) = dlsym(runtime, "mono_get_runtime_build_info");
    void (*free_mono)(void *) = dlsym(runtime, "mono_free");
    void *jit_init = dlsym(runtime, "mono_jit_init_version");
    void *assembly_open = dlsym(runtime, "mono_domain_assembly_open");
    if (!get_build_info || !free_mono || !jit_init || !assembly_open) {
        fputs("Missing a stock Mono embedding export.\n", stderr);
        return 1;
    }
    char *version = get_build_info();
    if (!version)
        return 1;
    printf("Stock ARM64 macOS Mono loaded and reports %s\n", version);
    free_mono(version);
    dlclose(runtime);
    return 0;
}
