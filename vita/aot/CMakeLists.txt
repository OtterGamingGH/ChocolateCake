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
target_link_libraries(cake-aot-vita -Wl,--start-group cake_generated dn2cpp_vita_runtime dn2cpp_vita_gc
    -Wl,--whole-archive pthread -Wl,--no-whole-archive vitaGL vitashark SceShaccCgExt mathneon z curl mbedtls mbedx509 mbedcrypto zstd
    kubridge_stub_weak taihen_stub SceKernelDmacMgr_stub SceLibKernel_stub SceKernelThreadMgr_stub
    SceSysmodule_stub SceAppMgr_stub SceRtc_stub SceDisplay_stub SceCtrl_stub SceTouch_stub
    SceShaccCg_stub SceGxm_stub SceCommonDialog_stub SceSysmem_stub SceKernelModulemgr_stub
    SceAppUtil_stub SceNpTrophy_stub SceAvPlayer_stub SceAudio_stub ScePgf_stub ScePower_stub
    SceNet_stub SceNetCtl_stub stdc++ m ${RADICAL_DN2CPP_SYSTEM_LIBS} -Wl,--end-group)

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
