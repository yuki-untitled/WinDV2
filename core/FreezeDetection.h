// FreezeDetection.h : a camcorder that keeps playing a still picture, e.g. past the end of a recording
//
// Spec: docs/spec/tape-end-freeze.md
#pragma once

#include <cstddef>
#include <cstdint>
#include <optional>
#include <span>
#include <vector>

namespace windv {

// True when two raw DV frames hold the same compressed picture. Only the video
// blocks count, without their error status, which a deck changes while it
// repeats a picture.
bool SameDVPicture(std::span<const std::uint8_t> a, std::span<const std::uint8_t> b);

// A frame is frozen when the tape timecode hasn't moved on (same value, or none)
// and the picture is the previous frame's. Either alone happens in normal
// playback: the timecode can repeat for a frame, and a picture can stand still.
class FrozenFrameDetector {
public:
	// Call with every frame in turn.
	bool Next(std::span<const std::uint8_t> frame);

private:
	std::vector<std::uint8_t> m_previous;
	std::optional<std::uint32_t> m_previousTimecode;
};

// Frame durations and limits are in 100 ns units.
inline constexpr std::int64_t kTicksPerSecond = 10'000'000;

// With blank parts being skipped, a freeze this long is taken to be the end of
// the tape. Spec: docs/spec/skip-blank.md
inline constexpr std::int64_t kBlankTapeEnd = 5 * 60 * kTicksPerSecond;

// The freeze that ends a capture; 0 means frozen frames are written like any
// other. signalLossSeconds is the "Stop when the signal ends" setting.
inline std::int64_t FreezeLimit(int signalLossSeconds, bool skipBlankParts)
{
	if (skipBlankParts) {
		return kBlankTapeEnd;
	}
	return signalLossSeconds > 0 ? signalLossSeconds * kTicksPerSecond : 0;
}

// What a capture does with each frame while frozen frames are being left out.
class FreezeCut {
public:
	enum class Action { Write, Skip, Stop };

	// limit: how long a freeze ends the capture, in the unit of duration; 0 or
	// less writes everything. A capture that hasn't had a moving picture yet is
	// never stopped, so it can be started before the tape rolls.
	Action Next(bool frozen, std::int64_t duration, std::int64_t limit)
	{
		if (limit <= 0 || !frozen) {
			m_moved = m_moved || !frozen;
			m_held = 0;
			return Action::Write;
		}
		m_held += duration;
		return m_moved && m_held >= limit ? Action::Stop : Action::Skip;
	}

	// How long frames have been left out in a row.
	std::int64_t Held() const { return m_held; }

	// Call between captures.
	void Reset()
	{
		m_moved = false;
		m_held = 0;
	}

private:
	bool m_moved = false;
	std::int64_t m_held = 0;
};

} // namespace windv
