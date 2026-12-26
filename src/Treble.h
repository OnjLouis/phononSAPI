// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#include <cmath>
#include <cstddef>

class Treble {
    double b0 = 1, b1 = 0, b2 = 0, a1 = 0, a2 = 0, u = 0, v = 0;
public:
    Treble(unsigned db, unsigned sampleRate) {
        if (db != 3 && db != 6) return;
        // Match the NVDA driver's 3.5 kHz high shelf and soft peak limit.
        constexpr double frequency = 3500, pi = 3.141592653589793;
        const double a = std::pow(10., db / 40.), omega = 2 * pi * frequency / sampleRate;
        const double c = std::cos(omega), r = std::sqrt(2 * a) * std::sin(omega);
        const double h = a + 1, k = a - 1, a0 = h - k * c + r;
        b0 = a * (h + k * c + r) / a0;
        b1 = -2 * a * (k + h * c) / a0;
        b2 = a * (h + k * c - r) / a0;
        a1 = 2 * (k - h * c) / a0;
        a2 = (h - k * c - r) / a0;
    }

    void apply(short* pcm, std::size_t count) {
        if (b0 == 1) return;
        constexpr double knee = 26000, span = 32000 - knee;
        for (std::size_t i = 0; i < count; ++i) {
            const double x = pcm[i];
            double y = b0 * x + u;
            u = b1 * x - a1 * y + v;
            v = b2 * x - a2 * y;
            const double excess = std::abs(y) - knee;
            if (excess > 0) y = std::copysign(knee + span * excess / (span + excess), y);
            pcm[i] = static_cast<short>(std::nearbyint(y));
        }
    }
};
