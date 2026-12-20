// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once

#include <cstddef>

inline short boostSample(short sample) {
    constexpr int GainNumerator = 3;
    constexpr int GainDenominator = 2;
    constexpr int Knee = 19660;
    constexpr int Ceiling = 29204; // -1 dBFS in signed PCM16.
    constexpr int Span = Ceiling - Knee;
    const int magnitude = sample < 0 ? -static_cast<int>(sample) : sample;
    int peak = magnitude * GainNumerator / GainDenominator;
    if (peak > Knee) {
        const int excess = peak - Knee;
        peak = Knee + Span * excess / (Span + excess);
    }
    return static_cast<short>(sample < 0 ? -peak : peak);
}

inline void applyVolumeBoost(short* pcm, std::size_t count, bool enabled) {
    if (!enabled) return;
    for (std::size_t i = 0; i < count; ++i) pcm[i] = boostSample(pcm[i]);
}
