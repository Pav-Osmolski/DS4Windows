// Compile with the same toolchain as Startup.cpp. No system policy changes.
#include "Decision.h"
using namespace startup;

constexpr auto ordinary = 0x105u;
constexpr auto help = Decision::Compatible;
constexpr auto normal = Decision::Normal;
constexpr auto update = Decision::UpdateRequired;

static_assert(decide(true, ordinary, true, 10, 19044, true, true, false) == help);
static_assert(decide(true, 1, true, 10, 19041, true, true, false) == help);
static_assert(decide(true, ordinary, true, 10, 19045, true, true, false) == help);
static_assert(decide(true, ordinary, true, 10, 19044, false, true, false) == normal);
static_assert(decide(true, ordinary, true, 10, 22631, true, true, false) == normal);
static_assert(decide(true, ordinary, true, 10, 19040, true, true, false) == normal);
static_assert(decide(true, ordinary, true, 11, 19044, true, true, false) == normal);
static_assert(decide(false, ordinary, true, 10, 19044, true, true, false) == normal);
static_assert(decide(true, 0x100, true, 10, 19044, true, true, false) == normal);
static_assert(decide(true, ordinary, false, 10, 19044, true, true, false) == normal);
static_assert(decide(true, ordinary, true, 10, 19044, true, false, false) == update);
static_assert(decide(true, ordinary, true, 10, 19044, true, true, true) == update);
static_assert(decide(true, ordinary | 0x10, true, 10, 19044, true, true, false) == update);
static_assert(decide(true, ordinary | 0x20, true, 10, 19044, true, true, false) == update);
static_assert(decide(true, ordinary | 0x2, true, 10, 19044, true, true, false) == update);
static_assert(decide(true, ordinary | 0x80000000, true, 10, 19044, true, true, false) == update);
