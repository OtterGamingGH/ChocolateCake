cmake_minimum_required(VERSION 3.16)
if(NOT DEFINED CMAKE_TOOLCHAIN_FILE)
    set(CMAKE_TOOLCHAIN_FILE "$ENV{VITASDK}/share/vita.toolchain.cmake" CACHE PATH "VitaSDK toolchain")
endif()
project(chocolatecake_aot_vita C CXX ASM)
set(CMAKE_CXX_STANDARD 17)
set(CMAKE_C_EXTENSIONS ON)
get_filename_component(CAKE_SOURCE "${CMAKE_CURRENT_LIST_DIR}/../.." ABSOLUTE)
set(VITA_DIR "${CAKE_SOURCE}/vita")
set(STAGE "" CACHE PATH "Complete Vita data stage with plugin, compact art, and Mono data pack manifest")
set(CAKE_TOOLCHAIN "" CACHE PATH "Existing ChocolateCake Vita dependency bundle with vitaGL")
set(GENERATED "" CACHE PATH "dn2cpp output for ChocolateCake Player")
foreach(required STAGE CAKE_TOOLCHAIN GENERATED DN2CPP_VITA_CMAKE)
    if(NOT ${required})
        message(FATAL_ERROR "${required} must name the corresponding private build input")
    endif()
endforeach()
find_package(Python3 REQUIRED COMPONENTS Interpreter)
file(STRINGS "${GENERATED}/generated.h" cc_plague_payload_layout
    LIMIT_INPUT 4096 LIMIT_COUNT 1 REGEX "^#define CC_PLAGUE_ARM_PAYLOAD_LAYOUT 1$")
if(NOT cc_plague_payload_layout)
    message(FATAL_ERROR "Regenerate ChocolateCake AOT output with tools/dn2cpp.sh for the ARM PlagueExternal data layout")
endif()
file(COPY "${STAGE}/vita-compact/menu_index.h" DESTINATION "${CMAKE_CURRENT_BINARY_DIR}")
execute_process(COMMAND "${Python3_EXECUTABLE}" "${CAKE_SOURCE}/tools/vita_package.py"
    "${STAGE}" "${CMAKE_CURRENT_BINARY_DIR}" RESULT_VARIABLE stage_rc OUTPUT_VARIABLE pack_version
    OUTPUT_STRIP_TRAILING_WHITESPACE)
if(NOT stage_rc EQUAL 0)
    message(FATAL_ERROR "Could not derive the matching external data manifest")
endif()
execute_process(COMMAND tar -xOf "${CAKE_TOOLCHAIN}/licenses/vitaGL-76f43e6-source.tar.xz"
    vitaGL-76f43e6/source/vitaGL.h OUTPUT_FILE "${CMAKE_CURRENT_BINARY_DIR}/vitaGL.h"
    RESULT_VARIABLE vita_gl_rc)
if(NOT vita_gl_rc EQUAL 0)
    message(FATAL_ERROR "Could not read the pinned open vitaGL header")
endif()
include_directories(BEFORE "${CAKE_SOURCE}/tests/dn2cpp_vita_fixture")
add_compile_definitions(GC_NO_DLOPEN=1)
include("${DN2CPP_VITA_CMAKE}" REQUIRED)
# ChocolateCake transpiles Unix CoreLib, unlike the default Vita runtime
# configuration. Preserve its separators until the native file boundary.
set(system_io_source "${DN2CPP_ROOT}/runtime/core/intrinsics/dn2cpp_system_io.cpp")
include("${CMAKE_CURRENT_LIST_DIR}/check_unix_paths.cmake")
cc_require_vita_unix_paths("${system_io_source}")
set_property(SOURCE "${system_io_source}"
    APPEND PROPERTY COMPILE_DEFINITIONS CC_DN2CPP_VITA_UNIX_PATHS=1)
include("${CMAKE_CURRENT_LIST_DIR}/check_campaign_roots.cmake")
cc_require_campaign_roots("${GENERATED}/generated.h")
radical_dn2cpp_generated(cake_generated "${GENERATED}")
set(common "$ENV{VITASDK}/share/gcc-arm-vita-eabi/samples/common")
file(STRINGS "${GENERATED}/generated.h" declaration REGEX "^int32_t Player_Main_m[0-9]+\\(" LIMIT_COUNT 1)
string(REGEX MATCH "Player_Main_m[0-9]+" entry "${declaration}")
if(NOT entry)
    message(FATAL_ERROR "Emitted Player.Main not found")
endif()
add_executable(cake-aot-vita "${VITA_DIR}/main.c" "${VITA_DIR}/runtime.c" "${VITA_DIR}/vm_aot.cpp"
    "${VITA_DIR}/check_data.c" "${VITA_DIR}/intro.c" "${VITA_DIR}/trophies.c" "${VITA_DIR}/profile.c"
    "${VITA_DIR}/name_input.c" "${VITA_DIR}/frontend.c" "${VITA_DIR}/menu_assets.c"
    "${VITA_DIR}/graphics.c" "${VITA_DIR}/audio.c" "${VITA_DIR}/font.c"
    "${common}/debugScreen.c" "${STAGE}/plugin/translated.c"
    "${CAKE_SOURCE}/hybrid/latch.cpp" "${CAKE_SOURCE}/hybrid/input/input.cpp" "${CAKE_SOURCE}/hybrid/core/log.cpp")
# The game emits the Unix CoreLib PAL ABI even on Vita. Use the platform
# file/errno adapter and the pinned portable digest shim over real entropy.
target_sources(cake-aot-vita PRIVATE "${VITA_DIR}/system_native_vita.cpp"
    "${DN2CPP_ROOT}/runtime/core/intrinsics/dn2cpp_openssl_crypto_digest.cpp")
# The port compiles its local hybrid input implementation, not Radical's
# upstream input implementation; declarations must come from the same API.
target_include_directories(cake-aot-vita BEFORE PRIVATE "${CAKE_SOURCE}/hybrid")
target_include_directories(cake-aot-vita PRIVATE ${RADICAL_DN2CPP_INCLUDES}
    "${CMAKE_CURRENT_BINARY_DIR}" "${STAGE}" "${CAKE_SOURCE}/plugin" "${common}")
set_property(TARGET cake-aot-vita PROPERTY CXX_STANDARD 20)
target_compile_definitions(cake-aot-vita PRIVATE ${RADICAL_DN2CPP_DEFINES}
    CC_AOT=1 "CC_AOT_ENTRY=${entry}" CC_RADICAL=1 CC_REQUIRE_CAPUNLOCKER=0 "CC_PACK_VERSION=\"${pack_version}\"")
target_compile_options(cake-aot-vita PRIVATE -O1 -fno-short-enums -ffunction-sections -fdata-sections -ffp-contract=off)
target_link_directories(cake-aot-vita PRIVATE "${CAKE_TOOLCHAIN}/lib")
target_link_options(cake-aot-vita PRIVATE ${RADICAL_DN2CPP_LINK_OPTIONS}
    "-Wl,--wrap=_Z22dn2cpp_pinvoke_resolvePKcS0_S0_ii")
# Use the same frame/phase counters as the Mono Vita build, with native GC
# counters. Keep instrumentation out of the default gameplay package.
# The original Save/Load art needs three 4 MiB pages plus font textures.
set(CC_NGUI_TEXTURE_MIB "13" CACHE STRING "NGUI texture cache budget in MiB (8-16)")
if(NOT CC_NGUI_TEXTURE_MIB MATCHES "^([89]|1[0-6])$")
    message(FATAL_ERROR "CC_NGUI_TEXTURE_MIB must be 8–16")
endif()
target_compile_definitions(cake-aot-vita PRIVATE CC_NGUI_TEXTURE_MIB=${CC_NGUI_TEXTURE_MIB})
option(CC_NGUI_LOSSLESS_LA "Store verified grayscale-alpha NGUI pages losslessly at 16 bpp" ON)
if(CC_NGUI_LOSSLESS_LA)
    target_compile_definitions(cake-aot-vita PRIVATE CC_NGUI_LOSSLESS_LA=1)
endif()
option(CC_PROFILE "Log diagnostic frame, render and audio counters" OFF)
if(CC_PROFILE)
    target_compile_definitions(cake-aot-vita PRIVATE CC_PROFILE=1)
    target_link_options(cake-aot-vita PRIVATE "-Wl,--wrap=fread")
endif()
target_link_libraries(cake-aot-vita -Wl,--start-group cake_generated dn2cpp_vita_runtime dn2cpp_vita_gc
    -Wl,--whole-archive pthread -Wl,--no-whole-archive vitaGL vitashark SceShaccCgExt mathneon z curl mbedtls mbedx509 mbedcrypto zstd
    kubridge_stub_weak taihen_stub SceKernelDmacMgr_stub SceLibKernel_stub SceKernelThreadMgr_stub
    SceSysmodule_stub SceAppMgr_stub SceRtc_stub SceDisplay_stub SceCtrl_stub SceTouch_stub
    SceShaccCg_stub SceGxm_stub SceCommonDialog_stub SceSysmem_stub SceKernelModulemgr_stub
    SceAppUtil_stub SceNpTrophy_stub SceAvPlayer_stub SceAudio_stub ScePgf_stub ScePower_stub
    SceNet_stub SceNetCtl_stub stdc++ m ${RADICAL_DN2CPP_SYSTEM_LIBS} -Wl,--end-group)

# The backend is app-local and dynamically loaded only on a native intro
# failure. The default executable works without the separately built codec.
target_sources(cake-aot-vita PRIVATE "${VITA_DIR}/open_intro_vita.c")
target_compile_definitions(cake-aot-vita PRIVATE CC_SOFTWARE_INTRO=1)

# Same opt-in launch-only compiler as the Mono build. It does not replace
# vitaGL's SDK runtime compiler or change the game prerequisite.
set(CC_OPEN_LAUNCH_INPUTS "" CACHE PATH "Prepared open launch shader inputs, optional")
option(CC_OPEN_NV12 "Test the open screen shader with NV12 intro textures" OFF)
if(CC_OPEN_NV12 AND NOT CC_OPEN_LAUNCH_INPUTS)
    message(FATAL_ERROR "CC_OPEN_NV12 needs prepared CC_OPEN_LAUNCH_INPUTS")
endif()
if(CC_OPEN_LAUNCH_INPUTS)
    foreach(required libcc-open-vsc.a open_launch_spv.inc LICENSE.open-shacccg)
        if(NOT EXISTS "${CC_OPEN_LAUNCH_INPUTS}/${required}")
            message(FATAL_ERROR "Missing open launch shader input: ${required}")
        endif()
    endforeach()
    target_sources(cake-aot-vita PRIVATE "${VITA_DIR}/open_launch_draw.c" "${VITA_DIR}/open_launch_cache.cpp")
    target_include_directories(cake-aot-vita PRIVATE "${CC_OPEN_LAUNCH_INPUTS}")
    target_compile_definitions(cake-aot-vita PRIVATE CC_OPEN_LAUNCH_SHADER)
    if(CC_OPEN_NV12)
        target_compile_definitions(cake-aot-vita PRIVATE CC_OPEN_NV12_SHADER)
    endif()
    target_link_libraries(cake-aot-vita "${CC_OPEN_LAUNCH_INPUTS}/libcc-open-vsc.a")
endif()

# Optional, exact single-texture NGUI pair. Keeps the base game's module gate.
set(CC_OPEN_NGUI_INPUTS "" CACHE PATH "Locally compiled pinned exact NGUI GXP pair, optional")
option(CC_OPEN_TERRAIN "Experimental prelit terrain using the exact open NGUI pair" OFF)
if(CC_OPEN_TERRAIN AND NOT CC_OPEN_NGUI_INPUTS)
    message(FATAL_ERROR "CC_OPEN_TERRAIN requires CC_OPEN_NGUI_INPUTS")
endif()
if(CC_OPEN_NGUI_INPUTS)
    set(_pair "${CMAKE_CURRENT_BINARY_DIR}/open_ngui_pair.inc")
    file(REMOVE "${_pair}.tmp")
    execute_process(COMMAND "${Python3_EXECUTABLE}"
        "${CAKE_SOURCE}/tests/shader_portability/ngui_tint/embed_gxp.py"
        "${CC_OPEN_NGUI_INPUTS}" "${_pair}.tmp" RESULT_VARIABLE _ngui_rc)
    if(NOT _ngui_rc EQUAL 0)
        message(FATAL_ERROR "NGUI shader inputs do not match the pinned exact pair")
    endif()
    configure_file("${_pair}.tmp" "${_pair}" COPYONLY)
    file(REMOVE "${_pair}.tmp")
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS
        "${CC_OPEN_NGUI_INPUTS}/ngui.v.gxp" "${CC_OPEN_NGUI_INPUTS}/ngui.f.gxp"
        "${CAKE_SOURCE}/tests/shader_portability/ngui_tint/embed_gxp.py")
    target_sources(cake-aot-vita PRIVATE "${VITA_DIR}/open_ngui.c")
    target_compile_definitions(cake-aot-vita PRIVATE CC_OPEN_NGUI_SHADER)
    if(CC_OPEN_TERRAIN)
        target_sources(cake-aot-vita PRIVATE "${VITA_DIR}/open_terrain.c")
        target_compile_definitions(cake-aot-vita PRIVATE CC_OPEN_TERRAIN_SHADER)
    endif()
endif()

set(CC_OPEN_SOLID_GXP "" CACHE PATH "Prepared open solid shader GXP, optional")
if(CC_OPEN_SOLID_GXP)
    foreach(required solid.v.gxp solid.f.gxp LICENSE.open-shacccg)
        if(NOT EXISTS "${CC_OPEN_SOLID_GXP}/${required}")
            message(FATAL_ERROR "Missing open solid shader input: ${required}")
        endif()
    endforeach()
    if(NOT EXISTS "${STAGE}/licenses/open-shacccg-LICENSE")
        message(FATAL_ERROR "Add the open-shacccg license to the exact input stage before enabling the solid shader")
    endif()
    file(SHA256 "${CC_OPEN_SOLID_GXP}/LICENSE.open-shacccg" solid_notice)
    file(SHA256 "${STAGE}/licenses/open-shacccg-LICENSE" staged_solid_notice)
    if(NOT solid_notice STREQUAL staged_solid_notice)
        message(FATAL_ERROR "The staged license differs from the open solid shader's license")
    endif()
    set(solid_header "${CMAKE_CURRENT_BINARY_DIR}/open_solid.inc")
    set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS
        "${CC_OPEN_SOLID_GXP}/solid.v.gxp" "${CC_OPEN_SOLID_GXP}/solid.f.gxp"
        "${CAKE_SOURCE}/tools/prepare-open-solid.py")
    file(REMOVE "${solid_header}")
    execute_process(COMMAND "${Python3_EXECUTABLE}" "${CAKE_SOURCE}/tools/prepare-open-solid.py"
        "${CC_OPEN_SOLID_GXP}" "${solid_header}" RESULT_VARIABLE solid_rc)
    if(NOT solid_rc EQUAL 0)
        message(FATAL_ERROR "Could not prepare the exact open solid shader")
    endif()
    target_sources(cake-aot-vita PRIVATE "${VITA_DIR}/open_solid_draw.c")
    target_compile_definitions(cake-aot-vita PRIVATE CC_OPEN_SOLID_SHADER)
endif()
