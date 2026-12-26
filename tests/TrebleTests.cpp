// SPDX-License-Identifier: GPL-3.0-or-later
#include "../src/Treble.h"
#include <array>
#include <cassert>
#include <cstdio>

int main() {
    std::array<short,2400> signal{};
    for (int hz : {200, 9000}) {
        for (size_t i = 0; i < signal.size(); ++i)
            signal[i] = static_cast<short>(std::round(8000 * std::sin(2 * 3.141592653589793 * hz * i / 24000)));
        for (unsigned db : {0u, 3u, 6u, 7u}) {
            auto whole = signal, chunks = signal;
            Treble filter(db, 24000), chunked(db, 24000);
            filter.apply(whole.data(), whole.size());
            chunked.apply(chunks.data(), 173);
            chunked.apply(chunks.data()+173, chunks.size()-173);
            assert(whole == chunks);
            if (db == 0 || db == 7) assert(whole == signal);
            double sum = 0, base = 0;
            for (size_t i = 240; i < signal.size(); ++i) {
                sum += whole[i]*whole[i];
                base += signal[i]*signal[i];
            }
            const double level = 10 * std::log10(sum/base);
            assert(std::abs(level - (hz == 200 || db == 7 ? 0 : db)) < 0.2);
        }
    }
    std::array<short, 1024> samples{};
    Treble(6,24000).apply(samples.data(),samples.size());
    for (short x : samples) assert(x == 0);
    for (size_t i=0; i<samples.size(); ++i) samples[i] = i%2 ? -32768 : 32767;
    Treble(6,24000).apply(samples.data(),samples.size());
    for (short x : samples) assert(std::abs(x) <= 32000);
    std::puts("Treble tests passed.");
}
