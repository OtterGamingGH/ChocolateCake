function(cc_require_campaign_roots header)
    file(STRINGS "${header}" campaign_decl
         REGEX "XmlArrayAttribute__ctor_m|XmlIgnoreAttribute__ctor_m|AllEvents_set_gameEvents_m|SPCountry_get_closedBorderOpacity_m")
    # The parameterless XmlArrayAttribute overload alone is insufficient:
    # reflection needs the overload the original event schema uses.
    if(NOT campaign_decl MATCHES "XmlArrayAttribute__ctor_m[0-9]+[^;]*Dn2CppString"
       OR NOT campaign_decl MATCHES "XmlIgnoreAttribute__ctor_m[0-9]+"
       OR NOT campaign_decl MATCHES "AllEvents_set_gameEvents_m[0-9]+"
       OR NOT campaign_decl MATCHES "SPCountry_get_closedBorderOpacity_m[0-9]+")
        message(FATAL_ERROR
            "Generated AOT code lacks required campaign XML/save roots. "
            "Re-run tools/stage-dn2cpp.sh into a clean stage, then "
            "tools/dn2cpp.sh with that stage's full aot-preserve.txt. "
            "A title boot cannot verify campaign startup.")
    endif()
endfunction()
