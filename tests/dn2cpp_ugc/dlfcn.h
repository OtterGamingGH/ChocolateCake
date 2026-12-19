#ifndef CAKE_VITA_DLFCN_H
#define CAKE_VITA_DLFCN_H
#define RTLD_LAZY 1
#define RTLD_LOCAL 0
#ifdef __cplusplus
extern "C" {
#endif
void *dlopen(const char *, int);
void *dlsym(void *, const char *);
int dlclose(void *);
char *dlerror(void);
#ifdef __cplusplus
}
#endif
#endif
