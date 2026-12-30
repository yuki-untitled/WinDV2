// FreezeDetection.cpp : a camcorder that keeps playing a still picture, e.g. past the end of a recording

#include "FreezeDetection.h"

#include "DVTimecode.h"

#include <algorithm>

namespace windv {

namespace {

// DV frame layout (IEC 61834): DIF sequences of 150 blocks x 80 bytes. From
// block 6 on, each audio block is followed by 15 video blocks. A video block is
// a 3-byte header, a byte of error status (high half) and quantiser number (low
// half), then the compressed picture.
constexpr std::size_t kDIFBlockSize = 80;
constexpr std::size_t kBlocksPerSequence = 150;
constexpr std::size_t kFirstAudioBlock = 6;
constexpr std::size_t kBlocksPerAudioGroup = 16;

} // namespace

bool SameDVPicture(std::span<const std::uint8_t> a, std::span<const std::uint8_t> b)
{
	if (a.size() != b.size() || (a.size() != kDVFrameSizePAL && a.size() != kDVFrameSizeNTSC)) {
		return false;
	}

	const std::size_t blocks = a.size() / kDIFBlockSize;
	for (std::size_t block = 0; block < blocks; ++block) {
		const std::size_t inSequence = block % kBlocksPerSequence;
		if (inSequence < kFirstAudioBlock || (inSequence - kFirstAudioBlock) % kBlocksPerAudioGroup == 0) {
			continue;
		}
		const auto x = a.subspan(block * kDIFBlockSize, kDIFBlockSize);
		const auto y = b.subspan(block * kDIFBlockSize, kDIFBlockSize);
		if ((x[3] & 0x0f) != (y[3] & 0x0f) || !std::equal(x.begin() + 4, x.end(), y.begin() + 4)) {
			return false;
		}
	}
	return true;
}

bool FrozenFrameDetector::Next(std::span<const std::uint8_t> frame)
{
	const auto timecode = GetDVTapeTimecode(frame);
	const bool stopped = !timecode || timecode == m_previousTimecode;
	const bool frozen = stopped && SameDVPicture(m_previous, frame);
	m_previous.assign(frame.begin(), frame.end());
	m_previousTimecode = timecode;
	return frozen;
}

} // namespace windv
