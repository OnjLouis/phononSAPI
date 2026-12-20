// SPDX-License-Identifier: GPL-3.0-or-later
#include "../src/VolumeBoost.h"
#include <array>
#include <cassert>

int main() {
    assert(boostSample(0) == 0);
    assert(boostSample(1000) == 1500);
    assert(boostSample(-1000) == -1500);
    assert(boostSample(13107) == 19660);
    assert(boostSample(13108) == 19661);
    assert(boostSample(32767) == 26870);
    assert(boostSample(-32768) == -26870);
    for (int sample = -32768; sample < 32767; ++sample)
        assert(boostSample(static_cast<short>(sample)) <= boostSample(static_cast<short>(sample + 1)));
    std::array<short, 5> original{0, 1000, -1000, 32767, -32768};
    auto pcm = original;
    applyVolumeBoost(pcm.data(), pcm.size(), false);
    assert(pcm == original);
    applyVolumeBoost(pcm.data(), pcm.size(), true);
    assert((pcm == std::array<short, 5>{0, 1500, -1500, 26870, -26870}));
}
