function(cc_require_vita_unix_paths source)
    if(NOT EXISTS "${source}")
        message(FATAL_ERROR "dn2cpp System.IO source not found: ${source}")
    endif()
    file(STRINGS "${source}" system_io
        REGEX "CC_DN2CPP_VITA_UNIX_PATHS|cc_aot_vita_native_path")
    string(FIND "${system_io}" "defined(CC_DN2CPP_VITA_UNIX_PATHS)" unix_switch)
    string(FIND "${system_io}" "cc_aot_vita_native_path(original)" path_boundary)
    if(unix_switch EQUAL -1 OR path_boundary EQUAL -1)
        message(FATAL_ERROR
            "Vita AOT needs the dn2cpp Unix mount-path patch. Apply "
            "tools/patches/dn2cpp-vita-unix-path.patch to DN2CPP_ROOT "
            "as described in DN2CPP.md before configuring.")
    endif()
endfunction()
