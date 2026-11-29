// SPDX-License-Identifier: GPL-3.0-or-later
#include "../src/BookmarkTail.h"
#include <cassert>

using namespace phonon;

int main() {
    std::vector<short> out;
    auto write = [&](const short* pcm,size_t count) {out.insert(out.end(),pcm,pcm+count);return S_OK;};
    const short speech[] = {0,1000,-1500,100};
    std::vector<short> quiet(SampleRate/2,12);

    BookmarkTail tail(100);
    assert(tail.push(speech,std::size(speech),write)==S_OK);
    assert(tail.push(quiet.data(),quiet.size(),write)==S_OK && out.size()==std::size(speech));
    assert(tail.finish(write)==S_OK && out.size()==std::size(speech)+SampleRate*20/1000);
    assert(std::equal(std::begin(speech),std::end(speech),out.begin()));

    out.clear();
    BookmarkTail internal(100);
    assert(internal.push(speech,std::size(speech),write)==S_OK);
    assert(internal.push(quiet.data(),quiet.size(),write)==S_OK);
    assert(internal.push(speech,std::size(speech),write)==S_OK);
    assert(internal.finish(write)==S_OK && out.size()==quiet.size()+2*std::size(speech));

    out.clear();
    BookmarkTail muted(100);
    assert(muted.push(quiet.data(),quiet.size(),write)==S_OK);
    assert(muted.finish(write)==S_OK && out.size()==quiet.size());

    out.clear();
    BookmarkTail soft(10);
    assert(soft.push(speech,std::size(speech),write)==S_OK);
    assert(soft.push(quiet.data(),quiet.size(),write)==S_OK);
    assert(soft.finish(write)==S_OK && out.size()==quiet.size()+std::size(speech));

    BookmarkTail cancelled(100);
    assert(cancelled.push(speech,std::size(speech),[](const short*,size_t){return S_FALSE;})==S_FALSE);

    out.clear();
    BookmarkTail bounded(100);
    std::vector<short> extended(SampleRate,12);
    assert(bounded.push(speech,std::size(speech),write)==S_OK);
    assert(bounded.push(extended.data(),extended.size(),write)==S_OK);
    assert(out.size()==std::size(speech)+SampleRate/4);
    assert(bounded.finish(write)==S_OK);
    assert(out.size()==std::size(speech)+SampleRate*270/1000);
}
