#ifdef TEST_UNITY_COMPAT
#include "unity_compat.h"
#else
#include "../psxrecomp/runtime/include/ac_state_compat.h"
#endif
#include <assert.h>
#include <string.h>

static const uint32_t emitter = 0xb493b3fa;
static uint32_t current = 0xbb2d7eff;

static void check(uint32_t entry, uint32_t codegen, uint32_t execution) {
    uint8_t saved[40], copy[40];
    uint32_t fields[] = {BOOT_STATE_MAGIC, 11, 0xc4daeb88, entry, codegen, 39, 18,
                         19, execution, 0x12345678};
    PstW w;
    pst_w_init(&w, saved, sizeof saved);
    for (unsigned i = 0; i < 10; ++i) assert(pst_w_u32(&w, fields[i]));
    memcpy(copy, saved, sizeof saved);
    assert(ac_prepare_legacy_slot(copy, sizeof copy, entry, emitter, current));
    assert(!ac_prepare_legacy_slot(copy, sizeof copy, entry, emitter, current));
    for (unsigned i = 0; i < sizeof saved; ++i)
        if (i / 4 != 4 && i / 4 != 5 && i / 4 != 8) assert(copy[i] == saved[i]);
    PstR r;
    uint32_t v;
    pst_r_init(&r, copy + 16, 4);
    assert(pst_r_u32(&r, &v) && v == emitter);
    pst_r_init(&r, copy + 20, 4);
    assert(pst_r_u32(&r, &v) && v == (uint32_t)PSX_OVERLAY_ABI_TAG);
    pst_r_init(&r, copy + 32, 4);
    assert(pst_r_u32(&r, &v) && v == current);
    assert(!ac_prepare_legacy_slot(saved, 35, entry, emitter, current));
    assert(!ac_prepare_legacy_slot(saved, 40, entry ^ 4, emitter, current));
    assert(!ac_prepare_legacy_slot(saved, 40, entry, emitter, current ^ 1));
    assert(!ac_prepare_legacy_slot(saved, 40, entry, emitter ^ 1, current));
    for (unsigned i = 0; i < 36; ++i) {
        if (i / 4 == 2) continue; /* BIOS checked by boot_state_load_buffer_checked. */
        memcpy(copy, saved, sizeof saved);
        copy[i] ^= 1;
        assert(!ac_prepare_legacy_slot(copy, sizeof copy, entry, emitter, current));
        copy[i] ^= 1;
        assert(!memcmp(copy, saved, sizeof saved));
    }
}

static void check_same_profile_old_abi(uint32_t entry) {
    uint8_t saved[40], copy[40];
    uint32_t fields[] = {BOOT_STATE_MAGIC, 11, 0xc4daeb88, entry, emitter, 39, 18,
                         19, current, 0x12345678};
    PstW w;
    pst_w_init(&w, saved, sizeof saved);
    for (unsigned i = 0; i < 10; ++i) assert(pst_w_u32(&w, fields[i]));
    memcpy(copy, saved, sizeof saved);
    const int retagged = (uint32_t)PSX_OVERLAY_ABI_TAG != 39u;
    assert(ac_prepare_legacy_slot(copy, sizeof copy, entry, emitter, current) == retagged);
    if (retagged) {
        PstR r;
        uint32_t v;
        pst_r_init(&r, copy + 20, 4);
        assert(pst_r_u32(&r, &v) && v == (uint32_t)PSX_OVERLAY_ABI_TAG);
        for (unsigned i = 0; i < sizeof saved; ++i)
            if (i / 4 != 5) assert(copy[i] == saved[i]);
    } else assert(!memcmp(copy, saved, sizeof saved));
    /* A different overlay flavor must never be admitted. */
    memcpy(copy, saved, sizeof saved);
    pst_w_init(&w, copy + 20, 4);
    assert(pst_w_u32(&w, 0x10027u));
    assert(!ac_prepare_legacy_slot(copy, sizeof copy, entry, emitter, current));
}

int main(void) {
    check_same_profile_old_abi(0x80011e6c);
#ifdef TEST_UNITY_COMPAT
    const uint32_t entries[] = {0x80011e6c, 0x80011e94, 0x80011d84};
    const uint32_t profiles[] = {0xbb2d7eff, 0x03007f1d, 0x593bacc2, 0x4c697d72, 0x1bb0b69c, 0x21b8b3ec,
                                 0x0853d203, 0xd0cb6da5, 0x53e540a1, 0x20e1e9b5};
    for (unsigned dest = 0; dest < sizeof profiles / sizeof *profiles; ++dest) {
        current = profiles[dest];
        for (unsigned i = 0; i < sizeof entries / sizeof *entries; ++i) {
            check(entries[i], 0x4933800e, 0xdbf49387);
            check(entries[i], emitter, 0xb5399905);
            for (unsigned src = 0; src < dest && src < (dest < 8 ? 6 : 8); ++src)
                check(entries[i], emitter, profiles[src]);
            check_same_profile_old_abi(entries[i]);
        }
    }
#else
    check(0x80011e6c, 0x4933800e, 0xdbf49387);
    check(0x80011e6c, emitter, 0xb5399905);
    check(0x80011e94, emitter, 0xb5399905);
    check(0x80011d84, emitter, 0xb5399905);
#endif
}
