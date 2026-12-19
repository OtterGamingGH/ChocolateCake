#pragma once

// User files keep their 01.01–01.17 paths. Neither release archive owns saves.
#define EVOLVED_DATA "ux0:data/Evolved"
#if defined(__vita__) || defined(CC_EXTERNAL_DATA)
#define CC_CONTENT EVOLVED_DATA "/Content"
#define CC_ASSETS CC_CONTENT
#define CC_RUNTIME EVOLVED_DATA "/Runtime"
#else
// The conventional desktop package uses its own Mono and linked data files.
#define CC_CONTENT EVOLVED_DATA
#define CC_ASSETS "app0:/sce_sys"
#endif
#define CC_FRONTEND CC_ASSETS "/frontend"
#ifndef CC_MEDIA
#define CC_MEDIA CC_ASSETS "/media"
#endif
