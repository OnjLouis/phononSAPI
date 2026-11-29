// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#include "protocol.h"
#include <algorithm>
#include <vector>

namespace phonon {
class BookmarkTail {
    static constexpr int QuietPeak = 32;
    static constexpr size_t KeepSamples = SampleRate*20/1000;
    static constexpr size_t MinQuietSamples = SampleRate*80/1000;
    static constexpr size_t MaxPendingSamples = SampleRate*750/1000;
    std::vector<short> pending;
    int peak;
    bool heardSpeech = false;

public:
    explicit BookmarkTail(ULONG volume)
        : peak(std::max(1,static_cast<int>(std::min<ULONG>(volume,100))*QuietPeak/100)) {}

    template<class Write>
    HRESULT push(const short* pcm,size_t count,const Write& write) {
        if (!count) return S_OK;
        size_t quietFrom = count;
        while (quietFrom && pcm[quietFrom-1] >= -peak && pcm[quietFrom-1] <= peak) --quietFrom;
        if (quietFrom) {
            // Anything followed by more speech is not padding: emit it unchanged.
            if (!pending.empty()) {
                HRESULT hr=write(pending.data(),pending.size());
                if (hr!=S_OK) return hr;
                pending.clear();
            }
            HRESULT hr=write(pcm,quietFrom);
            if (hr!=S_OK) return hr;
            heardSpeech=true;
            pcm+=quietFrom; count-=quietFrom;
        }
        if (pending.size()+count > MaxPendingSamples) {
            size_t excess=pending.size()+count-MaxPendingSamples;
            size_t fromPending=std::min(excess,pending.size());
            if (fromPending) {
                HRESULT hr=write(pending.data(),fromPending);
                if (hr!=S_OK) return hr;
                pending.erase(pending.begin(),pending.begin()+fromPending);
            }
            size_t fromChunk=excess-fromPending;
            if (fromChunk) {
                HRESULT hr=write(pcm,fromChunk);
                if (hr!=S_OK) return hr;
                pcm+=fromChunk; count-=fromChunk;
            }
        }
        pending.insert(pending.end(),pcm,pcm+count);
        return S_OK;
    }

    template<class Write>
    HRESULT finish(const Write& write) const {
        size_t count=pending.size();
        if (heardSpeech && count>=MinQuietSamples) count=KeepSamples;
        return count ? write(pending.data(),count) : S_OK;
    }
};
}
