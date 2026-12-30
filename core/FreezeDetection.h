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
		if (!m_moved) {
			return Action::Skip;
		}
		m_held += duration;
		return m_held >= limit ? Action::Stop : Action::Skip;
	}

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
