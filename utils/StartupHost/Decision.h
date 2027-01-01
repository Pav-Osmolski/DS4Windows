#pragma once

// Windows 10 2004 through 22H2 share the 19041 servicing baseline.
// The build range alone never triggers a compatibility launch.
namespace startup {
enum class Decision { Normal, Compatible, UpdateRequired };

constexpr Decision decide(bool policyKnown, unsigned flags, bool nativeAmd64,
                          unsigned major, unsigned build, bool missingContextApi,
                          bool policyAllows, bool alreadyAttempted) {
    if (!policyKnown || !(flags & 1u) || !nativeAmd64 || major != 10 ||
        build < 19041 || build > 19045 || !missingContextApi)
        return Decision::Normal;

    // Accept only ordinary opt-in mode. Preserve strict mode, audit, block
    // policies, unknown future flags and explicit administrator settings.
    constexpr unsigned ordinary = 0x001u | 0x004u | 0x100u;
    if ((flags & ~ordinary) || !policyAllows || alreadyAttempted)
        return Decision::UpdateRequired;
    return Decision::Compatible;
}
}
