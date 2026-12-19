"""Keep the three pinned PlagueExternal records on the original payload ABI.

The lifted single-player plugin expects byte offsets from the Windows x64
object payload, not from its C++ object header. An ARM type pointer is only
four bytes; without an aligned first field, the first 64-bit member can
insert padding inside the payload at a different offset than on x64.
"""
from pathlib import Path
import re
import sys

MARKER = "#define CC_PLAGUE_ARM_PAYLOAD_LAYOUT 1"
GUARD = "defined(__vita__) && UINTPTR_MAX == UINT32_MAX"
RECORDS = {
    "SPDiseaseData": ("id", {"_evoPoints": 4, "totalInfected": 520,
                            "globalBaseInfluence": 1564}),
    "SPLocalDiseaseData": ("countryNumber", {"diseaseID": 4,
                            "killedPopulation": 8, "_controlledInfected": 16,
                            "actualBaseInfluence": 600}),
    "SPCountryData": ("countryNumber", {"currentPopulation": 16,
                                       "originalPopulation": 24}),
}
OLD_CALL = "dn2cpp_pinned_data_addr("
NEW_CALL = "cc_plague_pinned_payload("


def adapt_header(header: str) -> str:
    if MARKER in header:
        raise ValueError("use fresh dn2cpp output for the payload adapter")
    assertions = []
    for name, (first, offsets) in RECORDS.items():
        opening = rf"(struct t_{name} : Dn2CppObject\s*\{{\n)(\s*int32_t f_{first};)"
        # Align the beginning rather than packing the class. Its int64/double
        # fields stay naturally aligned for all generated reads and refs.
        header, count = re.subn(
            opening, lambda m: m[1] + f"#if {GUARD}\n    alignas(8)\n#endif\n"
            + m[2], header,
        )
        if count != 1:
            raise ValueError(f"{name} has no unique supported first field")
        assertions.append(f"static_assert(offsetof(t_{name}, f_{first}) == 8);")
        for field, offset in offsets.items():
            assertions.append(
                f"static_assert(offsetof(t_{name}, f_{field}) - "
                f"offsetof(t_{name}, f_{first}) == {offset});"
            )
    # Rewrite only generated call sites. Other GCHandle behavior falls back
    # to the original runtime helper, including arrays and strings.
    header = header.replace(OLD_CALL, NEW_CALL)
    anchor = "extern const Dn2CppTypeInfo ti_SPDiseaseData;"
    if header.count(anchor) != 1:
        raise ValueError("no unique generated PlagueExternal metadata anchor")
    adapter = [f"#if {GUARD}", '#pragma GCC diagnostic push',
               '#pragma GCC diagnostic ignored "-Winvalid-offsetof"']
    adapter.extend(assertions)
    adapter.extend(["#pragma GCC diagnostic pop", "#endif"])
    adapter.extend(f"extern const Dn2CppTypeInfo ti_{name};" for name in RECORDS)
    adapter.extend(["inline void* cc_plague_pinned_payload(Dn2CppObject* object) {",
                    f"#if {GUARD}", "    if (object != nullptr) {"])
    for name, (first, _) in RECORDS.items():
        adapter.append(f"        if (object->type == &ti_{name})")
        adapter.append(f"            return &static_cast<t_{name}*>(object)->f_{first};")
    adapter.extend(["    }", "#endif", "    return dn2cpp_pinned_data_addr(object);",
                    "}", ""])
    return MARKER + "\n" + header.replace(anchor, "\n".join(adapter) + anchor, 1)


def apply(out: Path) -> int:
    header = out / "generated.h"
    fixed = adapt_header(header.read_text())
    changed = []
    hits = 0
    for path in sorted(out.glob("generated*.cpp")):
        code = path.read_text()
        if OLD_CALL not in code:
            continue
        hits += code.count(OLD_CALL)
        changed.append((path, code.replace(OLD_CALL, NEW_CALL)))
    if not hits or not any('dn2cpp_pinvoke_resolve("PlagueExternal"' in code
                          for _, code in changed):
        raise ValueError("no generated PlagueExternal pin sites were found")
    for path, code in changed:
        path.write_text(code)
    header.write_text(fixed)
    return hits


if __name__ == "__main__":
    count = apply(Path(sys.argv[1]))
    print(f"Protected PlagueExternal on ARM; routed {count} generated pin sites")
