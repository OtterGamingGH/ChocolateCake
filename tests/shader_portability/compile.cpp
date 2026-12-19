#include "openshacccg/compiler.h"
#include <cstring>
#include <fstream>
#include <iostream>
#include <vector>

int main(int argc, char **argv) {
    if (argc != 4 || (std::strcmp(argv[1], "vertex") && std::strcmp(argv[1], "fragment"))) {
        std::cerr << "usage: fixture-compile vertex|fragment input.spv output.gxp\n";
        return 2;
    }
    std::ifstream in(argv[2], std::ios::binary | std::ios::ate);
    const auto len = in.tellg();
    if (len < 20 || len > 16 * 1024 * 1024 || len % 4) {
        std::cerr << "invalid SPIR-V size\n"; return 2;
    }
    std::vector<uint32_t> words(static_cast<size_t>(len) / 4);
    in.seekg(0);
    if (!in.read(reinterpret_cast<char *>(words.data()), len) || words[0] != 0x07230203) {
        std::cerr << "invalid little-endian SPIR-V\n"; return 2;
    }
    VscSpirvRequest req{};
    req.words = words.data();
    req.word_count = words.size();
    req.entrypoint = "main";
    req.stage = !std::strcmp(argv[1], "vertex") ? VSC_STAGE_VERTEX : VSC_STAGE_FRAGMENT;
    VscCompileResult res{};
    int rc = vsc_compile_spirv(&req, &res);
    for (size_t i = 0; i < res.diagnostic_count; ++i)
        if (res.diagnostics[i].message) std::cerr << res.diagnostics[i].message << '\n';
    bool ok = !rc && res.gxp_data && res.gxp_size > 4 && !std::memcmp(res.gxp_data, "GXP\0", 4);
    if (ok) {
        std::ofstream out(argv[3], std::ios::binary);
        ok = static_cast<bool>(out.write(reinterpret_cast<char *>(res.gxp_data), res.gxp_size));
    }
    vsc_destroy_result(&req.allocator, &res);
    return ok ? 0 : 1;
}
